"""Chọn ca gửi Claude (Plan.md mục 2 bước 3, mục 5 "Vượt ngân sách ngày")."""

from __future__ import annotations

import random
from dataclasses import dataclass

from .recipes import Recipe
from .schemas import ClaudeVerdict, FastLayerResult, InspectionStatus


@dataclass(frozen=True)
class RouteDecision:
    send: bool
    reason: str | None


# Lý do theo thứ tự ưu tiên; khi vượt ngân sách chỉ giữ các lý do "không chắc chắn"
UNCERTAIN_REASONS = {"near_threshold", "near_score"}


def route(fast: FastLayerResult, recipe: Recipe, spent_today_usd: float, daily_budget_usd: float,
          rng: random.Random | None = None) -> RouteDecision:
    rules = recipe.routing
    if not rules.enabled:
        return RouteDecision(False, None)
    if fast.result == "ERROR":
        # Tầng nhanh lỗi (mất camera, tool lỗi): ảnh không đáng tin, chuyển thẳng cho người
        return RouteDecision(False, "fast_error")
    # Vượt 150% ngân sách: dừng hẳn, mọi ca chờ người như khi mất mạng
    if daily_budget_usd > 0 and spent_today_usd >= daily_budget_usd * 1.5:
        return RouteDecision(False, "budget_exceeded")

    reason: str | None = None
    if fast.margin is not None and fast.margin <= rules.margin_band:
        reason = "near_threshold"
    elif rules.score_band is not None and fast.score is not None and fast.threshold is not None \
            and abs(fast.score - fast.threshold) <= rules.score_band:
        reason = "near_score"
    elif fast.defect_type and fast.defect_type in rules.always_send_defects:
        reason = "defect_type"
    elif fast.result == "NG" and rules.send_all_ng:
        reason = "ng"
    elif rules.sample_rate > 0 and (rng or random).random() < rules.sample_rate:
        reason = "random_sample"

    if reason is None:
        return RouteDecision(False, None)
    # Vượt ngân sách: tạm dừng lấy mẫu và các ca chắc chắn, chỉ gửi ca không chắc chắn
    if daily_budget_usd > 0 and spent_today_usd >= daily_budget_usd and reason not in UNCERTAIN_REASONS:
        return RouteDecision(False, "budget_" + reason)
    return RouteDecision(True, reason)


def initial_status(fast: FastLayerResult, decision: RouteDecision) -> InspectionStatus:
    if decision.send:
        return InspectionStatus.QUEUED_CLAUDE
    if fast.result == "ERROR":
        return InspectionStatus.PENDING_HUMAN
    return InspectionStatus.AUTO


def after_claude(fast: FastLayerResult, verdict: ClaudeVerdict | None, recipe: Recipe) -> tuple[InspectionStatus, str | None]:
    """Sau khi Claude trả lời: tự chốt hay chờ người. Trả về (trạng thái, kết quả cuối nếu tự chốt)."""
    if verdict is None or verdict.result == "UNSURE":
        return InspectionStatus.PENDING_HUMAN, None
    rules = recipe.decision
    agrees = verdict.result == fast.result
    if verdict.result == "NG" and rules.ng_requires_human:
        return InspectionStatus.PENDING_HUMAN, None
    if agrees and verdict.confidence >= rules.auto_accept_confidence:
        return InspectionStatus.DECIDED, verdict.result
    return InspectionStatus.PENDING_HUMAN, None
