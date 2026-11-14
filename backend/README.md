# Vision App — backend (Python)

Hiện thực phần backend trong `Plan_App/Plan.md` mục 2–8: nhận kết quả kiểm tra từ app desktop, định tuyến ca khó sang Claude, lưu trữ và truy vết, hàng đợi người duyệt, thống kê.

> **Trạng thái (2026-11-13):** 30/30 test đạt. Đã chạy đầu-cuối: app WPF bấm "Gửi lên server" → API nhận ca NG + ảnh → định tuyến → worker → Claude (giả lập) → hàng đợi duyệt. **Chưa gọi Claude API thật** (máy chưa có `ANTHROPIC_API_KEY`), **chưa chạy với PostgreSQL/Redis thật** (chưa có Docker; Redis Streams đã test bằng fakeredis).

## Luồng dữ liệu

```
App desktop (C#) ──POST /api/inspections (event JSON + ảnh)──▶ API
   │                                                            │ lưu ảnh + bản ghi, router quyết định
   │                                                            ├─ không gửi Claude → AUTO (kết quả = tầng nhanh)
   │                                                            └─ gửi Claude → hàng đợi claude_requests
   │                                                                              │
   │                                                     worker Claude ◀───────────┘
   │                                                            │ ROI + resize, prompt có cache, structured outputs
   │                                                            ├─ đồng ý + tin cậy cao → DECIDED (tự chốt)
   │                                                            └─ NG / UNSURE / bất đồng / lỗi → PENDING_HUMAN
   └──GET /api/review/queue, POST /api/review/{id}/decision (màn Duyệt S8) ◀─┘ → nhãn huấn luyện + audit log
```

## Cấu trúc

| File | Vai trò |
| --- | --- |
| `visionapp/schemas.py` | Schema chung: `InspectionEvent`, `FastLayerResult`, `ClaudeVerdict`, … (khớp `VisionApp.Publishing` bên C#) |
| `visionapp/router.py` | Chọn ca gửi Claude (sát ngưỡng, loại lỗi, mọi NG, lấy mẫu ngẫu nhiên, ngân sách ngày) và quyết định sau khi Claude trả lời |
| `visionapp/claude_inspector.py` | Lớp Claude: cắt ROI, thu nhỏ ảnh, prompt theo phiên bản (cache), ảnh tham chiếu (cache), `beta.messages.parse` với `ClaudeVerdict`, fallback khi bị từ chối, tính chi phí, phân loại lỗi tạm thời / lỗi cấu hình |
| `visionapp/services.py` | Nghiệp vụ: ingest (idempotent), xử lý kết quả Claude, quyết định của người (bắt buộc lý do khi ghi đè, chống 2 người duyệt cùng ca), truy vấn, thống kê |
| `visionapp/queue.py` | Hàng đợi "ít nhất một lần": Redis Streams (sản xuất) hoặc bảng trong database (dev) |
| `visionapp/db.py` | Bảng `inspections`, `claude_results`, `final_decisions`, `labels`, `audit_log` (SQLite / PostgreSQL) |
| `visionapp/api.py` | FastAPI cho app desktop |
| `recipes/*.yaml` | Quy tắc theo sản phẩm (định tuyến, tự chốt, ROI, ảnh tham chiếu, phiên bản prompt) |
| `prompts/<sản phẩm>/vNNN.md` | Prompt có phiên bản (tiêu chuẩn lỗi) |

## Chạy trên máy dev

```
cd backend
python -m venv .venv
.venv\Scripts\python -m pip install -e ".[dev]"
.venv\Scripts\python -m pytest
.venv\Scripts\python -m visionapp all          # API http://127.0.0.1:8000 + worker; tài liệu API: /docs
```

Trong VS Code: *Tasks: Run Task* → `backend: run` / `backend: test`.

- Không có `ANTHROPIC_API_KEY` → Claude chạy **giả lập** (`claude_mode: mock` ở `/api/health`), không tốn tiền.
- Gọi Claude thật: đặt `ANTHROPIC_API_KEY` (hoặc đăng nhập `ant auth login` rồi đặt `VISIONAPP_CLAUDE_MODE=api`). Model mặc định `claude-opus-5-5`, effort `medium`, giới hạn chi tiêu ngày `VISIONAPP_DAILY_BUDGET_USD` (mặc định 20 USD; vượt thì chỉ gửi ca sát ngưỡng, vượt 150% thì dừng).
- App desktop gửi tới `VISIONAPP_SERVER` (mặc định `http://127.0.0.1:8000`).

Các biến cấu hình: `.env.example`.

## Sản xuất

`deploy/docker-compose.yml`: PostgreSQL + Redis + API + worker Claude (chưa chạy thử). Trước khi mở API ra mạng LAN: đặt `VISIONAPP_API_KEY` (app đặt cùng giá trị), chạy `--host 0.0.0.0`, tường lửa chỉ cho PC trạm truy cập; chỉ worker Claude cần ra internet (Plan.md mục 8).

## Người dùng và đăng nhập

```
.venv\Scripts\python -m visionapp user --id admin --name "Quản trị" --role admin --password <mật-khẩu>
.venv\Scripts\python -m visionapp user --id ks1 --name "Trần B" --role engineer --password <mk> --card 04A1B2C3
```

- Thẻ RFID và mật khẩu chỉ lưu dạng hash (SHA-256 có pepper / PBKDF2). Đặt `VISIONAPP_CARD_PEPPER` riêng cho mỗi nhà máy trước khi gán thẻ.
- App gửi token phiên qua header `X-Session`; người duyệt / người kích hoạt flow lấy từ phiên, không lấy từ dữ liệu app gửi.
- Sản xuất: đặt `VISIONAPP_REQUIRE_SESSION=true` để mọi quyết định duyệt bắt buộc đăng nhập.

## API chính

| Method | Đường dẫn | Dùng cho |
| --- | --- | --- |
| POST | `/api/inspections` | App gửi kết quả + ảnh (multipart: `event`, `image`) |
| GET | `/api/inspections` | Lịch sử / truy vết (lọc camera, trạng thái, kết quả, lô, thời gian) — màn S9 |
| GET | `/api/inspections/{id}` · `/image` · `/image?sent=true` | Chi tiết, ảnh gốc, ảnh đã gửi Claude |
| GET | `/api/review/queue` | Hàng đợi duyệt — màn S8 |
| POST | `/api/review/{id}/decision` | Quyết định của người (409 nếu đã có người duyệt) |
| GET | `/api/stats/summary?hours=24` | Thống kê — màn S10 |
| GET | `/api/recipes`, `/api/audit`, `/api/health` | Recipe, audit log, trạng thái |
| POST | `/api/auth/card`, `/api/auth/password`, `/api/auth/logout`; GET `/api/auth/me` | Đăng nhập thẻ / mật khẩu, đăng xuất |
| GET/PUT/DELETE | `/api/users`, `/api/users/{id}`, `/api/users/{id}/card` | Quản lý người dùng, gán / thu hồi thẻ (admin) |
| POST | `/api/audit` | App ghi thay đổi phía trạm (kích hoạt flow…) — cần đăng nhập |

## Chưa làm

- Màn quản lý người dùng trong app (hiện dùng lệnh CLI hoặc API `/api/users`).
- Lưu ảnh lên MinIO (hiện lưu thư mục / NAS), migration Alembic cho PostgreSQL, Prometheus/Grafana, `plc_bridge`.
- Chạy golden set qua Batch API khi đổi prompt (Plan.md mục 7).
