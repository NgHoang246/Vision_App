"""Schema dùng chung giữa app desktop (C#), các service và lớp Claude (Plan.md mục 5–6)."""

from __future__ import annotations

from datetime import datetime
from enum import Enum
from typing import Any, Literal

from pydantic import BaseModel, Field

FastVerdict = Literal["OK", "NG", "ERROR"]
FinalVerdict = Literal["OK", "NG"]


class FastLayerResult(BaseModel):
    """Kết quả tầng nhanh (flow VisionPro trong app desktop)."""

    engine: str = "visionpro"
    flow_version: str = ""
    result: FastVerdict
    defect_type: str | None = None
    score: float | None = None
    threshold: float | None = None
    # Khoảng cách tới ngưỡng gần nhất, chuẩn hóa 0..1 (0 = đúng ngưỡng, 1 = rất xa). App tính từ node Điều kiện.
    margin: float | None = Field(default=None, ge=0, le=1)
    cycle_ms: float = 0
    details: dict[str, Any] = Field(default_factory=dict)


class InspectionEvent(BaseModel):
    """Một lần kiểm tra (một trigger của một camera) app gửi lên."""

    inspection_id: str
    line_id: str
    station_id: str
    camera_id: str
    product_code: str
    recipe_version: str = ""
    lot_no: str | None = None
    serial_no: str | None = None
    captured_at: datetime
    fast: FastLayerResult


# ---------------- Claude ----------------

DefectType = Literal["scratch", "dent", "missing_part", "contamination", "label_error", "dimension", "other"]


class Defect(BaseModel):
    type: DefectType
    location: str = Field(description="Mô tả vùng, ví dụ 'gờ trái, góc trên'")
    severity: Literal["minor", "major", "critical"]


class ClaudeVerdict(BaseModel):
    """Đầu ra có cấu trúc của Claude (structured outputs)."""

    result: Literal["OK", "NG", "UNSURE"]
    defects: list[Defect]
    confidence: float = Field(description="Độ tin cậy 0..1")
    reason: str = Field(description="1-2 câu cho người vận hành, tiếng Việt")
    agrees_with_fast_layer: bool


class InspectionStatus(str, Enum):
    AUTO = "AUTO"                      # không gửi Claude, kết quả = tầng nhanh
    QUEUED_CLAUDE = "QUEUED_CLAUDE"    # đang chờ Claude
    PENDING_HUMAN = "PENDING_HUMAN"    # chờ người duyệt (màn S8)
    DECIDED = "DECIDED"                # đã có quyết định cuối


# ---------------- API ----------------


class IngestResponse(BaseModel):
    inspection_id: str
    status: InspectionStatus
    routed_to_claude: bool
    route_reason: str | None = None
    duplicate: bool = False


class ReviewDecisionIn(BaseModel):
    decision: FinalVerdict
    # Khi có phiên đăng nhập (header X-Session), server lấy người duyệt từ phiên và bỏ qua trường này
    operator_id: str | None = None
    defect_type: str | None = None
    reason: str | None = Field(default=None, description="Bắt buộc khi ghi đè kết quả Claude/tầng nhanh")


class ClaudeResultOut(BaseModel):
    model: str
    prompt_version: str
    result: str | None
    defects: list[dict[str, Any]] = Field(default_factory=list)
    confidence: float | None
    reason: str | None
    agrees_with_fast_layer: bool | None
    cost_usd: float
    latency_ms: float
    error: str | None
    created_at: datetime


class InspectionOut(BaseModel):
    inspection_id: str
    line_id: str
    station_id: str
    camera_id: str
    product_code: str
    recipe_version: str
    lot_no: str | None
    serial_no: str | None
    captured_at: datetime
    received_at: datetime
    fast_result: str
    fast_defect_type: str | None
    fast_score: float | None
    fast_margin: float | None
    cycle_ms: float
    status: InspectionStatus
    route_reason: str | None
    final_result: str | None
    final_source: str | None
    claude: ClaudeResultOut | None = None


class ReviewItemOut(InspectionOut):
    pending_since: datetime
