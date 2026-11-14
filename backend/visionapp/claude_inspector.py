"""Lớp Claude (Plan.md mục 5): dựng request, gọi API với structured outputs, xử lý lỗi và chi phí.

Không bao giờ nằm trên đường thời gian thực của PLC: chỉ được gọi từ worker bất đồng bộ.
"""

from __future__ import annotations

import base64
import io
import logging
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Protocol

import anthropic
from PIL import Image

from .config import Settings
from .recipes import Recipe, RecipeStore
from .schemas import ClaudeVerdict, Defect, InspectionEvent

log = logging.getLogger(__name__)

FALLBACK_BETA = "server-side-fallback-2026-07-01"

# USD / 1M token: (input, output, cache read, cache write 5 phút = 1.25 x input). Kiểm tra lại giá trên docs khi đổi model.
PRICES: dict[str, tuple[float, float, float, float]] = {
    "claude-opus-5-5": (4.00, 20.00, 0.20, 5.00),
    "claude-opus-5": (5.00, 25.00, 0.50, 6.25),
    "claude-opus-4-8": (5.00, 25.00, 0.50, 6.25),
    "claude-sonnet-5-5": (2.00, 10.00, 0.10, 2.50),
    "claude-haiku-5-5": (0.10, 0.50, 0.01, 0.125),
}


class TransientClaudeError(Exception):
    """Lỗi tạm thời (mạng, 429, 5xx, timeout): giữ message trong hàng đợi để thử lại sau."""


@dataclass
class InspectOutcome:
    verdict: ClaudeVerdict | None
    model: str
    prompt_version: str
    latency_ms: float = 0
    stop_reason: str | None = None
    input_tokens: int = 0
    output_tokens: int = 0
    cache_read_tokens: int = 0
    cache_write_tokens: int = 0
    cost_usd: float = 0
    request_id: str | None = None
    error: str | None = None
    sent_image: bytes | None = field(default=None, repr=False)


class Inspector(Protocol):
    def inspect(self, event: InspectionEvent, image: bytes, recipe: Recipe) -> InspectOutcome: ...


def cost_of(model: str, inp: int, out: int, cache_read: int, cache_write: int) -> float:
    p = PRICES.get(model)
    if p is None:
        log.warning("Chưa có bảng giá cho model %s; chi phí ghi 0", model)
        return 0.0
    return round((inp * p[0] + out * p[1] + cache_read * p[2] + cache_write * p[3]) / 1_000_000, 6)


def prepare_image(data: bytes, roi: tuple[int, int, int, int] | None, max_side: int) -> bytes:
    """Cắt ROI, thu nhỏ cạnh dài về max_side, mã hóa lại PNG (bỏ metadata/EXIF)."""
    img = Image.open(io.BytesIO(data))
    img.load()
    if roi:
        x, y, w, h = roi
        img = img.crop((x, y, x + w, y + h))
    if img.mode not in ("L", "RGB"):
        img = img.convert("RGB")
    scale = max_side / max(img.size)
    if scale < 1:
        img = img.resize((max(1, round(img.width * scale)), max(1, round(img.height * scale))), Image.LANCZOS)
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


def _b64_png(data: bytes) -> dict:
    return {"type": "image", "source": {"type": "base64", "media_type": "image/png", "data": base64.standard_b64encode(data).decode("ascii")}}


def fast_layer_text(event: InspectionEvent) -> str:
    f = event.fast
    lines = [
        f"Sản phẩm: {event.product_code} · camera {event.camera_id} · trạm {event.station_id}",
        f"Kết quả tầng nhanh (flow {f.flow_version or '?'}): {f.result}",
    ]
    if f.defect_type:
        lines.append(f"Loại lỗi tầng nhanh báo: {f.defect_type}")
    if f.score is not None:
        lines.append(f"Điểm: {f.score:g}" + (f" (ngưỡng {f.threshold:g})" if f.threshold is not None else ""))
    if f.margin is not None:
        lines.append(f"Khoảng cách tới ngưỡng (0 = sát ngưỡng): {f.margin:.2f}")
    for k, v in sorted(f.details.items()):
        lines.append(f"- {k}: {v}")
    return "\n".join(lines)


class ClaudeInspector:
    def __init__(self, settings: Settings, recipes: RecipeStore, client: anthropic.Anthropic | None = None):
        self.s = settings
        self.recipes = recipes
        # Credential lấy từ môi trường (ANTHROPIC_API_KEY / ANTHROPIC_AUTH_TOKEN / profile `ant auth login`)
        self.client = client or anthropic.Anthropic(timeout=settings.claude_timeout_s, max_retries=2)
        self._prompt_cache: dict[tuple[str, str], str] = {}

    def system_prompt(self, recipe: Recipe) -> str:
        key = (recipe.product_code, recipe.claude.prompt_version)
        if key not in self._prompt_cache:
            path = self.s.prompts_dir / recipe.product_code / f"{recipe.claude.prompt_version}.md"
            if not path.exists():
                path = self.s.prompts_dir / "_default" / "v001.md"
            self._prompt_cache[key] = path.read_text(encoding="utf-8")
        return self._prompt_cache[key]

    def build_messages(self, event: InspectionEvent, sent_image: bytes, recipe: Recipe) -> list[dict]:
        content: list[dict] = []
        refs = recipe.claude.reference_images
        for i, ref in enumerate(refs):
            data = prepare_image(Path(self.recipes.reference_path(ref.path)).read_bytes(), None, self.s.max_image_side)
            content.append({"type": "text", "text": f"Ảnh tham chiếu {i + 1}: {ref.caption}"})
            block = _b64_png(data)
            if i == len(refs) - 1:
                # Phần cố định (prompt + ảnh tham chiếu) đặt trước và đánh dấu cache; phần thay đổi đặt sau
                block["cache_control"] = {"type": "ephemeral"}
            content.append(block)
        content.append({"type": "text", "text": "Ảnh cần kiểm tra:"})
        content.append(_b64_png(sent_image))
        content.append({"type": "text", "text": fast_layer_text(event) + "\n\nHãy đánh giá ảnh cần kiểm tra theo tiêu chuẩn và trả về đúng schema."})
        return [{"role": "user", "content": content}]

    def inspect(self, event: InspectionEvent, image: bytes, recipe: Recipe) -> InspectOutcome:
        roi = recipe.claude.roi
        sent = prepare_image(image, (roi.x, roi.y, roi.w, roi.h) if roi else None, self.s.max_image_side)
        out = InspectOutcome(verdict=None, model=self.s.claude_model, prompt_version=recipe.claude.prompt_version, sent_image=sent)
        t0 = time.monotonic()
        try:
            resp = self.client.beta.messages.parse(
                model=self.s.claude_model,
                max_tokens=8000,
                # Opus 5.5: thinking luôn bật, chỉnh độ sâu bằng effort
                output_config={"effort": self.s.claude_effort},
                # Khi Claude từ chối (refusal), server tự chạy lại trên model dự phòng phù hợp
                betas=[FALLBACK_BETA],
                fallbacks="default",
                system=[{"type": "text", "text": self.system_prompt(recipe), "cache_control": {"type": "ephemeral"}}],
                messages=self.build_messages(event, sent, recipe),
                output_format=ClaudeVerdict,
            )
        except (anthropic.RateLimitError, anthropic.InternalServerError, anthropic.APIConnectionError, anthropic.APITimeoutError) as e:
            raise TransientClaudeError(f"{type(e).__name__}: {e}") from e
        except anthropic.APIStatusError as e:
            # 400/401/403/404: lỗi cấu hình, thử lại cũng không được → chuyển người duyệt, ghi lỗi
            out.error = f"HTTP {e.status_code}: {e.message}"
            out.latency_ms = (time.monotonic() - t0) * 1000
            return out

        out.latency_ms = round((time.monotonic() - t0) * 1000, 1)
        out.model = resp.model
        out.stop_reason = resp.stop_reason
        out.request_id = getattr(resp, "_request_id", None)
        u = resp.usage
        out.input_tokens = u.input_tokens or 0
        out.output_tokens = u.output_tokens or 0
        out.cache_read_tokens = u.cache_read_input_tokens or 0
        out.cache_write_tokens = u.cache_creation_input_tokens or 0
        out.cost_usd = cost_of(resp.model, out.input_tokens, out.output_tokens, out.cache_read_tokens, out.cache_write_tokens)

        if resp.stop_reason == "refusal":
            cat = getattr(resp.stop_details, "category", None) if resp.stop_details else None
            out.error = f"Claude từ chối (refusal, category={cat})"
        elif resp.stop_reason == "max_tokens":
            out.error = "Hết max_tokens trước khi trả lời xong"
        elif resp.parsed_output is None:
            out.error = "Đầu ra không đúng schema"
        else:
            out.verdict = resp.parsed_output
        return out


class MockInspector:
    """Giả lập Claude để chạy thử toàn hệ thống không tốn tiền (VISIONAPP_CLAUDE_MODE=mock)."""

    def __init__(self, settings: Settings):
        self.s = settings

    def inspect(self, event: InspectionEvent, image: bytes, recipe: Recipe) -> InspectOutcome:
        roi = recipe.claude.roi
        sent = prepare_image(image, (roi.x, roi.y, roi.w, roi.h) if roi else None, self.s.max_image_side)
        f = event.fast
        if f.margin is not None and f.margin < 0.05:
            v = ClaudeVerdict(result="UNSURE", defects=[], confidence=0.5, reason="(giả lập) Ca sát ngưỡng, cần người xem trực tiếp.", agrees_with_fast_layer=False)
        elif f.result == "NG":
            v = ClaudeVerdict(result="NG", defects=[Defect(type="scratch" if (f.defect_type or "").lower() in ("xước", "scratch") else "other", location="vùng tầng nhanh báo", severity="major")],
                              confidence=0.82, reason=f"(giả lập) Đồng ý với tầng nhanh: {f.defect_type or 'NG'}.", agrees_with_fast_layer=True)
        else:
            v = ClaudeVerdict(result="OK", defects=[], confidence=0.92, reason="(giả lập) Không thấy lỗi.", agrees_with_fast_layer=f.result == "OK")
        return InspectOutcome(verdict=v, model="mock", prompt_version=recipe.claude.prompt_version, latency_ms=5, stop_reason="end_turn", sent_image=sent)


def make_inspector(settings: Settings, recipes: RecipeStore) -> Inspector:
    mode = settings.resolved_claude_mode
    if mode == "api":
        return ClaudeInspector(settings, recipes)
    return MockInspector(settings)
