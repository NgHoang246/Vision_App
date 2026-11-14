from __future__ import annotations

import io
import json
import random
from dataclasses import replace
from datetime import datetime, timezone

import pytest
from PIL import Image

from visionapp.claude_inspector import MockInspector
from visionapp.config import BACKEND_DIR, Settings
from visionapp.db import Database
from visionapp.queue import SqlQueue
from visionapp.recipes import RecipeStore
from visionapp.services import App
from visionapp.storage import ImageStore


def png_bytes(w: int = 64, h: int = 48) -> bytes:
    buf = io.BytesIO()
    Image.new("L", (w, h), 128).save(buf, format="PNG")
    return buf.getvalue()


def event_dict(iid: str, result: str = "NG", margin: float | None = 0.6, defect: str | None = "Xước", product: str = "ABC-01") -> dict:
    return {
        "inspection_id": iid, "line_id": "LINE1", "station_id": "ST2", "camera_id": "CAM3", "product_code": product,
        "recipe_version": "v4", "captured_at": datetime(2026, 11, 13, 10, 41, 7, tzinfo=timezone.utc).isoformat(),
        "fast": {"result": result, "defect_type": defect if result == "NG" else None, "margin": margin, "cycle_ms": 29.5,
                 "flow_version": "v4", "details": {"Đo độ rộng.Độ rộng": 12.02}},
    }


@pytest.fixture
def settings(tmp_path) -> Settings:
    return replace(Settings(), data_dir=tmp_path, database_url=None, redis_url=None, api_key=None,
                   recipes_dir=BACKEND_DIR / "recipes", prompts_dir=BACKEND_DIR / "prompts",
                   claude_mode="mock", daily_budget_usd=20, claude_max_attempts=3)


@pytest.fixture
def app(settings) -> App:
    db = Database(settings.db_url)
    db.create_all()
    recipes = RecipeStore(settings.recipes_dir)
    return App(settings=settings, db=db, queue=SqlQueue(db, lease_s=0), images=ImageStore(settings.images_dir),
               recipes=recipes, inspector=MockInspector(settings), rng=random.Random(1))


@pytest.fixture
def client(app):
    from fastapi.testclient import TestClient
    from visionapp.api import create_api
    return TestClient(create_api(app))


def post_inspection(client, ev: dict, headers: dict | None = None):
    return client.post("/api/inspections", data={"event": json.dumps(ev)},
                       files={"image": ("img.png", png_bytes(), "image/png")}, headers=headers or {})
