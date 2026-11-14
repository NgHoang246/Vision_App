"""Hàng đợi giữa API và worker (Plan.md mục 2).

- RedisStreamQueue: Redis Streams + consumer group (sản xuất, nhiều worker).
- SqlQueue: bảng queue_messages trong database (dev / 1 trạm, không cần Redis).

Cả hai đảm bảo "ít nhất một lần": message chỉ mất khi worker ack; worker chết thì message được giao lại sau lease.
"""

from __future__ import annotations

import json
import time
from datetime import timedelta
from typing import Any, Protocol

from sqlalchemy import func, or_, select

from .db import Database, QueueMessage, utcnow

CLAUDE_REQUESTS = "claude_requests"


class Queue(Protocol):
    def publish(self, stream: str, payload: dict[str, Any]) -> str: ...
    def consume(self, stream: str, consumer: str, count: int = 1, block_ms: int = 1000) -> list[tuple[str, dict[str, Any], int]]: ...
    def ack(self, stream: str, msg_id: str) -> None: ...
    def depth(self, stream: str) -> int: ...


class SqlQueue:
    def __init__(self, db: Database, lease_s: int = 120):
        self.db = db
        self.lease = timedelta(seconds=lease_s)

    def publish(self, stream: str, payload: dict[str, Any]) -> str:
        with self.db.session() as s:
            m = QueueMessage(stream=stream, payload=payload)
            s.add(m)
            s.commit()
            return str(m.id)

    def consume(self, stream: str, consumer: str, count: int = 1, block_ms: int = 1000) -> list[tuple[str, dict[str, Any], int]]:
        deadline = time.monotonic() + block_ms / 1000
        while True:
            now = utcnow()
            with self.db.session() as s, s.begin():
                q = (
                    select(QueueMessage)
                    .where(QueueMessage.stream == stream)
                    .where(or_(QueueMessage.leased_until.is_(None), QueueMessage.leased_until < now))
                    .order_by(QueueMessage.id)
                    .limit(count)
                )
                if self.db.engine.dialect.name == "postgresql":
                    q = q.with_for_update(skip_locked=True)
                rows = s.scalars(q).all()
                for r in rows:
                    r.leased_until = now + self.lease
                    r.consumer = consumer
                    r.deliveries += 1
                out = [(str(r.id), dict(r.payload), r.deliveries) for r in rows]
            if out or time.monotonic() >= deadline:
                return out
            time.sleep(0.2)

    def ack(self, stream: str, msg_id: str) -> None:
        with self.db.session() as s, s.begin():
            m = s.get(QueueMessage, int(msg_id))
            if m is not None:
                s.delete(m)

    def depth(self, stream: str) -> int:
        with self.db.session() as s:
            return s.scalar(select(func.count()).select_from(QueueMessage).where(QueueMessage.stream == stream)) or 0


class RedisStreamQueue:
    GROUP = "visionapp"

    def __init__(self, client: Any, lease_s: int = 120):
        self.r = client
        self.lease_ms = lease_s * 1000
        self._groups: set[str] = set()

    @classmethod
    def from_url(cls, url: str) -> "RedisStreamQueue":
        import redis

        return cls(redis.Redis.from_url(url, decode_responses=True))

    def _ensure_group(self, stream: str) -> None:
        if stream in self._groups:
            return
        try:
            self.r.xgroup_create(stream, self.GROUP, id="0", mkstream=True)
        except Exception as e:  # BUSYGROUP: group đã có
            if "BUSYGROUP" not in str(e):
                raise
        self._groups.add(stream)

    def publish(self, stream: str, payload: dict[str, Any]) -> str:
        self._ensure_group(stream)
        return self.r.xadd(stream, {"data": json.dumps(payload, ensure_ascii=False)})

    def consume(self, stream: str, consumer: str, count: int = 1, block_ms: int = 1000) -> list[tuple[str, dict[str, Any], int]]:
        self._ensure_group(stream)
        # Lấy lại message của worker đã chết (quá lease) trước
        claimed = self.r.xautoclaim(stream, self.GROUP, consumer, min_idle_time=self.lease_ms, start_id="0-0", count=count)
        entries = claimed[1] if claimed else []
        if not entries:
            res = self.r.xreadgroup(self.GROUP, consumer, {stream: ">"}, count=count, block=block_ms)
            entries = res[0][1] if res else []
        out = []
        for msg_id, fields in entries:
            if not fields:  # message đã bị xóa
                self.r.xack(stream, self.GROUP, msg_id)
                continue
            pending = self.r.xpending_range(stream, self.GROUP, min=msg_id, max=msg_id, count=1)
            deliveries = pending[0]["times_delivered"] if pending else 1
            out.append((msg_id, json.loads(fields["data"]), deliveries))
        return out

    def ack(self, stream: str, msg_id: str) -> None:
        self.r.xack(stream, self.GROUP, msg_id)
        self.r.xdel(stream, msg_id)

    def depth(self, stream: str) -> int:
        self._ensure_group(stream)
        return int(self.r.xlen(stream))


def make_queue(db: Database, redis_url: str | None) -> Queue:
    return RedisStreamQueue.from_url(redis_url) if redis_url else SqlQueue(db)
