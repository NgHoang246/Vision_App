"""Chạy backend.

  python -m visionapp all      API + worker Claude trong một tiến trình (dev / 1 trạm)
  python -m visionapp api      chỉ API
  python -m visionapp worker   chỉ worker Claude (chạy nhiều tiến trình khi dùng Redis)
"""

from __future__ import annotations

import argparse
import logging
import signal
import threading

from .claude_inspector import make_inspector
from .config import get_settings
from .db import Database
from .queue import make_queue
from .recipes import RecipeStore
from .services import App
from .storage import ImageStore


def build_app() -> App:
    s = get_settings()
    db = Database(s.db_url)
    db.create_all()
    recipes = RecipeStore(s.recipes_dir)
    return App(settings=s, db=db, queue=make_queue(db, s.redis_url), images=ImageStore(s.images_dir),
               recipes=recipes, inspector=make_inspector(s, recipes))


def main() -> None:
    p = argparse.ArgumentParser(prog="visionapp")
    p.add_argument("mode", choices=["all", "api", "worker", "user"])
    p.add_argument("--host", default="127.0.0.1", help="0.0.0.0 để app desktop máy khác gọi tới (nhớ đặt VISIONAPP_API_KEY)")
    p.add_argument("--port", type=int, default=8000)
    p.add_argument("--workers", type=int, default=2, help="Số luồng gọi Claude song song")
    # visionapp user --id admin --name "Quản trị" --role admin --password ... [--card UID]
    p.add_argument("--id")
    p.add_argument("--name")
    p.add_argument("--role", default="operator", choices=["operator", "engineer", "admin"])
    p.add_argument("--password")
    p.add_argument("--card", help="Mã UID thẻ RFID")
    args = p.parse_args()

    if args.mode == "user":
        if not args.id:
            p.error("user cần --id")
        u = build_app().auth.upsert_user("cli", args.id, args.name or args.id, args.role, args.password, args.card)
        print(f"Đã lưu người dùng {u.id} ({u.role}) · thẻ: {'có' if u.has_card else 'chưa'}")
        return

    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    app = build_app()
    s = app.settings
    logging.getLogger("visionapp").info("Claude: %s (%s) · DB: %s · Queue: %s", s.resolved_claude_mode, s.claude_model,
                                        app.db.engine.dialect.name, "redis" if s.redis_url else "database")

    from .worker import ClaudeWorker
    worker = ClaudeWorker(app, args.workers) if args.mode in ("all", "worker") else None
    if worker:
        worker.start()

    if args.mode in ("all", "api"):
        import uvicorn
        from .api import create_api
        uvicorn.run(create_api(app), host=args.host, port=args.port, log_level="info")
    else:
        stop = threading.Event()
        signal.signal(signal.SIGINT, lambda *_: stop.set())
        signal.signal(signal.SIGTERM, lambda *_: stop.set())
        stop.wait()
    if worker:
        worker.stop()


if __name__ == "__main__":
    main()
