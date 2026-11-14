from dataclasses import replace

from visionapp.api import create_api
from visionapp.claude_inspector import TransientClaudeError
from visionapp.worker import ClaudeWorker

from .conftest import event_dict, post_inspection


def test_health(client):
    r = client.get("/api/health")
    assert r.status_code == 200 and r.json()["claude_mode"] == "mock"


def test_clear_ok_is_auto_decided(client):
    r = post_inspection(client, event_dict("ok-1", "OK", margin=0.9))
    assert r.status_code == 202
    body = r.json()
    assert body["status"] == "AUTO" and not body["routed_to_claude"]
    d = client.get("/api/inspections/ok-1").json()
    assert d["final_result"] == "OK" and d["final_source"] == "fast"


def test_ng_goes_through_claude_then_human(client, app):
    r = post_inspection(client, event_dict("ng-1", "NG"))
    assert r.json()["status"] == "QUEUED_CLAUDE" and r.json()["route_reason"] == "ng"

    assert ClaudeWorker(app).run_once("test", block_ms=10) == 1
    d = client.get("/api/inspections/ng-1").json()
    assert d["status"] == "PENDING_HUMAN"           # NG luôn cần người (recipe ABC-01)
    assert d["claude"]["result"] == "NG" and d["claude"]["model"] == "mock"

    q = client.get("/api/review/queue").json()
    assert [x["inspection_id"] for x in q] == ["ng-1"]

    # Quyết định trùng Claude và tầng nhanh: không cần lý do
    r = client.post("/api/review/ng-1/decision", json={"decision": "NG", "operator_id": "op1", "defect_type": "Xước"})
    assert r.status_code == 200 and r.json()["final_source"] == "human"
    assert client.get("/api/review/queue").json() == []

    # Người thứ hai duyệt cùng ca → 409
    r = client.post("/api/review/ng-1/decision", json={"decision": "NG", "operator_id": "op2"})
    assert r.status_code == 409 and "op1" in r.json()["detail"]

    audit = client.get("/api/audit").json()
    assert audit[0]["action"] == "review.decide" and audit[0]["actor"] == "op1"


def test_override_requires_reason(client, app):
    post_inspection(client, event_dict("ng-2", "NG"))
    ClaudeWorker(app).run_once("test", block_ms=10)
    r = client.post("/api/review/ng-2/decision", json={"decision": "OK", "operator_id": "op1"})
    assert r.status_code == 422
    r = client.post("/api/review/ng-2/decision", json={"decision": "OK", "operator_id": "op1", "reason": "Bụi/bẩn"})
    assert r.status_code == 200 and r.json()["final_result"] == "OK"


def test_unsure_from_claude_goes_to_human(client, app):
    post_inspection(client, event_dict("edge-1", "OK", margin=0.01))
    ClaudeWorker(app).run_once("test", block_ms=10)
    d = client.get("/api/inspections/edge-1").json()
    assert d["route_reason"] == "near_threshold" and d["claude"]["result"] == "UNSURE" and d["status"] == "PENDING_HUMAN"


def test_duplicate_ingest_is_idempotent(client):
    post_inspection(client, event_dict("dup-1", "OK", margin=0.9))
    r = post_inspection(client, event_dict("dup-1", "OK", margin=0.9))
    assert r.status_code == 202 and r.json()["duplicate"]
    assert len(client.get("/api/inspections").json()) == 1


def test_transient_errors_retry_then_human(client, app):
    class Flaky:
        def inspect(self, *a):
            raise TransientClaudeError("APIConnectionError: mất mạng")

    app.inspector = Flaky()
    post_inspection(client, event_dict("net-1", "NG"))
    w = ClaudeWorker(app)
    # max_attempts = 3: hai lần đầu giữ message để thử lại, lần ba chuyển người duyệt
    assert w.run_once("t", block_ms=10) == 0
    assert client.get("/api/inspections/net-1").json()["status"] == "QUEUED_CLAUDE"
    assert w.run_once("t", block_ms=10) == 0
    assert w.run_once("t", block_ms=10) == 1
    d = client.get("/api/inspections/net-1").json()
    assert d["status"] == "PENDING_HUMAN" and "mất mạng" in d["claude"]["error"]


def test_bad_input_and_filters(client):
    r = client.post("/api/inspections", data={"event": "{}"}, files={"image": ("a.png", b"x", "image/png")})
    assert r.status_code == 422
    r = client.post("/api/inspections", data={"event": "{}"}, files={"image": ("a.exe", b"x", "application/octet-stream")})
    assert r.status_code in (415, 422)
    post_inspection(client, event_dict("f-1", "OK", margin=0.9))
    assert client.get("/api/inspections", params={"camera_id": "CAM9"}).json() == []
    assert client.get("/api/inspections/f-1/image").status_code == 200
    assert client.get("/api/inspections/none").status_code == 404


def test_stats(client, app):
    post_inspection(client, event_dict("s-1", "OK", margin=0.9))
    post_inspection(client, event_dict("s-2", "NG"))
    ClaudeWorker(app).run_once("t", block_ms=10)
    st = client.get("/api/stats/summary", params={"hours": 24 * 30}).json()
    cam = st["cameras"]["CAM3"]
    assert cam["total"] == 2 and cam["ok"] == 1 and cam["pending"] == 1 and cam["routed"] == 1
    assert st["claude"]["calls"] == 1 and st["queue_depth"] == 0


def test_api_key(app):
    from fastapi.testclient import TestClient
    app.settings = replace(app.settings, api_key="secret")
    c = TestClient(create_api(app))
    assert c.get("/api/inspections").status_code == 401
    assert c.get("/api/inspections", headers={"X-Api-Key": "secret"}).status_code == 200
    assert c.get("/api/health").status_code == 200  # health không cần khóa
