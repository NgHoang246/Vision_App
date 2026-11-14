"""Cấu hình đọc từ biến môi trường (tiền tố VISIONAPP_), có giá trị mặc định chạy được ngay trên máy dev."""

from __future__ import annotations

import os
from dataclasses import dataclass, field
from pathlib import Path

BACKEND_DIR = Path(__file__).resolve().parent.parent


def _env(name: str, default: str | None = None) -> str | None:
    return os.environ.get(f"VISIONAPP_{name}", default)


@dataclass(frozen=True)
class Settings:
    data_dir: Path = field(default_factory=lambda: Path(_env("DATA_DIR", str(BACKEND_DIR / "data"))))
    database_url: str | None = field(default_factory=lambda: _env("DATABASE_URL"))
    # Có REDIS_URL thì dùng Redis Streams; không có thì dùng hàng đợi trong database (đủ cho 1 trạm / dev)
    redis_url: str | None = field(default_factory=lambda: _env("REDIS_URL"))
    recipes_dir: Path = field(default_factory=lambda: Path(_env("RECIPES_DIR", str(BACKEND_DIR / "recipes"))))
    prompts_dir: Path = field(default_factory=lambda: Path(_env("PROMPTS_DIR", str(BACKEND_DIR / "prompts"))))
    # Khóa giữa app desktop và API (header X-Api-Key). Để trống = không kiểm tra (chỉ dùng trên máy dev).
    api_key: str | None = field(default_factory=lambda: _env("API_KEY"))

    # Chuỗi bí mật trộn vào hash mã thẻ RFID (đổi khi triển khai; đổi sau đó = phải gán lại thẻ)
    card_pepper: str = field(default_factory=lambda: _env("CARD_PEPPER", "visionapp-dev-pepper"))
    # true: mọi quyết định duyệt / thay đổi phải có phiên đăng nhập (sản xuất). false: cho phép operator_id trong body (dev/test)
    require_session: bool = field(default_factory=lambda: (_env("REQUIRE_SESSION", "false") or "").lower() == "true")
    session_hours: int = field(default_factory=lambda: int(_env("SESSION_HOURS", "12")))

    # Lớp Claude: "api" gọi Claude thật, "mock" trả kết quả giả lập (không tốn tiền), "auto" = api nếu có credential
    claude_mode: str = field(default_factory=lambda: _env("CLAUDE_MODE", "auto"))
    claude_model: str = field(default_factory=lambda: _env("CLAUDE_MODEL", "claude-opus-5-5"))
    claude_effort: str = field(default_factory=lambda: _env("CLAUDE_EFFORT", "medium"))
    claude_timeout_s: float = field(default_factory=lambda: float(_env("CLAUDE_TIMEOUT_S", "90")))
    claude_max_attempts: int = field(default_factory=lambda: int(_env("CLAUDE_MAX_ATTEMPTS", "5")))
    max_image_side: int = field(default_factory=lambda: int(_env("MAX_IMAGE_SIDE", "1568")))
    daily_budget_usd: float = field(default_factory=lambda: float(_env("DAILY_BUDGET_USD", "20")))

    @property
    def db_url(self) -> str:
        if self.database_url:
            return self.database_url
        self.data_dir.mkdir(parents=True, exist_ok=True)
        return f"sqlite:///{(self.data_dir / 'visionapp.db').as_posix()}"

    @property
    def images_dir(self) -> Path:
        return self.data_dir / "images"

    @property
    def resolved_claude_mode(self) -> str:
        if self.claude_mode != "auto":
            return self.claude_mode
        has_cred = bool(os.environ.get("ANTHROPIC_API_KEY") or os.environ.get("ANTHROPIC_AUTH_TOKEN"))
        return "api" if has_cred else "mock"


def get_settings() -> Settings:
    return Settings()
