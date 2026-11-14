"""Worker Claude: đọc hàng đợi claude_requests, gọi lớp Claude, ghi kết quả (Plan.md mục 5)."""

from __future__ import annotations

import logging
import os
import socket
import threading
import time

from .queue import CLAUDE_REQUESTS
from .services import App

log = logging.getLogger(__name__)


class ClaudeWorker:
    def __init__(self, app: App, concurrency: int = 2):
        self.app = app
        self.concurrency = max(1, concurrency)
        self._stop = threading.Event()
        self._threads: list[threading.Thread] = []

    def run_once(self, consumer: str, block_ms: int = 1000) -> int:
        """Xử lý tối đa 1 message. Trả về số message đã xử lý xong."""
        msgs = self.app.queue.consume(CLAUDE_REQUESTS, consumer, count=1, block_ms=block_ms)
        done = 0
        for msg_id, payload, deliveries in msgs:
            ok = self.app.process_claude_request(payload["inspection_id"], deliveries)
            if ok:
                self.app.queue.ack(CLAUDE_REQUESTS, msg_id)
                done += 1
            # Không ack: message được giao lại sau khi hết lease (lỗi tạm thời, mất mạng…)
        return done

    def _loop(self, consumer: str) -> None:
        log.info("Worker %s bắt đầu", consumer)
        while not self._stop.is_set():
            try:
                self.run_once(consumer)
            except Exception:
                log.exception("Lỗi vòng lặp worker %s", consumer)
                time.sleep(2)

    def start(self) -> None:
        base = f"{socket.gethostname()}-{os.getpid()}"
        for i in range(self.concurrency):
            t = threading.Thread(target=self._loop, args=(f"{base}-{i}",), daemon=True, name=f"claude-worker-{i}")
            t.start()
            self._threads.append(t)

    def stop(self) -> None:
        self._stop.set()
        for t in self._threads:
            t.join(timeout=5)
