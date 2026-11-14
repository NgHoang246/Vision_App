"""Lưu ảnh theo inspection_id (Plan.md mục 6). Bản đầu: thư mục cục bộ / NAS. MinIO: thay lớp này, giữ interface."""

from __future__ import annotations

import re
from datetime import datetime
from pathlib import Path

_SAFE = re.compile(r"[^A-Za-z0-9._-]")


def safe_name(s: str) -> str:
    return _SAFE.sub("_", s)[:150]


class ImageStore:
    def __init__(self, root: Path):
        self.root = root

    def save_raw(self, line_id: str, captured_at: datetime, inspection_id: str, data: bytes, ext: str) -> str:
        """Lưu ảnh gốc: raw/<line>/<yyyy>/<mm>/<dd>/<inspection_id>.<ext>. Trả về đường dẫn tương đối."""
        rel = Path("raw") / safe_name(line_id) / f"{captured_at:%Y}" / f"{captured_at:%m}" / f"{captured_at:%d}" / f"{safe_name(inspection_id)}.{ext}"
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return rel.as_posix()

    def save_sent(self, inspection_id: str, data: bytes, ext: str) -> str:
        """Lưu đúng bản ảnh (ROI, đã resize) đã gửi Claude, để truy vết."""
        rel = Path("sent") / f"{safe_name(inspection_id)}.{ext}"
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return rel.as_posix()

    def path(self, rel: str) -> Path:
        p = (self.root / rel).resolve()
        if self.root.resolve() not in p.parents:
            raise ValueError("Đường dẫn ảnh nằm ngoài thư mục lưu trữ")
        return p

    def read(self, rel: str) -> bytes:
        return self.path(rel).read_bytes()
