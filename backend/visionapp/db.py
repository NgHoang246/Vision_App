"""Bảng dữ liệu (Plan.md mục 6). SQLite khi dev, PostgreSQL khi sản xuất (đổi VISIONAPP_DATABASE_URL)."""

from __future__ import annotations

from datetime import datetime, timezone
from typing import Any

from sqlalchemy import JSON, Boolean, DateTime, Float, ForeignKey, Integer, String, Text, create_engine, event
from sqlalchemy.engine import Engine
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column, relationship, sessionmaker


def utcnow() -> datetime:
    return datetime.now(timezone.utc)


class Base(DeclarativeBase):
    pass


class Inspection(Base):
    __tablename__ = "inspections"

    id: Mapped[str] = mapped_column(String(120), primary_key=True)
    line_id: Mapped[str] = mapped_column(String(40), index=True)
    station_id: Mapped[str] = mapped_column(String(40), index=True)
    camera_id: Mapped[str] = mapped_column(String(20), index=True)
    product_code: Mapped[str] = mapped_column(String(60), index=True)
    recipe_version: Mapped[str] = mapped_column(String(40), default="")
    lot_no: Mapped[str | None] = mapped_column(String(60), index=True)
    serial_no: Mapped[str | None] = mapped_column(String(80), index=True)
    captured_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), index=True)
    received_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    image_path: Mapped[str] = mapped_column(String(400))

    fast_engine: Mapped[str] = mapped_column(String(30))
    flow_version: Mapped[str] = mapped_column(String(40), default="")
    fast_result: Mapped[str] = mapped_column(String(10), index=True)
    fast_defect_type: Mapped[str | None] = mapped_column(String(40))
    fast_score: Mapped[float | None] = mapped_column(Float)
    fast_threshold: Mapped[float | None] = mapped_column(Float)
    fast_margin: Mapped[float | None] = mapped_column(Float)
    cycle_ms: Mapped[float] = mapped_column(Float, default=0)
    fast_details: Mapped[dict[str, Any]] = mapped_column(JSON, default=dict)

    route_reason: Mapped[str | None] = mapped_column(String(40))
    status: Mapped[str] = mapped_column(String(20), index=True)
    status_changed_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    final_result: Mapped[str | None] = mapped_column(String(10), index=True)
    final_source: Mapped[str | None] = mapped_column(String(10))

    claude_results: Mapped[list["ClaudeResult"]] = relationship(back_populates="inspection", order_by="ClaudeResult.id")


class ClaudeResult(Base):
    __tablename__ = "claude_results"

    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=True)
    inspection_id: Mapped[str] = mapped_column(ForeignKey("inspections.id"), index=True)
    model: Mapped[str] = mapped_column(String(60))
    prompt_version: Mapped[str] = mapped_column(String(40))
    result: Mapped[str | None] = mapped_column(String(10))
    defects: Mapped[list[dict[str, Any]]] = mapped_column(JSON, default=list)
    confidence: Mapped[float | None] = mapped_column(Float)
    reason: Mapped[str | None] = mapped_column(Text)
    agrees_with_fast_layer: Mapped[bool | None] = mapped_column(Boolean)
    stop_reason: Mapped[str | None] = mapped_column(String(30))
    input_tokens: Mapped[int] = mapped_column(Integer, default=0)
    output_tokens: Mapped[int] = mapped_column(Integer, default=0)
    cache_read_tokens: Mapped[int] = mapped_column(Integer, default=0)
    cache_write_tokens: Mapped[int] = mapped_column(Integer, default=0)
    cost_usd: Mapped[float] = mapped_column(Float, default=0)
    latency_ms: Mapped[float] = mapped_column(Float, default=0)
    request_id: Mapped[str | None] = mapped_column(String(80))
    error: Mapped[str | None] = mapped_column(Text)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, index=True)

    inspection: Mapped[Inspection] = relationship(back_populates="claude_results")


class FinalDecision(Base):
    __tablename__ = "final_decisions"

    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=True)
    inspection_id: Mapped[str] = mapped_column(ForeignKey("inspections.id"), index=True)
    decision: Mapped[str] = mapped_column(String(10))
    source: Mapped[str] = mapped_column(String(10))  # fast / claude / human
    operator_id: Mapped[str | None] = mapped_column(String(60))
    override_reason: Mapped[str | None] = mapped_column(Text)
    decided_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


class Label(Base):
    __tablename__ = "labels"

    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=True)
    inspection_id: Mapped[str] = mapped_column(ForeignKey("inspections.id"), index=True)
    label: Mapped[str] = mapped_column(String(10))
    defect_type: Mapped[str | None] = mapped_column(String(40))
    labeler_id: Mapped[str] = mapped_column(String(60))
    dataset_split: Mapped[str | None] = mapped_column(String(10))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


class AuditLog(Base):
    __tablename__ = "audit_log"

    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=True)
    actor: Mapped[str] = mapped_column(String(60))
    action: Mapped[str] = mapped_column(String(60))
    entity: Mapped[str] = mapped_column(String(160))
    before: Mapped[dict[str, Any] | None] = mapped_column(JSON)
    after: Mapped[dict[str, Any] | None] = mapped_column(JSON)
    at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, index=True)


class User(Base):
    """Người dùng app (Plan.md mục 10.2). Thẻ RFID và mật khẩu chỉ lưu dạng hash."""

    __tablename__ = "users"

    id: Mapped[str] = mapped_column(String(60), primary_key=True)  # tên đăng nhập
    display_name: Mapped[str] = mapped_column(String(120))
    role: Mapped[str] = mapped_column(String(20))  # operator / engineer / admin
    card_hash: Mapped[str | None] = mapped_column(String(64), unique=True, index=True)
    password_hash: Mapped[str | None] = mapped_column(String(200))
    active: Mapped[bool] = mapped_column(Boolean, default=True)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


class SessionToken(Base):
    __tablename__ = "sessions"

    token_hash: Mapped[str] = mapped_column(String(64), primary_key=True)
    user_id: Mapped[str] = mapped_column(ForeignKey("users.id"), index=True)
    method: Mapped[str] = mapped_column(String(10))  # card / password
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    expires_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    revoked: Mapped[bool] = mapped_column(Boolean, default=False)


class QueueMessage(Base):
    """Hàng đợi trong database (dùng khi không có Redis)."""

    __tablename__ = "queue_messages"

    id: Mapped[int] = mapped_column(Integer, primary_key=True, autoincrement=True)
    stream: Mapped[str] = mapped_column(String(60), index=True)
    payload: Mapped[dict[str, Any]] = mapped_column(JSON)
    leased_until: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), index=True)
    consumer: Mapped[str | None] = mapped_column(String(60))
    deliveries: Mapped[int] = mapped_column(Integer, default=0)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


def make_engine(url: str) -> Engine:
    if url.startswith("sqlite"):
        engine = create_engine(url, connect_args={"check_same_thread": False, "timeout": 30})

        @event.listens_for(engine, "connect")
        def _sqlite_pragmas(conn, _):  # WAL: API và worker đọc/ghi song song an toàn hơn
            cur = conn.cursor()
            cur.execute("PRAGMA journal_mode=WAL")
            cur.execute("PRAGMA foreign_keys=ON")
            cur.close()

        return engine
    return create_engine(url, pool_pre_ping=True)


class Database:
    def __init__(self, url: str):
        self.engine = make_engine(url)
        self.session = sessionmaker(self.engine, expire_on_commit=False)

    def create_all(self) -> None:
        # Bản đầu dùng create_all; khi lên PostgreSQL sản xuất thì chuyển sang Alembic migration.
        Base.metadata.create_all(self.engine)
