"""Đăng nhập bằng thẻ RFID / mật khẩu và phiên làm việc (Plan.md mục 10.2).

- Mã thẻ lưu dạng SHA-256(pepper + UID chuẩn hóa), không lưu mã thô.
- Mật khẩu lưu PBKDF2-SHA256 có salt.
- Phiên: token ngẫu nhiên trả cho app, server chỉ lưu SHA-256 của token.
"""

from __future__ import annotations

import hashlib
import hmac
import re
import secrets
from datetime import timedelta

from pydantic import BaseModel
from sqlalchemy import select

from .db import AuditLog, Database, SessionToken, User, utcnow

ROLES = ("operator", "engineer", "admin")
ROLE_RANK = {r: i for i, r in enumerate(ROLES)}
PBKDF2_ITERS = 200_000


class UserOut(BaseModel):
    id: str
    display_name: str
    role: str
    has_card: bool
    active: bool


class LoginOut(BaseModel):
    token: str
    user: UserOut
    expires_in_s: int


class AuthError(Exception):
    pass


def normalize_uid(uid: str) -> str:
    """Bỏ ký tự điều khiển/khoảng trắng/dấu phân cách đầu đọc thêm vào, viết hoa."""
    return re.sub(r"[^0-9A-Za-z]", "", uid or "").upper()


def card_hash(uid: str, pepper: str) -> str:
    n = normalize_uid(uid)
    if len(n) < 4:
        raise AuthError("Mã thẻ không hợp lệ")
    return hashlib.sha256((pepper + ":" + n).encode()).hexdigest()


def hash_password(pw: str) -> str:
    salt = secrets.token_hex(16)
    dk = hashlib.pbkdf2_hmac("sha256", pw.encode(), bytes.fromhex(salt), PBKDF2_ITERS)
    return f"pbkdf2${PBKDF2_ITERS}${salt}${dk.hex()}"


def verify_password(pw: str, stored: str | None) -> bool:
    if not stored:
        return False
    try:
        _, iters, salt, h = stored.split("$")
        dk = hashlib.pbkdf2_hmac("sha256", pw.encode(), bytes.fromhex(salt), int(iters))
        return hmac.compare_digest(dk.hex(), h)
    except ValueError:
        return False


def to_out(u: User) -> UserOut:
    return UserOut(id=u.id, display_name=u.display_name, role=u.role, has_card=u.card_hash is not None, active=u.active)


class AuthService:
    def __init__(self, db: Database, pepper: str, session_hours: int):
        self.db = db
        self.pepper = pepper
        self.ttl = timedelta(hours=session_hours)

    # ---------- đăng nhập ----------

    def _new_session(self, s, user: User, method: str) -> LoginOut:
        token = secrets.token_urlsafe(32)
        s.add(SessionToken(token_hash=hashlib.sha256(token.encode()).hexdigest(), user_id=user.id, method=method,
                           expires_at=utcnow() + self.ttl))
        s.add(AuditLog(actor=user.id, action="auth.login", entity=f"user:{user.id}", before=None, after={"method": method}))
        return LoginOut(token=token, user=to_out(user), expires_in_s=int(self.ttl.total_seconds()))

    def login_card(self, uid: str) -> LoginOut:
        h = card_hash(uid, self.pepper)
        with self.db.session() as s, s.begin():
            u = s.scalars(select(User).where(User.card_hash == h)).first()
            if u is None:
                raise AuthError("Thẻ chưa được đăng ký. Liên hệ quản trị.")
            if not u.active:
                raise AuthError("Tài khoản đã bị khóa")
            return self._new_session(s, u, "card")

    def login_password(self, username: str, password: str) -> LoginOut:
        with self.db.session() as s, s.begin():
            u = s.get(User, username)
            if u is None or not u.active or not verify_password(password, u.password_hash):
                raise AuthError("Sai tên đăng nhập hoặc mật khẩu")
            return self._new_session(s, u, "password")

    def user_for_token(self, token: str | None) -> User | None:
        if not token:
            return None
        th = hashlib.sha256(token.encode()).hexdigest()
        with self.db.session() as s:
            st = s.get(SessionToken, th)
            if st is None or st.revoked:
                return None
            exp = st.expires_at if st.expires_at.tzinfo else st.expires_at.replace(tzinfo=utcnow().tzinfo)
            if exp < utcnow():
                return None
            u = s.get(User, st.user_id)
            return u if u is not None and u.active else None

    def logout(self, token: str) -> None:
        th = hashlib.sha256(token.encode()).hexdigest()
        with self.db.session() as s, s.begin():
            st = s.get(SessionToken, th)
            if st is not None:
                st.revoked = True
                s.add(AuditLog(actor=st.user_id, action="auth.logout", entity=f"user:{st.user_id}", before=None, after=None))

    # ---------- quản lý người dùng ----------

    def list_users(self) -> list[UserOut]:
        with self.db.session() as s:
            return [to_out(u) for u in s.scalars(select(User).order_by(User.id)).all()]

    def upsert_user(self, actor: str, user_id: str, display_name: str, role: str, password: str | None = None,
                    card_uid: str | None = None, active: bool = True) -> UserOut:
        if role not in ROLES:
            raise AuthError(f"Vai trò phải là một trong {ROLES}")
        if not re.fullmatch(r"[A-Za-z0-9._-]{2,60}", user_id):
            raise AuthError("Tên đăng nhập chỉ gồm chữ, số, . _ - (2-60 ký tự)")
        with self.db.session() as s, s.begin():
            u = s.get(User, user_id)
            before = None if u is None else {"display_name": u.display_name, "role": u.role, "active": u.active, "has_card": u.card_hash is not None}
            if u is None:
                u = User(id=user_id, display_name=display_name, role=role, active=active)
                s.add(u)
            u.display_name, u.role, u.active = display_name, role, active
            if password:
                u.password_hash = hash_password(password)
            if card_uid:
                h = card_hash(card_uid, self.pepper)
                other = s.scalars(select(User).where(User.card_hash == h, User.id != user_id)).first()
                if other is not None:
                    raise AuthError(f"Thẻ này đang gán cho {other.id}")
                u.card_hash = h
            s.flush()
            s.add(AuditLog(actor=actor, action="user.upsert", entity=f"user:{user_id}", before=before,
                           after={"display_name": display_name, "role": role, "active": active, "has_card": u.card_hash is not None,
                                  "password_changed": bool(password)}))
            return to_out(u)

    def revoke_card(self, actor: str, user_id: str) -> None:
        with self.db.session() as s, s.begin():
            u = s.get(User, user_id)
            if u is None:
                raise AuthError("Không có người dùng này")
            u.card_hash = None
            s.add(AuditLog(actor=actor, action="user.revoke_card", entity=f"user:{user_id}", before=None, after=None))
