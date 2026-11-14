from dataclasses import replace

from fastapi.testclient import TestClient

from visionapp.api import create_api
from visionapp.auth import card_hash, normalize_uid
from visionapp.worker import ClaudeWorker

from .conftest import event_dict, post_inspection


def seed(app):
    app.auth.upsert_user("test", "admin", "Quản trị", "admin", password="admin-pw")
    app.auth.upsert_user("test", "op1", "Nguyễn A", "operator", card_uid="04:A1:B2:C3")


def test_uid_normalization_and_hash():
    assert normalize_uid("\x0204:a1:b2:c3\r\n\x03") == "04A1B2C3"
    assert card_hash("04 a1 b2 c3", "p") == card_hash("04A1B2C3", "p") != card_hash("04A1B2C3", "other")


def test_card_and_password_login(client, app):
    seed(app)
    r = client.post("/api/auth/card", json={"card_uid": "04a1b2c3"})
    assert r.status_code == 200 and r.json()["user"]["id"] == "op1"
    tok = r.json()["token"]
    assert client.get("/api/auth/me", headers={"X-Session": tok}).json()["display_name"] == "Nguyễn A"

    assert client.post("/api/auth/card", json={"card_uid": "FFFFFFFF"}).status_code == 401
    assert client.post("/api/auth/password", json={"username": "admin", "password": "sai"}).status_code == 401
    assert client.post("/api/auth/password", json={"username": "admin", "password": "admin-pw"}).status_code == 200

    client.post("/api/auth/logout", headers={"X-Session": tok})
    assert client.get("/api/auth/me", headers={"X-Session": tok}).status_code == 401


def test_decision_uses_session_user_not_body(client, app):
    seed(app)
    post_inspection(client, event_dict("a-1", "NG"))
    ClaudeWorker(app).run_once("t", block_ms=10)
    tok = client.post("/api/auth/card", json={"card_uid": "04A1B2C3"}).json()["token"]
    r = client.post("/api/review/a-1/decision", json={"decision": "NG", "operator_id": "gia-mao"}, headers={"X-Session": tok})
    assert r.status_code == 200
    audit = client.get("/api/audit").json()
    decide = next(a for a in audit if a["action"] == "review.decide")
    assert decide["actor"] == "op1"


def test_require_session(app):
    seed(app)
    app.settings = replace(app.settings, require_session=True)
    c = TestClient(create_api(app))
    post_inspection(c, event_dict("b-1", "NG"))
    ClaudeWorker(app).run_once("t", block_ms=10)
    assert c.post("/api/review/b-1/decision", json={"decision": "NG", "operator_id": "x"}).status_code == 401


def test_user_admin_endpoints(client, app):
    seed(app)
    op = client.post("/api/auth/card", json={"card_uid": "04A1B2C3"}).json()["token"]
    adm = client.post("/api/auth/password", json={"username": "admin", "password": "admin-pw"}).json()["token"]
    assert client.get("/api/users", headers={"X-Session": op}).status_code == 403
    assert client.get("/api/users").status_code == 401
    r = client.put("/api/users/ks1", json={"display_name": "Trần B", "role": "engineer", "card_uid": "11223344"}, headers={"X-Session": adm})
    assert r.status_code == 200 and r.json()["has_card"]
    # Thẻ đã gán cho người khác → từ chối
    r = client.put("/api/users/ks2", json={"display_name": "X", "role": "engineer", "card_uid": "04A1B2C3"}, headers={"X-Session": adm})
    assert r.status_code == 422 and "op1" in r.json()["detail"]
    assert client.delete("/api/users/ks1/card", headers={"X-Session": adm}).status_code == 204
    assert client.post("/api/auth/card", json={"card_uid": "11223344"}).status_code == 401


def test_audit_post_requires_login(client, app):
    seed(app)
    assert client.post("/api/audit", json={"action": "flow.activate", "entity": "flow:CAM3"}).status_code == 401
    tok = client.post("/api/auth/card", json={"card_uid": "04A1B2C3"}).json()["token"]
    r = client.post("/api/audit", json={"action": "flow.activate", "entity": "flow:CAM3", "after": {"version": 5}}, headers={"X-Session": tok})
    assert r.status_code == 201
    a = client.get("/api/audit").json()[0]
    assert a["actor"] == "op1" and a["after"] == {"version": 5}
