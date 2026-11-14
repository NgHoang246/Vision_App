"""Nghiệp vụ dùng chung cho API và worker."""

from __future__ import annotations

import logging
import random
from dataclasses import dataclass
from datetime import datetime, timedelta, timezone

from sqlalchemy import func, select

from .auth import AuthService
from .claude_inspector import Inspector, TransientClaudeError
from .config import Settings
from .db import AuditLog, ClaudeResult, Database, FinalDecision, Inspection, Label, utcnow
from .queue import CLAUDE_REQUESTS, Queue
from .recipes import RecipeStore
from .router import after_claude, initial_status, route
from .schemas import (ClaudeResultOut, FastLayerResult, IngestResponse, InspectionEvent, InspectionOut,
                      InspectionStatus, ReviewDecisionIn)
from .storage import ImageStore

log = logging.getLogger(__name__)


def as_utc(dt: datetime) -> datetime:
    """SQLite trả datetime không có múi giờ; mọi giá trị lưu đều là UTC."""
    return dt.replace(tzinfo=timezone.utc) if dt.tzinfo is None else dt.astimezone(timezone.utc)


def start_of_day_utc(now: datetime | None = None) -> datetime:
    n = now or utcnow()
    return n.replace(hour=0, minute=0, second=0, microsecond=0)


class ConflictError(Exception):
    pass


class NotFound(Exception):
    pass


@dataclass
class App:
    settings: Settings
    db: Database
    queue: Queue
    images: ImageStore
    recipes: RecipeStore
    inspector: Inspector
    rng: random.Random | None = None
    auth: AuthService | None = None

    def __post_init__(self) -> None:
        if self.auth is None:
            self.auth = AuthService(self.db, self.settings.card_pepper, self.settings.session_hours)

    def record_audit(self, actor: str, action: str, entity: str, before: dict | None, after: dict | None) -> None:
        with self.db.session() as s, s.begin():
            s.add(AuditLog(actor=actor, action=action, entity=entity, before=before, after=after))

    # ---------------- ingest ----------------

    def spent_today_usd(self) -> float:
        with self.db.session() as s:
            v = s.scalar(select(func.coalesce(func.sum(ClaudeResult.cost_usd), 0)).where(ClaudeResult.created_at >= start_of_day_utc()))
            return float(v or 0)

    def ingest(self, event: InspectionEvent, image: bytes, ext: str) -> IngestResponse:
        with self.db.session() as s:
            existing = s.get(Inspection, event.inspection_id)
            if existing is not None:  # app gửi lại (retry): không tạo bản ghi trùng
                return IngestResponse(inspection_id=existing.id, status=InspectionStatus(existing.status),
                                      routed_to_claude=existing.status == InspectionStatus.QUEUED_CLAUDE,
                                      route_reason=existing.route_reason, duplicate=True)

        recipe = self.recipes.get(event.product_code)
        decision = route(event.fast, recipe, self.spent_today_usd(), self.settings.daily_budget_usd, self.rng)
        status = initial_status(event.fast, decision)
        rel = self.images.save_raw(event.line_id, event.captured_at, event.inspection_id, image, ext)
        f = event.fast
        row = Inspection(
            id=event.inspection_id, line_id=event.line_id, station_id=event.station_id, camera_id=event.camera_id,
            product_code=event.product_code, recipe_version=event.recipe_version, lot_no=event.lot_no, serial_no=event.serial_no,
            captured_at=as_utc(event.captured_at), image_path=rel, fast_engine=f.engine, flow_version=f.flow_version,
            fast_result=f.result, fast_defect_type=f.defect_type, fast_score=f.score, fast_threshold=f.threshold,
            fast_margin=f.margin, cycle_ms=f.cycle_ms, fast_details=f.details, route_reason=decision.reason, status=status.value,
        )
        if status == InspectionStatus.AUTO:
            row.final_result, row.final_source = f.result, "fast"
        with self.db.session() as s, s.begin():
            s.add(row)
            s.flush()  # ghi inspection trước để thỏa khóa ngoại của final_decisions
            if status == InspectionStatus.AUTO:
                s.add(FinalDecision(inspection_id=row.id, decision=f.result, source="fast"))
        if decision.send:
            self.queue.publish(CLAUDE_REQUESTS, {"inspection_id": event.inspection_id})
        return IngestResponse(inspection_id=event.inspection_id, status=status, routed_to_claude=decision.send, route_reason=decision.reason)

    # ---------------- Claude worker ----------------

    def process_claude_request(self, inspection_id: str, attempt: int) -> bool:
        """Xử lý một yêu cầu. Trả True nếu đã xong (ack), False nếu cần thử lại sau (lỗi tạm thời)."""
        with self.db.session() as s:
            row = s.get(Inspection, inspection_id)
            if row is None or row.status != InspectionStatus.QUEUED_CLAUDE:
                return True  # đã bị xóa hoặc đã được người duyệt trước
            image = self.images.read(row.image_path)
            event = to_event(row)
        recipe = self.recipes.get(event.product_code)
        try:
            outcome = self.inspector.inspect(event, image, recipe)
        except TransientClaudeError as e:
            if attempt < self.settings.claude_max_attempts:
                log.warning("Claude tạm lỗi (%s/%s) cho %s: %s", attempt, self.settings.claude_max_attempts, inspection_id, e)
                return False
            outcome = None
            error = f"Hết {attempt} lần thử: {e}"
        except Exception as e:  # lỗi không lường trước (ảnh hỏng…): không để kẹt hàng đợi
            log.exception("Lỗi xử lý %s", inspection_id)
            outcome, error = None, f"{type(e).__name__}: {e}"

        with self.db.session() as s, s.begin():
            row = s.get(Inspection, inspection_id)
            if row is None or row.status != InspectionStatus.QUEUED_CLAUDE:
                return True
            if outcome is None:
                s.add(ClaudeResult(inspection_id=row.id, model=self.settings.claude_model, prompt_version=recipe.claude.prompt_version, error=error))
                status, final = InspectionStatus.PENDING_HUMAN, None
            else:
                v = outcome.verdict
                if outcome.sent_image:
                    self.images.save_sent(row.id, outcome.sent_image, "png")
                s.add(ClaudeResult(
                    inspection_id=row.id, model=outcome.model, prompt_version=outcome.prompt_version,
                    result=v.result if v else None, defects=[d.model_dump() for d in v.defects] if v else [],
                    confidence=v.confidence if v else None, reason=v.reason if v else None,
                    agrees_with_fast_layer=v.agrees_with_fast_layer if v else None, stop_reason=outcome.stop_reason,
                    input_tokens=outcome.input_tokens, output_tokens=outcome.output_tokens,
                    cache_read_tokens=outcome.cache_read_tokens, cache_write_tokens=outcome.cache_write_tokens,
                    cost_usd=outcome.cost_usd, latency_ms=outcome.latency_ms, request_id=outcome.request_id, error=outcome.error,
                ))
                status, final = after_claude(event.fast, v, recipe)
            row.status, row.status_changed_at = status.value, utcnow()
            if final is not None:
                row.final_result, row.final_source = final, "claude"
                s.add(FinalDecision(inspection_id=row.id, decision=final, source="claude"))
        return True

    # ---------------- người duyệt (màn S8) ----------------

    def decide(self, inspection_id: str, body: ReviewDecisionIn, operator: str | None = None) -> InspectionOut:
        """operator: người duyệt lấy từ phiên đăng nhập (ưu tiên hơn body.operator_id)."""
        operator = operator or body.operator_id
        if not operator:
            raise ValueError("Thiếu người duyệt: cần đăng nhập")
        body = body.model_copy(update={"operator_id": operator})
        with self.db.session() as s, s.begin():
            row = s.get(Inspection, inspection_id)
            if row is None:
                raise NotFound(inspection_id)
            if row.status == InspectionStatus.DECIDED and row.final_source == "human":
                last = s.scalars(select(FinalDecision).where(FinalDecision.inspection_id == row.id).order_by(FinalDecision.id.desc())).first()
                raise ConflictError(f"Ca này đã được {last.operator_id if last else '?'} duyệt")
            claude = row.claude_results[-1] if row.claude_results else None
            overrides = [x for x in (claude.result if claude else None, row.fast_result) if x in ("OK", "NG") and x != body.decision]
            if overrides and not (body.reason and body.reason.strip()):
                raise ValueError("Cần lý do khi quyết định ngược với Claude hoặc tầng nhanh")
            before = {"status": row.status, "final_result": row.final_result, "final_source": row.final_source}
            row.status, row.status_changed_at = InspectionStatus.DECIDED.value, utcnow()
            row.final_result, row.final_source = body.decision, "human"
            s.add(FinalDecision(inspection_id=row.id, decision=body.decision, source="human", operator_id=body.operator_id, override_reason=body.reason))
            # Quyết định của người là nhãn huấn luyện (vòng phản hồi, Plan.md mục 6)
            s.add(Label(inspection_id=row.id, label=body.decision, defect_type=body.defect_type, labeler_id=body.operator_id))
            s.add(AuditLog(actor=body.operator_id, action="review.decide", entity=f"inspection:{row.id}", before=before,
                           after={"final_result": body.decision, "defect_type": body.defect_type, "reason": body.reason}))
        return self.get(inspection_id)

    # ---------------- truy vấn ----------------

    def get(self, inspection_id: str) -> InspectionOut:
        with self.db.session() as s:
            row = s.get(Inspection, inspection_id)
            if row is None:
                raise NotFound(inspection_id)
            return to_out(row)

    def list(self, *, camera_id=None, status=None, final_result=None, product_code=None, lot_no=None,
             since=None, until=None, limit=100, offset=0) -> list[InspectionOut]:
        q = select(Inspection).order_by(Inspection.captured_at.desc()).limit(min(limit, 1000)).offset(offset)
        for col, val in ((Inspection.camera_id, camera_id), (Inspection.status, status), (Inspection.final_result, final_result),
                         (Inspection.product_code, product_code), (Inspection.lot_no, lot_no)):
            if val:
                q = q.where(col == val)
        if since:
            q = q.where(Inspection.captured_at >= as_utc(since))
        if until:
            q = q.where(Inspection.captured_at < as_utc(until))
        with self.db.session() as s:
            return [to_out(r) for r in s.scalars(q).all()]

    def review_queue(self, camera_id: str | None = None, limit: int = 200) -> list[InspectionOut]:
        q = select(Inspection).where(Inspection.status == InspectionStatus.PENDING_HUMAN.value).order_by(Inspection.status_changed_at).limit(limit)
        if camera_id:
            q = q.where(Inspection.camera_id == camera_id)
        with self.db.session() as s:
            return [to_out(r) for r in s.scalars(q).all()]

    def stats(self, hours: int = 24) -> dict:
        since = utcnow() - timedelta(hours=hours)
        with self.db.session() as s:
            rows = s.execute(
                select(Inspection.camera_id, Inspection.final_result, Inspection.status, Inspection.route_reason, func.count())
                .where(Inspection.captured_at >= since)
                .group_by(Inspection.camera_id, Inspection.final_result, Inspection.status, Inspection.route_reason)
            ).all()
            cost_today = float(s.scalar(select(func.coalesce(func.sum(ClaudeResult.cost_usd), 0)).where(ClaudeResult.created_at >= start_of_day_utc())) or 0)
            claude_calls = s.scalar(select(func.count()).select_from(ClaudeResult).where(ClaudeResult.created_at >= since)) or 0
            claude_errors = s.scalar(select(func.count()).select_from(ClaudeResult).where(ClaudeResult.created_at >= since, ClaudeResult.error.is_not(None))) or 0
            overrides = s.scalar(select(func.count()).select_from(FinalDecision).where(FinalDecision.decided_at >= since, FinalDecision.override_reason.is_not(None))) or 0
        cams: dict[str, dict] = {}
        for cam, final, status, reason, n in rows:
            c = cams.setdefault(cam, {"total": 0, "ok": 0, "ng": 0, "pending": 0, "routed": 0})
            c["total"] += n
            if final == "OK":
                c["ok"] += n
            elif final == "NG":
                c["ng"] += n
            if status in (InspectionStatus.PENDING_HUMAN.value, InspectionStatus.QUEUED_CLAUDE.value):
                c["pending"] += n
            if reason and not reason.startswith("budget") and reason != "fast_error":
                c["routed"] += n
        for c in cams.values():
            decided = c["ok"] + c["ng"]
            c["ng_rate"] = round(c["ng"] / decided, 4) if decided else None
            c["routed_rate"] = round(c["routed"] / c["total"], 4) if c["total"] else None
        return {
            "hours": hours, "cameras": cams,
            "claude": {"calls": claude_calls, "errors": claude_errors, "cost_today_usd": round(cost_today, 4),
                       "daily_budget_usd": self.settings.daily_budget_usd, "mode": self.settings.resolved_claude_mode,
                       "model": self.settings.claude_model},
            "queue_depth": self.queue.depth(CLAUDE_REQUESTS),
            "human_overrides": overrides,
        }

    def audit(self, limit: int = 200) -> list[dict]:
        with self.db.session() as s:
            rows = s.scalars(select(AuditLog).order_by(AuditLog.id.desc()).limit(limit)).all()
            return [{"actor": r.actor, "action": r.action, "entity": r.entity, "before": r.before, "after": r.after, "at": as_utc(r.at)} for r in rows]


def to_event(row: Inspection) -> InspectionEvent:
    return InspectionEvent(
        inspection_id=row.id, line_id=row.line_id, station_id=row.station_id, camera_id=row.camera_id,
        product_code=row.product_code, recipe_version=row.recipe_version, lot_no=row.lot_no, serial_no=row.serial_no,
        captured_at=as_utc(row.captured_at),
        fast=FastLayerResult(engine=row.fast_engine, flow_version=row.flow_version, result=row.fast_result,
                             defect_type=row.fast_defect_type, score=row.fast_score, threshold=row.fast_threshold,
                             margin=row.fast_margin, cycle_ms=row.cycle_ms, details=row.fast_details or {}),
    )


def to_out(row: Inspection) -> InspectionOut:
    c = row.claude_results[-1] if row.claude_results else None
    return InspectionOut(
        inspection_id=row.id, line_id=row.line_id, station_id=row.station_id, camera_id=row.camera_id,
        product_code=row.product_code, recipe_version=row.recipe_version, lot_no=row.lot_no, serial_no=row.serial_no,
        captured_at=as_utc(row.captured_at), received_at=as_utc(row.received_at), fast_result=row.fast_result,
        fast_defect_type=row.fast_defect_type, fast_score=row.fast_score, fast_margin=row.fast_margin, cycle_ms=row.cycle_ms,
        status=InspectionStatus(row.status), route_reason=row.route_reason, final_result=row.final_result, final_source=row.final_source,
        claude=None if c is None else ClaudeResultOut(
            model=c.model, prompt_version=c.prompt_version, result=c.result, defects=c.defects or [], confidence=c.confidence,
            reason=c.reason, agrees_with_fast_layer=c.agrees_with_fast_layer, cost_usd=c.cost_usd, latency_ms=c.latency_ms,
            error=c.error, created_at=as_utc(c.created_at)),
    )
