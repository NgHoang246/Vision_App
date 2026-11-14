"""Recipe theo sản phẩm (Plan.md mục 3, 5): quy tắc định tuyến sang Claude, ROI, ảnh tham chiếu, phiên bản prompt.

File YAML trong recipes/<product_code>.yaml, quản lý bằng git để có lịch sử thay đổi.
"""

from __future__ import annotations

from pathlib import Path

import yaml
from pydantic import BaseModel, Field


class Roi(BaseModel):
    x: int
    y: int
    w: int
    h: int


class ReferenceImage(BaseModel):
    path: str  # tương đối với thư mục recipes/
    caption: str


class RoutingRules(BaseModel):
    enabled: bool = True
    # Gửi khi margin (khoảng cách tới ngưỡng, 0..1) nhỏ hơn giá trị này
    margin_band: float = 0.2
    # Gửi khi |score - threshold| <= score_band (nếu tầng nhanh báo score/threshold)
    score_band: float | None = None
    # Loại lỗi luôn gửi Claude
    always_send_defects: list[str] = Field(default_factory=list)
    # Gửi mọi ca NG của tầng nhanh
    send_all_ng: bool = False
    # Tỉ lệ lấy mẫu ngẫu nhiên ca OK để giám sát (0.02 = 2%)
    sample_rate: float = 0.0


class DecisionRules(BaseModel):
    # Claude đồng ý với tầng nhanh và độ tin cậy >= ngưỡng này → tự chốt, không cần người duyệt
    auto_accept_confidence: float = 0.85
    # Kết quả NG luôn cần người xác nhận (an toàn hơn trong giai đoạn đầu)
    ng_requires_human: bool = True


class ClaudeRecipe(BaseModel):
    prompt_version: str = "v001"
    roi: Roi | None = None
    reference_images: list[ReferenceImage] = Field(default_factory=list)


class Recipe(BaseModel):
    product_code: str
    version: str = "1"
    description: str = ""
    routing: RoutingRules = Field(default_factory=RoutingRules)
    decision: DecisionRules = Field(default_factory=DecisionRules)
    claude: ClaudeRecipe = Field(default_factory=ClaudeRecipe)


class RecipeStore:
    def __init__(self, root: Path):
        self.root = root

    def get(self, product_code: str) -> Recipe:
        path = self.root / f"{product_code}.yaml"
        if not path.exists():
            # Sản phẩm chưa có recipe: không gửi Claude, mọi kết quả theo tầng nhanh
            return Recipe(product_code=product_code, routing=RoutingRules(enabled=False))
        data = yaml.safe_load(path.read_text(encoding="utf-8")) or {}
        data.setdefault("product_code", product_code)
        return Recipe.model_validate(data)

    def all(self) -> list[Recipe]:
        return [self.get(p.stem) for p in sorted(self.root.glob("*.yaml"))]

    def reference_path(self, rel: str) -> Path:
        return self.root / rel
