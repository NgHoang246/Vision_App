"""Kiểm tra request gửi Claude và cách xử lý phản hồi bằng client giả (không gọi API thật)."""

from types import SimpleNamespace

import anthropic
import httpx2
import pytest

from visionapp.claude_inspector import FALLBACK_BETA, ClaudeInspector, TransientClaudeError, cost_of, prepare_image
from visionapp.recipes import RecipeStore
from visionapp.schemas import ClaudeVerdict, InspectionEvent

from .conftest import event_dict, png_bytes


class FakeMessages:
    def __init__(self, response=None, exc=None):
        self.response, self.exc, self.calls = response, exc, []

    def parse(self, **kwargs):
        self.calls.append(kwargs)
        if self.exc:
            raise self.exc
        return self.response


def fake_client(**kw):
    m = FakeMessages(**kw)
    return SimpleNamespace(beta=SimpleNamespace(messages=m)), m


def response(parsed=None, stop_reason="end_turn", model="claude-opus-5-5"):
    usage = SimpleNamespace(input_tokens=1200, output_tokens=300, cache_read_input_tokens=800, cache_creation_input_tokens=0)
    return SimpleNamespace(model=model, stop_reason=stop_reason, stop_details=SimpleNamespace(category="cyber") if stop_reason == "refusal" else None,
                           usage=usage, parsed_output=parsed, _request_id="req_test")


@pytest.fixture
def inspector_factory(settings):
    def make(**kw):
        client, msgs = fake_client(**kw)
        return ClaudeInspector(settings, RecipeStore(settings.recipes_dir), client=client), msgs
    return make


def ev():
    return InspectionEvent.model_validate(event_dict("c-1", "NG"))


def test_request_shape(inspector_factory, settings):
    verdict = ClaudeVerdict(result="NG", defects=[], confidence=0.9, reason="Vết xước gờ trái", agrees_with_fast_layer=True)
    insp, msgs = inspector_factory(response=response(verdict))
    recipe = insp.recipes.get("ABC-01")
    out = insp.inspect(ev(), png_bytes(3000, 2000), recipe)

    kw = msgs.calls[0]
    assert kw["model"] == "claude-opus-5-5"
    assert kw["betas"] == [FALLBACK_BETA] and kw["fallbacks"] == "default"
    assert kw["output_format"] is ClaudeVerdict
    assert kw["output_config"] == {"effort": settings.claude_effort}
    assert "thinking" not in kw and "temperature" not in kw
    assert kw["system"][0]["cache_control"] == {"type": "ephemeral"} and "ABC-01" in kw["system"][0]["text"]
    content = kw["messages"][0]["content"]
    assert any(b["type"] == "image" for b in content)
    assert "Kết quả tầng nhanh" in content[-1]["text"]

    assert out.verdict == verdict and out.error is None and out.request_id == "req_test"
    assert out.cost_usd == cost_of("claude-opus-5-5", 1200, 300, 800, 0) > 0
    # Ảnh gửi đi đã thu nhỏ về cạnh dài max_image_side
    from PIL import Image
    import io
    assert max(Image.open(io.BytesIO(out.sent_image)).size) == settings.max_image_side


def test_refusal_and_bad_output(inspector_factory):
    insp, _ = inspector_factory(response=response(None, stop_reason="refusal"))
    out = insp.inspect(ev(), png_bytes(), insp.recipes.get("ABC-01"))
    assert out.verdict is None and "refusal" in out.error

    insp, _ = inspector_factory(response=response(None))
    out = insp.inspect(ev(), png_bytes(), insp.recipes.get("ABC-01"))
    assert out.verdict is None and "schema" in out.error


def test_transient_errors_are_raised_for_retry(inspector_factory):
    req = httpx2.Request("POST", "https://api.anthropic.com/v1/messages")
    insp, _ = inspector_factory(exc=anthropic.APIConnectionError(request=req))
    with pytest.raises(TransientClaudeError):
        insp.inspect(ev(), png_bytes(), insp.recipes.get("ABC-01"))


def test_config_errors_go_to_human(inspector_factory):
    req = httpx2.Request("POST", "https://api.anthropic.com/v1/messages")
    resp = httpx2.Response(400, request=req, json={"error": {"message": "bad"}})
    insp, _ = inspector_factory(exc=anthropic.BadRequestError("bad request", response=resp, body=None))
    out = insp.inspect(ev(), png_bytes(), insp.recipes.get("ABC-01"))
    assert out.verdict is None and out.error.startswith("HTTP 400")


def test_prepare_image_crops_roi():
    data = prepare_image(png_bytes(400, 300), (10, 20, 100, 50), 1568)
    from PIL import Image
    import io
    assert Image.open(io.BytesIO(data)).size == (100, 50)
