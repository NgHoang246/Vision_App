"""API nội bộ cho app desktop (Plan.md mục 3): nhận kết quả kiểm tra, hàng đợi duyệt (S8), lịch sử (S9), thống kê (S10)."""

from __future__ import annotations

import json
from datetime import datetime

from fastapi import Depends, FastAPI, File, Form, Header, HTTPException, Query, UploadFile
from fastapi.responses import FileResponse, RedirectResponse
from pydantic import ValidationError

from typing import Any

from pydantic import BaseModel

from .auth import ROLE_RANK, ROLES, AuthError, LoginOut, UserOut
from .auth import to_out as user_out
from .schemas import IngestResponse, InspectionEvent, InspectionOut, InspectionStatus, ReviewDecisionIn
from .services import App, ConflictError, NotFound


class CardLoginIn(BaseModel):
    card_uid: str


class PasswordLoginIn(BaseModel):
    username: str
    password: str


class UserIn(BaseModel):
    display_name: str
    role: str = "operator"
    password: str | None = None
    card_uid: str | None = None
    active: bool = True


class AuditIn(BaseModel):
    action: str
    entity: str
    before: dict[str, Any] | None = None
    after: dict[str, Any] | None = None

ALLOWED_EXT = {"png": "png", "jpg": "jpg", "jpeg": "jpg", "bmp": "bmp"}
MAX_IMAGE_BYTES = 40 * 1024 * 1024


def create_api(app_state: App) -> FastAPI:
    api = FastAPI(title="Vision App backend", version="0.1.0")

    def auth(x_api_key: str | None = Header(default=None)) -> None:
        expected = app_state.settings.api_key
        if expected and x_api_key != expected:
            raise HTTPException(401, "Sai hoặc thiếu X-Api-Key")

    deps = [Depends(auth)]

    def current_user(x_session: str | None = Header(default=None)):
        return app_state.auth.user_for_token(x_session)

    def require_user(user=Depends(current_user)):
        if user is None:
            raise HTTPException(401, "Cần đăng nhập (quẹt thẻ hoặc mật khẩu)")
        return user

    def require_role(min_role: str):
        def dep(user=Depends(require_user)):
            if ROLE_RANK.get(user.role, -1) < ROLE_RANK[min_role]:
                raise HTTPException(403, f"Cần quyền {min_role}")
            return user
        return dep

    # ---------- đăng nhập ----------

    @api.post("/api/auth/card", response_model=LoginOut, dependencies=deps)
    def login_card(body: CardLoginIn) -> LoginOut:
        try:
            return app_state.auth.login_card(body.card_uid)
        except AuthError as e:
            raise HTTPException(401, str(e))

    @api.post("/api/auth/password", response_model=LoginOut, dependencies=deps)
    def login_password(body: PasswordLoginIn) -> LoginOut:
        try:
            return app_state.auth.login_password(body.username, body.password)
        except AuthError as e:
            raise HTTPException(401, str(e))

    @api.post("/api/auth/logout", status_code=204, dependencies=deps)
    def logout(x_session: str | None = Header(default=None)) -> None:
        if x_session:
            app_state.auth.logout(x_session)

    @api.get("/api/auth/me", response_model=UserOut, dependencies=deps)
    def me(user=Depends(require_user)) -> UserOut:
        return user_out(user)

    @api.get("/api/users", response_model=list[UserOut], dependencies=deps)
    def users(_=Depends(require_role("admin"))) -> list[UserOut]:
        return app_state.auth.list_users()

    @api.put("/api/users/{user_id}", response_model=UserOut, dependencies=deps)
    def upsert_user(user_id: str, body: UserIn, admin=Depends(require_role("admin"))) -> UserOut:
        try:
            return app_state.auth.upsert_user(admin.id, user_id, body.display_name, body.role, body.password, body.card_uid, body.active)
        except AuthError as e:
            raise HTTPException(422, str(e))

    @api.delete("/api/users/{user_id}/card", status_code=204, dependencies=deps)
    def revoke_card(user_id: str, admin=Depends(require_role("admin"))) -> None:
        try:
            app_state.auth.revoke_card(admin.id, user_id)
        except AuthError as e:
            raise HTTPException(404, str(e))

    @api.post("/api/audit", status_code=201, dependencies=deps)
    def add_audit(body: AuditIn, user=Depends(require_user)) -> dict:
        # App ghi các thay đổi phía trạm (kích hoạt flow, đổi tham số…) vào audit log chung
        app_state.record_audit(user.id, body.action, body.entity, body.before, body.after)
        return {"ok": True}

    @api.get("/", include_in_schema=False)
    def root() -> RedirectResponse:
        # Mở http://127.0.0.1:8000 trên trình duyệt → trang tài liệu API
        return RedirectResponse("/docs")

    @api.get("/api/health")
    def health() -> dict:
        from . import __version__
        s = app_state.settings
        return {"status": "ok", "version": __version__, "claude_mode": s.resolved_claude_mode, "claude_model": s.claude_model,
                "queue": "redis" if s.redis_url else "database", "database": app_state.db.engine.dialect.name}

    @api.post("/api/inspections", response_model=IngestResponse, status_code=202, dependencies=deps)
    async def ingest(event: str = Form(..., description="InspectionEvent dạng JSON"), image: UploadFile = File(...)) -> IngestResponse:
        try:
            ev = InspectionEvent.model_validate(json.loads(event))
        except (ValidationError, json.JSONDecodeError) as e:
            raise HTTPException(422, f"Event không hợp lệ: {e}") from e
        ext = ALLOWED_EXT.get((image.filename or "").rsplit(".", 1)[-1].lower())
        if ext is None:
            raise HTTPException(415, "Ảnh phải là .png, .jpg hoặc .bmp")
        data = await image.read()
        if not data or len(data) > MAX_IMAGE_BYTES:
            raise HTTPException(413, "Ảnh rỗng hoặc quá lớn")
        return app_state.ingest(ev, data, ext)

    @api.get("/api/inspections", response_model=list[InspectionOut], dependencies=deps)
    def list_inspections(camera_id: str | None = None, status: InspectionStatus | None = None, final_result: str | None = None,
                         product_code: str | None = None, lot_no: str | None = None, since: datetime | None = None,
                         until: datetime | None = None, limit: int = Query(100, le=1000), offset: int = 0) -> list[InspectionOut]:
        return app_state.list(camera_id=camera_id, status=status.value if status else None, final_result=final_result,
                              product_code=product_code, lot_no=lot_no, since=since, until=until, limit=limit, offset=offset)

    @api.get("/api/inspections/{inspection_id}", response_model=InspectionOut, dependencies=deps)
    def get_inspection(inspection_id: str) -> InspectionOut:
        try:
            return app_state.get(inspection_id)
        except NotFound:
            raise HTTPException(404, "Không có inspection này")

    @api.get("/api/inspections/{inspection_id}/image", dependencies=deps)
    def get_image(inspection_id: str, sent: bool = False) -> FileResponse:
        from .db import Inspection
        with app_state.db.session() as s:
            row = s.get(Inspection, inspection_id)
            if row is None:
                raise HTTPException(404, "Không có inspection này")
            rel = f"sent/{row.id}.png" if sent else row.image_path
        try:
            path = app_state.images.path(rel)
        except ValueError:
            raise HTTPException(400, "Đường dẫn ảnh không hợp lệ")
        if not path.exists():
            raise HTTPException(404, "Không có ảnh")
        return FileResponse(path)

    @api.get("/api/review/queue", response_model=list[InspectionOut], dependencies=deps)
    def review_queue(camera_id: str | None = None, limit: int = Query(200, le=1000)) -> list[InspectionOut]:
        return app_state.review_queue(camera_id, limit)

    @api.post("/api/review/{inspection_id}/decision", response_model=InspectionOut, dependencies=deps)
    def decide(inspection_id: str, body: ReviewDecisionIn, user=Depends(current_user)) -> InspectionOut:
        if user is None and app_state.settings.require_session:
            raise HTTPException(401, "Cần đăng nhập để duyệt")
        try:
            return app_state.decide(inspection_id, body, operator=user.id if user else None)
        except NotFound:
            raise HTTPException(404, "Không có inspection này")
        except ConflictError as e:
            raise HTTPException(409, str(e))
        except ValueError as e:
            raise HTTPException(422, str(e))

    @api.get("/api/stats/summary", dependencies=deps)
    def stats(hours: int = Query(24, ge=1, le=24 * 31)) -> dict:
        return app_state.stats(hours)

    @api.get("/api/recipes", dependencies=deps)
    def recipes() -> list[dict]:
        return [r.model_dump() for r in app_state.recipes.all()]

    @api.get("/api/recipes/{product_code}", dependencies=deps)
    def recipe(product_code: str) -> dict:
        return app_state.recipes.get(product_code).model_dump()

    @api.get("/api/audit", dependencies=deps)
    def audit(limit: int = Query(200, le=2000)) -> list[dict]:
        return app_state.audit(limit)

    return api
