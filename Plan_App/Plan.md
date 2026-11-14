# Kế hoạch build ứng dụng Vision công nghiệp tích hợp Claude

Cập nhật: 2026-11-13

> Phương án đã chọn: **B** — app C# + VisionPro (camera công nghiệp thường) giữ ở mức tối thiểu; mọi logic khác viết bằng Python.

## 1. Mục tiêu, phạm vi và tiêu chí thành công

Mục tiêu: trong khoảng 16–20 tuần, đưa vào vận hành một hệ thống kiểm tra ngoại quan 2 tầng trên 1 dây chuyền thí điểm. Tầng nhanh (VisionPro ToolBlock) quyết định phần lớn sản phẩm; Claude chỉ xử lý ca không chắc chắn, ca lỗi mới và mẫu kiểm định.

**Trong phạm vi (phần mềm):** bước publish trong app C#, định tuyến, lớp Claude, lưu trữ và truy vết, giám sát PLC/MES, giao diện vận hành, dashboard giám sát, CI/CD và đánh giá.

**Ngoài phạm vi:** chọn camera, ống kính, ánh sáng, cơ khí (giả định đã có và ổn định).

**Giả định cần xác nhận:**

| Hạng mục | Giả định | Ảnh hưởng nếu sai |
| --- | --- | --- |
| Ngôn ngữ | C# (.NET Framework) cho app VisionPro; Python 3.11+ cho lớp Claude, đánh giá, train | Hai ngôn ngữ giao tiếp qua Redis và schema chung |
| Tầng nhanh | VisionPro đã có giấy phép, chạy trong app C# với camera thường; YOLO/anomaly chỉ bổ sung khi cần | Giấy phép quyết định có dùng được Deep Learning hay không |
| Tốc độ dây chuyền | ≤ 60 sản phẩm/phút, tỷ lệ gửi Claude ≤ 5% | Tốc độ cao hơn cần tối ưu hàng đợi và ngưỡng định tuyến |
| Kết nối internet | PC có đường ra internet được kiểm soát | Không có thì lớp Claude chỉ chạy offline/batch |
| Triển khai | 1 PC công nghiệp (Windows, chạy app VisionPro) + 1 server nội bộ (Python, Redis, DB) | Ảnh hưởng thiết kế container và lưu trữ |

**Tiêu chí thành công (đo trên golden set và 4 tuần chạy song song):**

- Tỷ lệ bỏ sót lỗi (false negative) không cao hơn kiểm tra thủ công hiện tại; mục tiêu cụ thể đặt sau khi có số liệu cơ sở.
- Tỷ lệ báo nhầm (false positive) đủ thấp để không làm chậm dây chuyền; ví dụ ≤ 2%, cần xác nhận với sản xuất.
- Độ trễ tầng nhanh nằm trong chu kỳ dây chuyền; lớp Claude không chặn dây chuyền.
- 100% ảnh NG và ảnh được gửi Claude truy vết được: ảnh, kết quả, phiên bản model/prompt, người xác nhận.
- Chi phí API mỗi tháng nằm trong ngân sách đã duyệt.

## 2. Kiến trúc tổng thể

Hệ thống có hai đường: đường nhanh trả OK/NG cho PLC trong chu kỳ dây chuyền, và đường Claude bất đồng bộ cho ca khó, kết quả về người vận hành.

```mermaid
flowchart LR
    subgraph RT["Thời gian thực (PC Windows)"]
        CAM["Camera + app VisionPro<br/>C#: ToolBlock, ghi OK/NG"] --> PUB["publish (trong app)<br/>kết quả + ảnh sang Redis"]
        CAM -- OK/NG --> PLC["PLC"]
    end
    PUB --> Q["Redis Streams<br/>inspections"]
    Q --> R["router<br/>chọn ca gửi Claude"]
    R --> CQ["Redis Streams<br/>claude_requests"]
    CQ --> W["claude_worker<br/>gọi API, validate JSON"]
    W <--> API["Claude API<br/>internet, qua tường lửa"]
    R --> DB["PostgreSQL + MinIO<br/>kết quả, ảnh, truy vết"]
    W --> DB
    DB <--> UI["UI vận hành + Grafana<br/>xác nhận, ghi đè, cảnh báo"]
    PLCB["plc_bridge<br/>giám sát, heartbeat"] -.-> PLC
```

Khối "Thời gian thực" là đường bắt buộc; mọi thứ phía sau có thể chậm hoặc lỗi mà dây chuyền vẫn chạy.

1. PLC gửi trigger; app VisionPro (C#) lấy ảnh từ camera, chạy ToolBlock và ghi OK/NG về PLC như trước, không phụ thuộc phần mềm mới.
2. Bước publish trong app C# gửi kết quả kèm điểm số và ảnh NG/gần ngưỡng sang Redis, gắn `inspection_id`; ảnh và kết quả được ghi vào lưu trữ.
3. `router` chọn ca thỏa điều kiện (điểm gần ngưỡng, loại lỗi chỉ định, mẫu ngẫu nhiên) và đẩy vào Redis Streams; `plc_bridge` chỉ giám sát trạng thái và heartbeat.
4. `claude_worker` gọi Claude API, validate JSON, ghi kết quả.
5. Người vận hành xem ca trên UI, xác nhận hoặc ghi đè; quyết định đó trở thành nhãn huấn luyện và dữ liệu để chỉnh ngưỡng ToolBlock.

Các service Python chỉ giao tiếp qua schema chung trong `libs/schemas`.

## 3. Stack công nghệ và cấu trúc dự án

| Lớp | Lựa chọn chính | Thay thế |
| --- | --- | --- |
| Thu ảnh | VisionPro acquisition (`CogAcqFifo`) với camera GigE Vision/USB3 Vision thông thường | — |
| Tầng nhanh | `CogToolBlock` (PatMax, Blob, Caliper, OCR; VisionPro Deep Learning nếu có giấy phép) | YOLO/Anomalib (ONNX) chỉ cho loại lỗi ToolBlock bắt chưa tốt |
| Publish (C#) | `StackExchange.Redis`, luồng nền + hàng đợi bộ nhớ | — |
| Xử lý ảnh (Python) | OpenCV, NumPy | — |
| Lớp Claude | SDK `anthropic` (Python), Pydantic để validate JSON | — |
| Hàng đợi | Redis Streams | RabbitMQ, MQTT |
| API nội bộ | FastAPI | — |
| CSDL | PostgreSQL | TimescaleDB cho số liệu theo thời gian |
| Lưu ảnh | MinIO (tương thích S3) | NAS nội bộ |
| PLC/MES | `pycomm3` (Ethernet/IP), `python-snap7` (Siemens S7), `pymodbus`, `asyncua` (OPC UA) | Gateway của hãng PLC |
| Giao diện | React + Vite (web) | Streamlit cho bản thử |
| Gán nhãn | Label Studio | CVAT |
| Giám sát | Prometheus + Grafana, log JSON với Loki | — |
| Triển khai | Docker Compose trên server nội bộ; app C# chạy native trên PC Windows | K3s nếu nhiều dây chuyền |
| CI | GitHub Actions hoặc GitLab CI | — |

**Tích hợp VisionPro (camera thường + app C#).** App C# hiện có giữ vai trò thời gian thực: lấy ảnh qua VisionPro, chạy ToolBlock, ghi OK/NG về PLC. Chỉ cần thêm vào app một bước publish: sau mỗi lần kiểm tra, gửi kết quả (kèm điểm số) và ảnh NG/gần ngưỡng sang Redis. App C# giữ ở mức tối thiểu (lấy ảnh, ToolBlock, PLC, publish, khoảng vài trăm dòng).

| Thành phần | Ngôn ngữ | Việc |
| --- | --- | --- |
| App VisionPro (đã có) | C# | `CogAcqFifo` lấy ảnh, `CogToolBlock` kiểm tra, ghi OK/NG về PLC, publish kết quả + ảnh (`InspectionPublisher.cs`) |
| router | Python | Chọn ca gửi Claude theo điểm số và quy tắc recipe |
| claude_worker | Python | Gọi Claude API, validate JSON, ghi kết quả |
| API, UI, đánh giá, train | Python + React | Như các mục còn lại |

Bước publish phải bất đồng bộ và bỏ qua lỗi Redis, để Redis chậm hay mất kết nối cũng không làm chậm chu kỳ kiểm tra. Lưu ảnh PNG từ `ICogImage`, tên file theo `inspection_id`. Xác nhận với nhà phân phối Cognex rằng giấy phép bao gồm VisionPro runtime trên PC sản xuất và Deep Learning nếu cần.

**Cấu trúc thư mục (monorepo):**

```
vision-app/
├── csharp/
│   └── VisionApp.Publishing/   # InspectionPublisher.cs, gắn vào app VisionPro hiện có
├── services/
│   ├── ingest/                 # đọc stream inspections, đưa ảnh vào MinIO, ghi DB
│   ├── router/                 # chọn ca gửi Claude theo recipe
│   ├── claude_worker/          # đọc claude_requests, gọi Claude, validate, ghi kết quả
│   ├── plc_bridge/             # giám sát trạng thái, heartbeat
│   └── api/                    # FastAPI cho UI, dashboard, cấu hình
├── libs/
│   ├── schemas/                # Pydantic: InspectionEvent, ClaudeVerdict, FinalDecision
│   ├── storage/                # PostgreSQL + MinIO
│   └── config/                 # nạp recipe, ngưỡng, version prompt
├── prompts/                    # prompt theo sản phẩm, có version: <product>/v003.md
├── recipes/                    # cấu hình từng sản phẩm: ROI, ngưỡng, ảnh tham chiếu
├── models/                     # model bổ sung (nếu có) hoặc con trỏ tới artifact
├── eval/                       # golden set manifest, script đánh giá, báo cáo
├── ui/                         # giao diện vận hành + gán nhãn nhanh
├── deploy/                     # docker-compose, Grafana dashboard, cấu hình môi trường
└── tests/                      # unit, integration, test fallback
```

## 4. Các giai đoạn triển khai

Dự án chia 8 giai đoạn trong khoảng 20 tuần; mỗi giai đoạn có cổng (gate) phải đạt trước khi đi tiếp. Thời lượng giả định đội 2–3 kỹ sư; một số giai đoạn chạy chồng lên nhau.

### Phase 0 — Khảo sát và số liệu cơ sở (tuần 1–2)

- [ ] Chọn 1 sản phẩm, 1 dây chuyền thí điểm; liệt kê loại lỗi và định nghĩa OK/NG bằng văn bản kèm ảnh minh họa
- [ ] Thu số liệu cơ sở: tỷ lệ lỗi, lỗi thoát ra ngoài, thời gian và chi phí kiểm tra thủ công
- [ ] Xác nhận giao thức PLC/MES, quyền truy cập internet, chính sách gửi ảnh ra ngoài
- [ ] Bắt đầu thu ảnh (cả OK và NG) ngay, kèm mã lô và thời gian

Gate: tài liệu tiêu chuẩn lỗi được QA ký duyệt; có số liệu cơ sở.

### Phase 1 — Proof of concept với Claude (tuần 2–4)

- [ ] Gán nhãn 200–300 ảnh (đủ mọi loại lỗi), 2 người gán độc lập để đo độ đồng thuận
- [ ] Script chạy Claude trên tập này, xuất precision/recall theo từng loại lỗi và confusion matrix
- [ ] Thử 3–4 biến thể prompt: có/không ảnh tham chiếu, cắt ROI, kích thước ảnh khác nhau; so sánh model nhỏ và model lớn
- [ ] Đo độ ổn định (chạy mỗi ảnh 3–5 lần), độ trễ và chi phí mỗi ảnh

Gate: xác định rõ Claude tốt ở loại lỗi nào, kém ở loại nào; quyết định vai trò của Claude trong hệ thống.

### Phase 2 — Nền tảng phần mềm (tuần 4–7)

- [ ] Monorepo, Docker Compose, CI chạy lint + unit test
- [ ] Gắn `InspectionPublisher` vào app VisionPro; service `ingest` đọc stream, đưa ảnh vào MinIO
- [ ] Schema Pydantic dùng chung, PostgreSQL + MinIO, Redis Streams
- [ ] Log JSON với `inspection_id` xuyên suốt; Prometheus metrics cơ bản
- [ ] Hệ thống recipe: nạp cấu hình theo mã sản phẩm

Gate: ảnh từ camera thật đi qua hàng đợi, được lưu và tra cứu được theo `inspection_id`.

### Phase 3 — Tầng kiểm tra nhanh (tuần 6–10)

- [ ] Thêm bước publish điểm số và ảnh NG/gần ngưỡng vào app VisionPro (C#); viết router đọc kết quả và ảnh từ Redis
- [ ] Chạy ToolBlock VisionPro trên golden set; chỉ train YOLO/anomaly cho loại lỗi ToolBlock bắt chưa đạt
- [ ] Chuẩn hóa đầu ra về `InspectionEvent` (pass/fail, loại lỗi, điểm số, ngưỡng)
- [ ] Logic định tuyến cấu hình được: dải điểm không chắc chắn, loại lỗi luôn gửi Claude, tỷ lệ lấy mẫu ngẫu nhiên

Gate: độ trễ nằm trong chu kỳ dây chuyền; recall trên golden set đạt mục tiêu ở Phase 0.

### Phase 4 — Lớp Claude bản production (tuần 9–12)

- [ ] Service `claude_worker` bất đồng bộ, giới hạn song song, retry, timeout, fallback (chi tiết ở mục 5)
- [ ] Prompt và ảnh tham chiếu version hóa theo recipe; bật prompt caching
- [ ] Theo dõi token và chi phí theo ngày/dây chuyền; cảnh báo khi vượt ngân sách
- [ ] Script Batch API để chạy lại toàn bộ golden set khi đổi prompt

Gate: test fallback qua (mất mạng, 429, 5xx, JSON sai); không request nào làm chậm tầng nhanh.

### Phase 5 — Tích hợp PLC/MES và giao diện (tuần 11–14)

- [ ] `plc_bridge`: giám sát trạng thái, heartbeat; hành vi an toàn khi service lỗi
- [ ] Giao diện vận hành: ảnh, kết quả từng tầng, lý do của Claude, nút xác nhận/ghi đè
- [ ] Dashboard Grafana: tỷ lệ NG, độ trễ, hàng đợi, chi phí API, lỗi kết nối
- [ ] Phân quyền: vận hành, kỹ sư, quản trị

Gate: chạy thử trên dây chuyền 3 ca liên tiếp không lỗi.

### Phase 6 — Chạy song song (shadow mode, tuần 14–18)

- [ ] Hệ thống chạy song song kiểm tra thủ công tối thiểu 4 tuần, không tác động dây chuyền
- [ ] So sánh hằng ngày với kết quả của người; mọi khác biệt được gán nhãn và đưa vào dữ liệu
- [ ] Tinh chỉnh ngưỡng, prompt; train lại tầng nhanh nếu cần
- [ ] Gauge R&R / MSA nếu tiêu chuẩn chất lượng yêu cầu

Gate: đạt tiêu chí thành công ở mục 1 trên 2 tuần cuối; QA và sản xuất ký duyệt go-live.

### Phase 7 — Go-live và vận hành (tuần 18–20 trở đi)

- [ ] Bật luồng Claude cho người vận hành; giữ kiểm tra thủ công lấy mẫu trong 2–4 tuần đầu
- [ ] Bàn giao: runbook, đào tạo vận hành và bảo trì, quy trình thay đổi prompt/model
- [ ] Review hằng tháng: drift, chi phí, tỷ lệ ghi đè, so sánh với số liệu cơ sở
- [ ] Nhân rộng sang sản phẩm/dây chuyền tiếp theo bằng recipe mới

## 5. Thiết kế chi tiết lớp Claude

Lớp Claude là một worker bất đồng bộ đọc từ hàng đợi, không bao giờ nằm trên đường quyết định thời gian thực của PLC.

**Luồng xử lý mỗi yêu cầu:**

1. Đọc message từ stream `claude_requests` (chứa `inspection_id`, recipe, đường dẫn ảnh, kết quả tầng nhanh).
2. Nạp ảnh, cắt ROI theo recipe, resize về cạnh dài cấu hình được, xóa EXIF, nén JPEG chất lượng cao.
3. Dựng request: system prompt + tiêu chuẩn lỗi + ảnh tham chiếu (phần cố định, đặt đầu, đánh dấu cache) rồi ảnh cần kiểm tra và kết quả tầng nhanh (phần thay đổi, đặt cuối).
4. Gọi API với timeout; validate đầu ra bằng Pydantic. Sai định dạng thì gọi lại 1 lần kèm thông báo lỗi.
5. Ghi `ClaudeVerdict` + số token + version model/prompt vào CSDL; đẩy vào hàng đợi xác nhận của người vận hành.

**Schema đầu ra:**

```python
class Defect(BaseModel):
    type: Literal["scratch", "dent", "missing_part", "contamination", "label_error", "other"]
    location: str            # mô tả vùng, ví dụ "gờ trái, góc trên"
    severity: Literal["minor", "major", "critical"]

class ClaudeVerdict(BaseModel):
    result: Literal["OK", "NG", "UNSURE"]
    defects: list[Defect]
    confidence: float = Field(ge=0, le=1)
    reason: str              # 1–2 câu, dành cho người vận hành
    agrees_with_fast_layer: bool
```

Cho phép `UNSURE` là cố ý: ép model chọn OK/NG ở ca biên làm tăng sai số ẩn. `UNSURE` luôn chuyển cho người.

**Cấu trúc prompt (lưu trong `prompts/<product>/vNNN.md`):**

- Vai trò và bối cảnh: sản phẩm gì, vùng nào quan trọng.
- Tiêu chuẩn lỗi định lượng từ Phase 0 (kích thước, vị trí, mức độ).
- 2–4 ảnh OK và 1–2 ảnh cho mỗi loại lỗi, mỗi ảnh có chú thích.
- Quy tắc: chỉ trả JSON theo schema; không chắc thì trả `UNSURE`.

**Xử lý lỗi và fallback:**

| Tình huống | Xử lý |
| --- | --- |
| 429 / 5xx / lỗi mạng tạm thời | Exponential backoff có jitter, tối đa 3 lần |
| Timeout hoặc hết số lần thử | Đánh dấu `PENDING_HUMAN`, đưa lên màn hình vận hành |
| JSON sai schema sau 1 lần sửa | Ghi lại nguyên văn, đánh dấu `PENDING_HUMAN` |
| Mất internet kéo dài | Hàng đợi giữ message; tầng nhanh vẫn chạy; cảnh báo sau N phút |
| Vượt ngân sách ngày | Tạm dừng lấy mẫu ngẫu nhiên, chỉ gửi ca không chắc chắn; cảnh báo |

**Tối ưu chi phí:** prompt caching cho phần cố định; cắt ROI thay vì gửi cả khung hình; model nhỏ làm mặc định, nâng lên model lớn khi `UNSURE`; Batch API cho đánh giá và phân tích lịch sử. Kiểm tra giá và giới hạn hiện tại trên docs.claude.com.

**Khóa API:** lưu trong biến môi trường hoặc secret manager, dùng khóa riêng cho từng môi trường, đặt giới hạn chi tiêu trên Console.

## 6. Data model và lưu trữ

Mỗi lần kiểm tra có một `inspection_id` duy nhất nối ảnh, kết quả từng tầng và quyết định cuối, để truy vết khi có khiếu nại.

| Bảng | Cột chính |
| --- | --- |
| `inspections` | id, line_id, station_id, product_code, lot_no, serial_no, captured_at, image_uri, roi_uri, recipe_version |
| `fast_results` | inspection_id, engine (visionpro/yolo/anomaly), model_version, result, defect_type, score, threshold, cycle_ms |
| `claude_results` | inspection_id, model, prompt_version, result, defects (JSONB), confidence, reason, input_tokens, output_tokens, cache_read_tokens, latency_ms, error |
| `final_decisions` | inspection_id, decision, source (auto/fast/claude/human), operator_id, override_reason, decided_at |
| `labels` | inspection_id, label, defect_type, labeler_id, dataset_split, created_at |
| `recipes` | product_code, version, roi, thresholds, routing_rules, prompt_version, reference_images, active_from |
| `audit_log` | actor, action, entity, before, after, at |

**Lưu ảnh (MinIO):**

- Đường dẫn: `raw/<line>/<yyyy>/<mm>/<dd>/<inspection_id>.png`, ROI gửi Claude lưu riêng trong `sent/`.
- Chính sách giữ ảnh (đề xuất, cần QA duyệt): ảnh NG và ảnh đã gửi Claude giữ theo thời hạn truy vết của ngành; ảnh OK giữ ngắn hạn, chỉ lưu lâu một mẫu ngẫu nhiên.
- Ảnh trong golden set và tập huấn luyện không bao giờ bị xóa tự động; tập dữ liệu có version (manifest + hash).

**Vòng phản hồi:** mỗi lần người vận hành xác nhận hoặc ghi đè tạo một dòng `labels`; mỗi tháng xuất tập mới để chỉnh ngưỡng ToolBlock và cập nhật ảnh tham chiếu cho Claude.

## 7. Đánh giá, kiểm thử và CI

Mọi thay đổi prompt, model, ngưỡng hoặc recipe phải chạy qua golden set và không được làm giảm recall trước khi lên production.

**Golden set:**

- Khởi đầu 200–300 ảnh (Phase 1), tăng dần lên vài nghìn; mỗi loại lỗi có đủ mẫu để số liệu có ý nghĩa.
- Có ca biên và các ca từng gây tranh cãi, đã được QA chốt nhãn.
- Đóng băng theo version; thêm ảnh mới = version mới, không sửa version cũ.

**Chỉ số báo cáo mỗi lần chạy:** recall và precision theo từng loại lỗi, confusion matrix, tỷ lệ `UNSURE`, độ ổn định (cùng ảnh nhiều lần), độ trễ p50/p95, chi phí trên 1.000 ảnh. Đánh giá riêng từng tầng và cả hệ thống sau định tuyến.

**Các lớp kiểm thử:**

| Loại | Nội dung | Chạy khi |
| --- | --- | --- |
| Unit | Schema, tiền xử lý ảnh, logic định tuyến, nạp recipe | Mỗi commit |
| Contract | Validate JSON của Claude với các phản hồi mẫu (đúng, thiếu trường, sai kiểu) | Mỗi commit |
| Integration | Stream giả lập → router → claude_worker (mock) → CSDL | Mỗi merge |
| Fault injection | Mất mạng, 429, 5xx, timeout, Redis mất kết nối, PLC không phản hồi | Mỗi merge |
| Golden set (API thật) | Chạy qua Batch API, so sánh với baseline | Khi đổi prompt/model/ngưỡng |
| Hiệu năng | Giả lập tốc độ dây chuyền x1.5 trong 1 giờ | Trước mỗi release |

**Quy trình đổi prompt:** tạo `vNNN` mới → CI chạy golden set → báo cáo so sánh trong PR → kỹ sư QA duyệt → bật cho 1 dây chuyền (canary) → theo dõi 1 tuần → mở rộng.

## 8. Triển khai, vận hành, giám sát và bảo mật

App VisionPro chạy native trên PC Windows cạnh dây chuyền; các service Python chạy bằng Docker Compose trên server nội bộ; chỉ `claude_worker` cần đường ra internet.

**Triển khai:**

- 3 môi trường: dev (stream giả lập), staging (trạm thử có camera), production.
- Image Docker gắn tag theo version; cấu hình theo môi trường và theo dây chuyền tách khỏi code.
- Cập nhật vào giờ nghỉ ca hoặc khi đổi ca, canary 1 dây chuyền trước, rollback bằng tag cũ trong vài phút.
- Health check + `restart: unless-stopped` cho mọi service; watchdog báo khi hệ thống không sẵn sàng.

**Hành vi an toàn (fail-safe):** khi app VisionPro, camera hoặc PLC lỗi, sản phẩm bị đánh dấu NG hoặc dây chuyền dừng chờ kiểm tra thủ công, không bao giờ tự động cho qua. Lớp Python/Claude lỗi thì chỉ làm tăng số ca chờ người, không ảnh hưởng dây chuyền.

**Giám sát và cảnh báo (Grafana):**

| Chỉ số | Cảnh báo khi |
| --- | --- |
| Tỷ lệ NG theo giờ | Tăng/giảm bất thường so với trung bình 7 ngày |
| Tỷ lệ gửi Claude, tỷ lệ `UNSURE` | Vượt ngưỡng cấu hình (dấu hiệu drift) |
| Tỷ lệ người ghi đè | Tăng liên tục 3 ngày |
| `DroppedCount` / `QueueLength` của publisher | Tăng (luồng nền không theo kịp) |
| Độ dài hàng đợi Claude | Tích tụ quá N phút |
| Chi phí API theo ngày | Vượt 80% ngân sách |
| Độ sáng/độ nét trung bình ảnh | Lệch khỏi baseline (đèn yếu, kính bẩn) |

**Bảo mật:**

- Xác nhận điều khoản dữ liệu của Anthropic cho loại tài khoản sử dụng với bộ phận pháp chế/IT trước Phase 1.
- Chỉ gửi ROI cần thiết, xóa metadata; che phần nhạy cảm nếu có.
- Mạng OT tách khỏi IT; `claude_worker` ra ngoài qua proxy/tường lửa chỉ cho phép domain API.
- TLS nội bộ, phân quyền theo vai trò, audit log cho mọi thay đổi ngưỡng/prompt/recipe.
- Quét lỗ hổng thư viện trong CI; xoay vòng khóa API định kỳ.

**Vận hành thường xuyên:** runbook cho sự cố thường gặp; review hằng tuần các ca ghi đè; cập nhật ngưỡng và ảnh tham chiếu hằng tháng hoặc khi sản phẩm/nguyên liệu thay đổi.

## 9. Rủi ro và checklist go-live

Rủi ro lớn nhất là thiếu dữ liệu lỗi đã gán nhãn, nên việc thu ảnh phải bắt đầu từ Phase 0.

| Rủi ro | Khả năng | Ảnh hưởng | Giảm thiểu |
| --- | --- | --- | --- |
| Thiếu ảnh lỗi thật | Cao | Cao | Thu ảnh từ Phase 0; anomaly detection (chỉ cần ảnh OK); Claude bù cho loại lỗi hiếm |
| Tiêu chuẩn lỗi mơ hồ, người gán nhãn không đồng ý | Cao | Cao | QA ký duyệt tiêu chuẩn có ảnh; đo độ đồng thuận; trạng thái `UNSURE` |
| Claude không đủ chính xác với lỗi rất nhỏ | Trung bình | Trung bình | Cắt ROI, tăng độ phân giải vùng cắt; giao loại lỗi đó cho ToolBlock |
| Kết quả Claude dao động giữa các lần gọi | Trung bình | Trung bình | Đo độ ổn định; người xác nhận ca NG; không dùng Claude làm quyết định duy nhất |
| Chính sách công ty không cho gửi ảnh ra ngoài | Trung bình | Cao | Xác nhận sớm; phương án dự phòng chỉ dùng tầng nhanh + người |
| Chi phí API vượt dự kiến | Trung bình | Thấp | Caching, ROI, model nhỏ mặc định, ngân sách ngày + giới hạn trên Console |
| Drift do ánh sáng, nguyên liệu, thiết kế mới | Cao | Trung bình | Giám sát tỷ lệ NG/`UNSURE`/ghi đè và thống kê ảnh; cập nhật định kỳ |
| Publish làm chậm app VisionPro | Thấp | Cao | Hàng đợi bộ nhớ có giới hạn, luồng nền, bỏ qua lỗi Redis; đo chu kỳ trước/sau khi gắn |

**Checklist go-live:**

- [ ] Tiêu chuẩn lỗi và golden set được QA ký duyệt
- [ ] Đạt tiêu chí mục 1 trong 2 tuần shadow mode cuối
- [ ] Test fault injection qua hết; hành vi fail-safe được xác nhận trên dây chuyền thật
- [ ] Pháp chế/IT duyệt việc gửi ảnh ra ngoài; tường lửa đã cấu hình
- [ ] Dashboard và cảnh báo hoạt động, có người trực nhận
- [ ] Runbook, quy trình rollback đã diễn tập ít nhất 1 lần
- [ ] Người vận hành và bảo trì đã được đào tạo
- [ ] Ngân sách API và giới hạn chi tiêu đã đặt
- [ ] Kế hoạch kiểm tra thủ công lấy mẫu cho 2–4 tuần đầu

## 10. Thiết kế giao diện app desktop

Mục tiêu: một app desktop Windows dùng cho cả vận hành lẫn cài đặt, cùng nhóm với các phần mềm vision công nghiệp như VisionPro. Giao diện, bố cục và nhận diện là của riêng dự án, không sao chép giao diện của Cognex.

### 10.1 Quyết định công nghệ và phạm vi

| Hạng mục | Đề xuất | Lý do / thay thế |
| --- | --- | --- |
| Phiên bản | **VisionPro 9.0** (đã xác nhận); .NET Framework và Visual Studio theo đúng yêu cầu trong release notes của 9.0, build x64 | Không nâng cấp VisionPro trong dự án này |
| Framework UI | **Viết lại giao diện mới bằng WPF** (đã chốt 2026-11-13, ưu tiên giao diện đẹp); mẫu MVVM; không dùng lại form của app cũ, chỉ chuyển logic thu ảnh/tool/PLC sang `VisionApp.Core` | Các control VisionPro (`CogRecordDisplay`, các `Cog…EditV2`) là WinForms, nhúng vào WPF qua `WindowsFormsHost` |
| Vì sao không dùng Python cho UI | Xem xét và loại (2026-11-13) | VisionPro 9.0 là thư viện .NET, Cognex không hỗ trợ Python. Gọi qua `pythonnet` được cho phần chạy tool, nhưng không nhúng được các editor VisionPro (train PatMax, vẽ ROI) vào giao diện Qt, sẽ phải viết lại toàn bộ. Ảnh phải copy từ `ICogImage` sang NumPy mỗi lần hiển thị, và GIL làm khó chạy 4 camera song song. PySide6 cũng không nhẹ hơn WPF (riêng thư viện Qt đã hơn 100 MB). Python chỉ hợp lý nếu bỏ VisionPro, chuyển sang OpenCV/Halcon |
| Số camera | **1–4 camera mỗi trạm** (đã xác nhận); mỗi camera có `CogAcqFifo` và ToolBlock riêng | Giao diện thiết kế cho tối đa 4, không cố định số lượng |
| Trigger | **Mỗi camera một trigger riêng** (đã xác nhận); app tự đọc trigger từ PLC qua **Ethernet** (chỉ Ethernet, đã xác nhận; phần kết nối do bạn tự làm) | Mỗi camera là một kênh kiểm tra độc lập: trigger riêng, kết quả riêng, gửi OK/NG riêng về PLC |
| Truy vết | PLC **không gửi ID sản phẩm**. Cách đặt ID **bạn sẽ quyết định sau**; tạm thời app tự sinh `inspection_id` = `<trạm>-<camera>-<yyyyMMdd-HHmmss.fff>-<số thứ tự>` | Code chỉ sinh ID ở một chỗ (`IIdGenerator`) để đổi cách đặt ID sau không ảnh hưởng UI |
| Đăng nhập | **Thẻ RFID** + mật khẩu dự phòng (đã xác nhận) | — |
| Ngôn ngữ | **Chỉ tiếng Việt và tiếng Anh** (đã xác nhận) | — |
| Màn hình | **1 màn hình, độ phân giải thay đổi theo trạm** (đã xác nhận) | Bố cục co giãn theo kích thước cửa sổ, không thiết kế cố định 1 độ phân giải |
| Thiết bị nhập | **Chuột + bàn phím** (đã xác nhận); không thiết kế cho màn cảm ứng | Phím tắt cho mọi thao tác thường dùng |
| Thư viện giao diện | Theme riêng bằng `ResourceDictionary` (dark + light); AvalonDock cho panel kéo-thả; CommunityToolkit.Mvvm cho MVVM; Nodify cho canvas flow (mục 10.11). Mọi thư viện phải chạy được trên .NET Framework mà VisionPro 9.0 yêu cầu, cần kiểm tra trước khi chọn | Thư viện thương mại (DevExpress, Telerik) nếu có ngân sách |
| Hiển thị ảnh | **Đã chốt (2026-11-13):** tự viết control hiển thị ảnh bằng WPF (`VisionImageView`: `WriteableBitmap` + lớp vẽ đồ họa ROI/lỗi/số đo, zoom/pan) cho màn Run, panel ảnh của flow editor và màn Duyệt. Control VisionPro (`Cog…EditV2`, `CogRecordDisplay`) **chỉ dùng trong hộp thoại editor** qua `WindowsFormsHost` | Tránh lỗi "airspace" (control WinForms luôn vẽ đè lên WPF) ở các màn chính. Mỗi node trả đồ họa dưới dạng dữ liệu (hình chữ nhật, điểm, đường, chữ, màu) để `VisionImageView` tự vẽ, không phụ thuộc đồ họa VisionPro |
| Dữ liệu ngoài thời gian thực | Lịch sử, thống kê và hàng đợi duyệt Claude lấy qua FastAPI (mục 3) | Giữ đúng phương án B: C# chỉ hiển thị, logic vẫn ở Python |
| Màn duyệt Claude | **Đặt trong app desktop** (đã xác nhận), màn S8 | Web React ở mục 3 chỉ còn dashboard xem từ xa và gán nhãn (nếu vẫn cần) |

Nguyên tắc: luồng kiểm tra (thu ảnh → ToolBlock → PLC) chạy trên thread riêng và không bao giờ chờ UI. UI chỉ nhận kết quả qua hàng đợi và vẽ lại tối đa khoảng 10–15 lần/giây.

### 10.2 Người dùng, quyền và chế độ

| Vai trò | Được làm | Chế độ |
| --- | --- | --- |
| Vận hành (Operator) | Start/Stop, xem kết quả, xác nhận/ghi đè ca chờ, đổi sản phẩm từ danh sách | Run |
| Kỹ sư (Engineer) | Mọi quyền vận hành + sửa ToolBlock, camera, ngưỡng, recipe, I/O | Run + Setup |
| Quản trị (Admin) | Mọi quyền + quản lý tài khoản, cấu hình hệ thống, xem audit log | Tất cả |

- App có hai chế độ rõ ràng: **Run** (sản xuất) và **Setup** (cài đặt). Vào Setup phải dừng kiểm tra hoặc chuyển trạm sang offline, có hộp xác nhận.
- Đăng nhập chính bằng **thẻ RFID**: quẹt thẻ là đăng nhập, quẹt thẻ khác là đổi người dùng (ghi vào audit log). Mật khẩu chỉ dùng dự phòng khi mất thẻ hoặc đầu đọc hỏng.
- Đầu đọc RFID **qua cổng COM** (đã xác nhận): app mở cổng COM, đọc mã thẻ theo khung dữ liệu của đầu đọc (ký tự bắt đầu/kết thúc theo tài liệu hãng). Cổng COM, baudrate và định dạng khung cấu hình trong S11. Tự kết nối lại khi rút/cắm đầu đọc; mất đầu đọc thì hiện cảnh báo và cho đăng nhập bằng mật khẩu.
- Lưu mã thẻ dưới dạng hash, không lưu mã thô.
- Tự đăng xuất về quyền Operator sau N phút không thao tác. Riêng màn Run không bao giờ bị khóa và không dừng kiểm tra khi đăng xuất.
- Mọi thay đổi trong Setup được ghi vào `audit_log` (giá trị trước/sau).

### 10.3 Khung màn hình chính

```
┌──────────────────────────────────────────────────────────────────────────┐
│ [Logo] Vision App │ Sản phẩm: ABC-01 v3 │ RUN ● │ PLC ● Cam ● Server ● │ User ▾ │  ← Thanh trạng thái
├────┬─────────────────────────────────────────────────────┬───────────────┤
│ ▶  │                                                     │ KẾT QUẢ       │
│Run │                                                     │  ██ OK ██     │
│    │          Ảnh camera + đồ họa kết quả                │ Chu kỳ: 42 ms │
│ ⚙  │          (CogRecordDisplay, zoom/pan)               │───────────────│
│Setup│                                                    │ Bộ đếm ca     │
│    │                                                     │ Tổng 12 480   │
│ 🕘 │                                                     │ OK 12 301     │
│Lịch│                                                     │ NG 179 (1.4%) │
│ sử │                                                     │───────────────│
│ ✔  │                                                     │ Chờ duyệt: 3  │
│Duyệt├─────────────────────────────────────────────────────┤ [Mở hàng đợi] │
│ 📊 │ Dải ảnh gần nhất: [OK][OK][NG][OK][OK][?][OK] ...   │               │
│TKê │                                                     │ [ START ][STOP]│
├────┴─────────────────────────────────────────────────────┴───────────────┤
│ Log / cảnh báo: 10:41:02 Mất kết nối Redis – publish tạm bỏ qua           │  ← Thanh thông báo
└──────────────────────────────────────────────────────────────────────────┘
```

- Thanh trái: điều hướng giữa các màn; mục không đủ quyền thì ẩn.
- Thanh trạng thái luôn hiển thị: sản phẩm/recipe đang chạy, chế độ, đèn kết nối PLC, camera, server Python, Claude.
- Nhiều camera (tối đa 4): vùng ảnh tự chia lưới theo số camera của recipe — 1 ô, 2 ô (1×2), 3–4 ô (2×2). Bấm đúp hoặc phím `F1`–`F4` để phóng to một camera, `Esc` để quay lại lưới.

Bố cục Run khi có 4 camera:

```
┌──────────────────────────────┬──────────────────────────────┬──────────────┐
│ CAM 1 ● Cam ● Trig  ██ OK ██ │ CAM 2 ● Cam ● Trig  ██ OK ██ │ TỔNG HỢP     │
│                              │                              │ CAM1 OK 98.9%│
│   ảnh + đồ họa               │   ảnh + đồ họa               │ CAM2 OK 99.4%│
│ #10234  38 ms   NG 1.1%      │ #10230  41 ms   NG 0.6%      │ CAM3 NG 2.3% │
├──────────────────────────────┼──────────────────────────────┤ CAM4 OK 99.0%│
│ CAM 3 ● Cam ● Trig  ██ NG ██ │ CAM 4 ● Cam ○ Trig  ██ OK ██ │──────────────│
│   ảnh + vị trí lỗi           │   ảnh + đồ họa               │ Chờ duyệt: 3 │
│ #10229  45 ms   NG 2.3%      │ #10233  39 ms   NG 1.0%      │[START][STOP] │
└──────────────────────────────┴──────────────────────────────┴──────────────┘
```

- Mỗi camera là một kênh độc lập nên **mỗi ô camera tự có ô OK/NG lớn**. Không có "kết quả chung của sản phẩm".
- Thanh tiêu đề mỗi ô: tên camera, đèn kết nối camera, đèn trigger (nháy khi nhận trigger), kết quả mới nhất.
- Chân mỗi ô: số thứ tự lần kiểm tra, thời gian xử lý, tỷ lệ NG của ca.
- Panel bên phải chỉ tổng hợp: bộ đếm từng camera, số ca chờ duyệt, Start/Stop chung và Start/Stop từng camera.
- Một camera lỗi (mất camera, mất trigger, quá thời gian xử lý) thì chỉ ô đó chuyển **LỖI**, các camera khác vẫn chạy.

### 10.4 Danh sách màn hình

| # | Màn hình | Người dùng | Nội dung chính | Nguồn dữ liệu |
| --- | --- | --- | --- | --- |
| S1 | Đăng nhập | Tất cả | Màn "Quẹt thẻ để đăng nhập" + liên kết "Dùng mật khẩu"; chọn ngôn ngữ VI/EN | DB người dùng (qua API, có bản cache cục bộ để đăng nhập được khi mất server) |
| S2 | Run (sản xuất) | Operator | Ảnh + đồ họa, OK/NG lớn, bộ đếm, dải ảnh gần nhất, Start/Stop | Luồng kiểm tra C# |
| S3 | Chọn sản phẩm / recipe | Operator | Danh sách sản phẩm, ảnh mẫu, phiên bản, nút nạp | `recipes` |
| S4 | Setup – Flow editor | Engineer | Dựng luồng tool bằng node kéo-thả cho từng camera (kiểu VisionMaster, giao diện riêng); chạy thử, debug từng node, so sánh trước/sau. Chi tiết ở mục 10.11 | File flow (JSON + tham số tool VisionPro) mỗi camera + recipe |
| S5 | Setup – Camera | Engineer | Danh sách camera của trạm (thêm/bớt, đặt tên, gán serial); `CogAcqFifoEditV2`: exposure, gain, trigger; live view; histogram độ sáng | VisionPro acquisition |
| S6 | Setup – Ngưỡng và định tuyến | Engineer | Ngưỡng OK/NG, dải "gần ngưỡng" gửi Claude, tỷ lệ lấy mẫu; xem trước ảnh hưởng trên golden set | `recipes`, API đánh giá |
| S7 | Setup – I/O và PLC | Engineer | Cấu hình kết nối **Ethernet** tới PLC (IP, cổng, chu kỳ đọc, timeout), đèn trạng thái và nút "Kiểm tra kết nối"; bảng tín hiệu **theo từng camera** (trigger, OK, NG, busy) + heartbeat chung; trạng thái live, bộ đếm trigger nhận/bỏ lỡ, nút test từng tín hiệu và nút trigger phần mềm | Module kết nối Ethernet (bạn tự viết) |
| S8 | Hàng đợi duyệt | Operator / QA | Ca `UNSURE`/`PENDING_HUMAN`: ảnh + ROI, kết quả tầng nhanh, kết luận và lý do của Claude, nút OK/NG/Bỏ qua + lý do ghi đè | FastAPI |
| S9 | Lịch sử / truy vết | Engineer / QA | Lọc theo thời gian, camera, lô, kết quả, số thứ tự (PLC không có ID sản phẩm); mở chi tiết một `inspection_id`; xuất CSV | FastAPI + MinIO |
| S10 | Thống kê | Engineer / quản lý | Tỷ lệ NG theo giờ/ca, Pareto loại lỗi, chu kỳ p50/p95, tỷ lệ gửi Claude và chi phí | FastAPI |
| S11 | Cài đặt hệ thống | Admin | Người dùng và quyền, gán/thu hồi thẻ RFID (quẹt thẻ để gán), cấu hình cổng COM đầu đọc RFID, đường dẫn lưu ảnh, kết nối server, ngôn ngữ, sao lưu cấu hình | File cấu hình + API |
| S12 | Audit log | Admin | Ai đổi gì, lúc nào, trước/sau | `audit_log` |

### 10.5 Chi tiết các màn ưu tiên

**S2 – Run.** Đây là màn quan trọng nhất, phải đọc được từ khoảng cách 2–3 m.

- Lưới camera theo mục 10.3; mỗi camera có ô kết quả riêng, cập nhật theo trigger của chính nó.
- Ô kết quả mỗi camera chiếm phần lớn thanh tiêu đề và đủ nổi bật kể cả khi lưới 2×2 trên màn hình nhỏ: OK nền xanh, NG nền đỏ, UNSURE nền vàng, OFFLINE/LỖI nền xám có biểu tượng. Ngoài màu còn có chữ và biểu tượng, để người mù màu vẫn phân biệt được.
- Đồ họa trên ảnh: khung ROI, vị trí lỗi, giá trị đo; bật/tắt từng lớp.
- Dải ảnh gần nhất: bấm vào một ô thì xem lại ảnh đó (tạm dừng cập nhật màn hình, dây chuyền vẫn chạy) và có nút "Quay lại live".
- Bộ đếm theo ca cho từng camera (tổng, OK, NG, trigger bỏ lỡ), có nút reset (cần quyền Engineer).
- Start/Stop có trạng thái rõ ràng; Stop hỏi xác nhận. Phím tắt: `F5` Start, `Shift+F5` Stop, `F1`–`F4` phóng to camera, `Space` tạm dừng/tiếp tục cập nhật màn hình.

**S4–S6 – Setup.** Luồng chỉnh sửa an toàn:

1. Kỹ sư mở recipe → app tạo **bản nháp**, không đụng bản đang chạy.
2. Chỉnh ToolBlock/camera/ngưỡng → chạy thử trên thư mục ảnh lưu hoặc golden set.
3. Màn so sánh: số ca đổi kết quả so với bản đang chạy, danh sách ảnh bị đổi.
4. Lưu thành phiên bản mới (ghi chú bắt buộc) → kích hoạt → ghi audit log. Có nút quay về phiên bản trước.

**S8 – Hàng đợi duyệt.** Ảnh lớn bên trái, bên phải là thẻ "Tầng nhanh" (kết quả, điểm, ngưỡng) và thẻ "Claude" (kết quả, độ tin cậy, lý do, lỗi phát hiện). Phím tắt: `1` = OK, `2` = NG, `3` = bỏ qua, `←/→` chuyển ca. Ghi đè ngược với Claude thì bắt buộc chọn lý do.

### 10.6 Design system

| Thành phần | Quy ước |
| --- | --- |
| Theme | Dark mặc định (giảm chói trong xưởng, ảnh nổi bật hơn); có thêm theme sáng cho văn phòng |
| Màu trạng thái | OK `#2E9E5B`, NG `#D64545`, UNSURE `#E0A526`, Offline `#7A7F87`, Thông tin `#3B82C4` — chỉ dùng cho trạng thái, không dùng để trang trí |
| Chữ | Segoe UI; nội dung 11–12 pt, số liệu quan trọng 20–28 pt, ô OK/NG từ 48 pt |
| Chuột và bàn phím | Nút thường cao 28–32 px, Start/Stop lớn hơn; mọi thao tác chính có phím tắt, hiện trong tooltip; điều hướng được bằng `Tab`; chuột phải trên ảnh mở menu (lưu ảnh, phóng to, bật/tắt đồ họa); con lăn để zoom |
| Lưới / khoảng cách | Bội số 8 px |
| Biểu tượng | Bộ icon line (ví dụ Fluent UI System Icons) dùng thống nhất |
| Ngôn ngữ | Chỉ VI và EN; chuỗi tách vào file `.resx` (`Strings.vi.resx`, `Strings.en.resx`), XAML gắn chuỗi qua binding, không viết cứng chuỗi trong code; đổi ngôn ngữ không cần khởi động lại app; mỗi người dùng nhớ ngôn ngữ của mình |
| Độ phân giải | 1 màn hình, độ phân giải khác nhau theo trạm: bố cục dựng bằng `Grid` với cột/hàng tỉ lệ (`*`), WPF tự co giãn theo DPI; tối thiểu 1366×768, kiểm thử thêm ở 1920×1080 và 2560×1440; bật DPI-aware (PerMonitorV2), hỗ trợ scale 100–150%. Panel tổng hợp thu gọn được khi màn hình hẹp; nhớ kích thước cửa sổ và trạng thái panel cho từng trạm |

Thông báo chia 3 mức: **Thông tin** (thanh dưới, tự ẩn), **Cảnh báo** (vàng, giữ đến khi bấm xác nhận), **Lỗi nghiêm trọng** (đỏ, chặn Start, kèm hướng dẫn xử lý lấy từ runbook).

### 10.7 Hiển thị fail-safe

- Mất một camera hoặc trigger của camera đó: chỉ ô camera đó chuyển **LỖI**, khóa Start của camera đó, báo NG/lỗi về PLC cho kênh đó; hiển thị nguyên nhân và cách xử lý.
- Mất kết nối Ethernet tới PLC (mất heartbeat): mọi ô chuyển **LỖI**, khóa Start toàn trạm; tự kết nối lại và hiện thời gian mất kết nối.
- Trigger đến khi camera còn đang xử lý lần trước: tính là "trigger bỏ lỡ", hiện cảnh báo vàng trên ô camera đó.
- Mất server Python/Redis/Claude: chỉ hiện cảnh báo vàng trên thanh trạng thái; màn Run vẫn chạy bình thường, các màn S8–S10 hiện "Không có kết nối" thay vì treo.
- Không bao giờ hiển thị OK khi chưa có kết quả thật cho sản phẩm đó.

### 10.8 Kiến trúc code UI

```
csharp/
├── VisionApp.Core/          # luồng kiểm tra, PLC, publish (không tham chiếu UI)
├── VisionApp.Flow/          # model + engine flow (mục 10.11), không tham chiếu UI
├── VisionApp.UI/            # ứng dụng WPF
│   ├── Shell/               # MainWindow, thanh điều hướng, thanh trạng thái
│   ├── Views/               # XAML: RunView, FlowEditorView, ReviewQueueView, ...
│   ├── ViewModels/          # MVVM: mỗi View có một ViewModel, test được không cần UI
│   ├── Controls/            # ResultTile, CounterPanel, ImageStrip, StatusLamp, CameraView
│   ├── Interop/             # bọc control VisionPro qua WindowsFormsHost
│   └── Themes/              # Dark.xaml, Light.xaml: màu, font, style dùng chung
└── VisionApp.ApiClient/     # gọi FastAPI cho lịch sử, thống kê, hàng đợi duyệt
```

- Mẫu MVVM: View (XAML) chỉ hiển thị và binding; ViewModel giữ trạng thái và lệnh; không viết logic trong code-behind, trừ phần interop với VisionPro.
- `VisionApp.Core` có một `CameraChannel` cho mỗi camera: thread riêng, trigger riêng, ToolBlock riêng, ghi OK/NG riêng về PLC. Mỗi kênh phát sự kiện `InspectionCompleted(cameraId, result)`; UI nhận qua `Dispatcher.BeginInvoke`, gộp cập nhật nếu đến quá nhanh.
- Trigger và ghi kết quả qua interface `IPlcLink` (ví dụ `event Triggered(cameraId)`, `WriteResult(cameraId, ok)`, `IsConnected`), có 2 bản cài đặt: `EthernetPlcLink` (bạn tự viết) và `SimulatedPlcLink` (trigger phần mềm, đọc thư mục ảnh) để phát triển UI khi chưa có PLC. UI không phụ thuộc cách kết nối.
- `inspection_id` sinh trong `CameraChannel` ngay khi nhận trigger, trước khi chụp ảnh, để log, ảnh và kết quả dùng chung một mã.
- Lưu ý thời gian: trigger qua Ethernet theo kiểu polling bị trễ tối đa bằng một chu kỳ đọc và không đều. Nếu trễ ảnh hưởng vị trí chụp, nên nối trigger cứng vào ngõ vào của camera và chỉ dùng Ethernet để báo kết quả. Cần đo trên trạm thật.
- Module đọc RFID tách riêng (`IRfidReader`, bản thật `SerialRfidReader` đọc cổng COM, bản giả lập để test), phát sự kiện `CardScanned(hash)`.
- Cổng COM của đầu đọc RFID có thể đổi số khi cắm lại USB-COM: nhận diện theo tên thiết bị hoặc cho chọn lại trong S11.
- Số camera và cấu hình từng camera đọc từ recipe; UI tạo động 1–4 `CameraView`, không viết cứng.
- Giải phóng `ICogImage` cũ đúng cách để tránh rò rỉ bộ nhớ khi chạy dài ngày.

### 10.9 Các bước thực hiện thiết kế UI

Các bước này chạy song song với Phase 2–5 ở mục 4.

**Bước 1 — Nghiên cứu người dùng (tuần 3–4)**

- [ ] Quan sát người vận hành 1 ca: khoảng cách nhìn màn hình, ánh sáng xưởng, kích thước màn hình, vị trí đặt chuột/bàn phím
- [ ] Liệt kê chức năng app cũ cần giữ khi viết lại giao diện (để không bỏ sót)
- [ ] Phỏng vấn kỹ sư: các thao tác setup hay làm nhất, điều khó chịu với phần mềm hiện tại
- [ ] Chốt danh sách màn hình (mục 10.4) và quyền (mục 10.2)

Gate: danh sách màn hình và luồng thao tác chính được vận hành và kỹ sư đồng ý.

**Bước 2 — Wireframe (tuần 4–6)**

- [x] Wireframe cho S1, S2, S4 (flow editor), S7, S8 — `Wireframe_UI.md` (2026-11-13)
- [x] Vẽ luồng L1–L5: đổi sản phẩm, xử lý NG, chỉnh ngưỡng → thử → kích hoạt, mất kết nối, dựng flow mới
- [x] Demo HTML tương tác cho flow editor — `Demo/flow-editor.html`, **đã chốt 2026-11-13**
- [ ] Wireframe các màn còn lại: S3, S5, S6, S9–S12
- [ ] Review với người vận hành bằng bản in hoặc click-through

**Bước 3 — Design system và mockup (tuần 6–8)**

- [x] Bảng màu dark/light, màu trạng thái và màu kiểu cổng đã dùng trong demo; chuyển thành `Themes/Dark.xaml` trong code
- [ ] Bộ icon và component còn lại (mục 10.6)
- [ ] Mockup chi tiết theme dark cho S2, S4, S8; kiểm tra độ tương phản và trường hợp mù màu
- [ ] Mô tả đủ trạng thái cho mỗi màn: bình thường, đang tải, rỗng, lỗi, không đủ quyền

Gate: mockup được kỹ sư trưởng và đại diện sản xuất duyệt.

**Bước 4 — Prototype khung app (tuần 7–10)**

- [ ] Shell WPF: điều hướng, thanh trạng thái, theme dark/light, đăng nhập và phân quyền
- [ ] Tách logic thu ảnh/ToolBlock/PLC của app cũ sang `VisionApp.Core`; chạy song song app cũ để so sánh kết quả
- [ ] Nhúng `CogRecordDisplay` và `CogToolBlockEditV2` (VisionPro 9.0) vào khung; chạy với 4 camera giả lập từ thư mục ảnh
- [ ] Màn S2 hoàn chỉnh với lưới 1/2/4 camera; đo FPS hiển thị và chu kỳ kiểm tra trước/sau khi có UI ở trường hợp nặng nhất (4 trigger độc lập đến gần như cùng lúc, ở tốc độ tối đa)
- [ ] Kiểm tra bố cục ở 1366×768, 1920×1080, 2560×1440 và scale 125–150%
- [ ] Ghép module Ethernet thật vào `IPlcLink` khi bạn hoàn thành; đo độ trễ từ trigger đến lúc chụp ảnh
- [ ] Đăng nhập RFID với đầu đọc thật; thử mất server (đăng nhập bằng cache cục bộ)

Gate: UI không làm tăng chu kỳ kiểm tra quá mức cho phép (đo trên PC sản xuất).

**Bước 5 — Hoàn thiện các màn (tuần 10–14)**

- [ ] S3–S7 (setup) với luồng bản nháp → thử → kích hoạt
- [ ] S8–S10 nối FastAPI; xử lý mất kết nối
- [ ] S11–S12, đa ngôn ngữ VI/EN

**Bước 6 — Kiểm thử khả dụng và chạy thật (tuần 14–18, cùng shadow mode)**

- [ ] Cho 3–5 người vận hành làm các tác vụ mẫu, đo thời gian và lỗi thao tác
- [ ] Chạy liên tục 7 ngày: theo dõi RAM/handle, độ mượt hiển thị
- [ ] Sửa theo phản hồi; viết hướng dẫn sử dụng có ảnh chụp màn hình

Gate: người vận hành mới làm được các tác vụ chính sau ≤ 30 phút hướng dẫn; không rò rỉ bộ nhớ sau 7 ngày.

### 10.10 Cần xác nhận

Đã chốt (2026-11-13): VisionPro 9.0; tối đa 4 camera mỗi trạm; chuột + bàn phím; viết lại giao diện mới; màn duyệt Claude đặt trong app desktop; 1 màn hình, độ phân giải thay đổi theo trạm; mỗi camera một trigger riêng, app tự đọc trigger qua Ethernet (bạn tự làm phần kết nối).

Bổ sung (2026-11-13): PLC chỉ kết nối qua Ethernet; PLC không gửi ID sản phẩm, app tự sinh `inspection_id`; đăng nhập bằng thẻ RFID; chỉ cần tiếng Việt và tiếng Anh.

Bổ sung: không dùng RS-485; đầu đọc RFID qua cổng COM.

Còn cần (khi làm chi tiết): bảng địa chỉ tín hiệu Ethernet với PLC; tài liệu khung dữ liệu của đầu đọc RFID.

Wireframe các màn ưu tiên: xem file `Plan_App/Wireframe_UI.md`.

### 10.11 Flow editor — dựng luồng tool bằng node (S4)

Quyết định (2026-11-13): màn Setup dùng **flow editor dạng node** (tham khảo cách làm của VisionMaster – Hikrobot) thay cho việc chỉ nhúng `CogToolBlockEditV2`. Giao diện, icon và bố cục là thiết kế riêng. Wireframe chi tiết: `Wireframe_UI.md` mục S4.

**Kiến trúc**

```
VisionApp.Flow/            # không phụ thuộc UI, dùng chung cho editor và runtime
├── Model/                 # FlowDocument, Node, Port, Link, Binding, Variable (lưu JSON)
├── Engine/                # kiểm tra đồ thị, sắp thứ tự (topological sort), chạy node, đo thời gian
├── Nodes/                 # mỗi loại node = 1 class bọc 1 tool VisionPro hoặc logic của app
└── Serialization/         # JSON cho đồ thị + tham số tool VisionPro (CogSerializer) cho từng node
VisionApp.UI/Views/FlowEditor/   # canvas, thư viện tool, panel tham số, panel kết quả
```

- **Cùng một engine** chạy trong editor và trong `CameraChannel` lúc sản xuất, để kết quả khi thử giống hệt khi chạy thật.
- Mỗi node khai báo cổng vào/ra có kiểu (Ảnh, Pose, Vùng, Số, Bool, Chuỗi, Danh sách). Engine chỉ cho nối cổng cùng kiểu.
- Không cho vòng kín trong đồ thị; lặp phải dùng node Vòng lặp.
- Node `ToolBlock` để nạp file `.vpp` có sẵn, giữ tương thích với job VisionPro cũ.
- Hiệu năng: engine thêm không quá ~0,1 ms mỗi node; truyền ảnh bằng tham chiếu, không copy; giải phóng ảnh trung gian sau mỗi lần chạy.
- File flow có `schemaVersion`; khi đổi cấu trúc thì có bước chuyển đổi tự động cho file cũ.

**Công nghệ canvas (cần spike 1 tuần trước khi chốt)**

| Phương án | Ưu | Nhược |
| --- | --- | --- |
| Nodify (WPF, mã nguồn mở, MIT) (đề xuất) | Canvas node có sẵn: pan/zoom, kéo dây, chọn nhiều, ảo hóa nên chạy tốt với nhiều node; tùy biến giao diện hoàn toàn bằng XAML | Phải kiểm tra phiên bản hỗ trợ .NET Framework mà VisionPro 9.0 dùng |
| Tự vẽ trên WPF `Canvas` / `ItemsControl` | Toàn quyền, không phụ thuộc thư viện | Tự làm pan/zoom, dây cong, chọn, undo; thêm khoảng 3–4 tuần |
| NodeNetwork (WPF, ReactiveUI) | Có sẵn node/cổng/kiểm tra kiểu | Kéo theo ReactiveUI; ít linh hoạt về giao diện hơn Nodify |

Tiêu chí spike: canvas 50 node vẫn mượt ở 1920×1080; pan/zoom, kéo dây, undo; nhúng được control edit VisionPro qua `WindowsFormsHost` trong panel bên cạnh mà không bị lỗi airspace; so sánh control ảnh VisionPro nhúng với control ảnh tự viết bằng WPF (tốc độ, độ mượt khi 4 camera).

**Thư viện tool bản đầu tiên (MVP)**

| Nhóm | Node | Tool VisionPro bên dưới |
| --- | --- | --- |
| Nguồn ảnh | Camera, Ảnh từ thư mục | `CogAcqFifo`, đọc file |
| Xử lý ảnh | Lọc / ngưỡng / hình thái, Chuyển ảnh màu → xám | `CogIPOneImageTool`, `CogImageConvertTool` |
| Định vị | PatMax, Fixture, Tìm đường thẳng, Tìm đường tròn | `CogPMAlignTool`, `CogFixtureTool`, `CogFindLineTool`, `CogFindCircleTool` |
| Đo lường | Caliper, Khoảng cách điểm–điểm / điểm–đường, Góc giữa 2 đường | `CogCaliperTool`, `CogDistancePointPointTool`, `CogDistancePointLineTool`, `CogAngleLineLineTool` |
| Phát hiện | Blob, Histogram | `CogBlobTool`, `CogHistogramTool` |
| Nhận dạng | Mã vạch / 2D, OCR | `CogIDTool`, `CogOCRMaxTool` |
| Logic | Điều kiện, Rẽ nhiều nhánh, Vòng lặp, Biểu thức, Biến toàn cục, Nhóm | Logic của app |
| Kết quả & I/O | Kết quả (OK/NG → PLC), Publish sang Python/Claude, Lưu ảnh, Ghi log | Logic của app |
| Tương thích | ToolBlock (.vpp) | `CogToolBlock` |

Để sau: node Script C#, VisionPro Deep Learning (nếu có giấy phép), hiệu chuẩn (`CogCalibCheckerboardTool`), tool tự tạo từ nhóm.

**Các bước thực hiện (khoảng 10–13 tuần cho 1 kỹ sư; nằm trong Bước 4–5 của mục 10.9 và kéo dài các bước này)**

**F1 — Spike (tuần 1)**

- [ ] Thử 3 phương án canvas theo tiêu chí trên; chốt phương án
- [ ] Engine tối thiểu chạy được chuỗi Camera → PatMax → Blob → Kết quả trên ảnh thư mục

Gate: chốt công nghệ canvas; đo được thời gian engine trên flow mẫu.

**F2 — Engine và canvas cơ bản (tuần 2–5)**

- [ ] Model + lưu/mở JSON, kiểm tra kiểu cổng, sắp thứ tự, đo thời gian từng node
- [ ] Canvas: thêm/xóa/kéo node, nối dây, chọn nhiều, pan/zoom, undo/redo, copy/dán
- [ ] 8 node đầu: Camera, Thư mục ảnh, PatMax, Fixture, Caliper, Blob, Điều kiện, Kết quả

**F3 — Tham số, ảnh và debug (tuần 5–8)**

- [ ] Panel tham số "Cơ bản" + hộp thoại editor VisionPro đầy đủ cho từng tool
- [ ] Liên kết tham số `🔗` (hằng số / output node / biến toàn cục / biểu thức)
- [ ] Panel ảnh theo output node; chạy 1 lần, liên tục, từng bước, breakpoint, chạy đến đây
- [ ] Bảng kết quả, thời gian, log

**F4 — Logic nâng cao và quy trình phiên bản (tuần 8–11)**

- [ ] Rẽ nhiều nhánh, Vòng lặp, Biểu thức, Biến toàn cục, Nhóm
- [ ] Các node còn lại trong bảng MVP, node ToolBlock (.vpp)
- [ ] Nháp → so sánh trên golden set → kích hoạt → quay về bản cũ; kiểm tra flow hợp lệ trước khi kích hoạt

**F5 — Ghép vào runtime và kiểm thử (tuần 11–13)**

- [ ] `CameraChannel` chạy flow thay cho ToolBlock; 4 kênh song song
- [ ] So sánh kết quả flow với job VisionPro cũ trên cùng bộ ảnh (phải trùng khớp)
- [ ] Chạy 24 giờ liên tục: không rò rỉ bộ nhớ, thời gian ổn định
- [ ] Kỹ sư tự dựng lại 1 flow sản phẩm thật mà không cần hỗ trợ

Gate: flow cho cùng kết quả với job cũ; thời gian xử lý không tăng quá ~5 %; kỹ sư dựng được flow mới trong ≤ 1 giờ.

**Ảnh hưởng tới kế hoạch chung:** phương án B dự định giữ phần C# ở mức tối thiểu. Flow editor và engine là phần C# lớn nhất của dự án, nhưng bắt buộc phải viết bằng C# vì chạy trực tiếp tool VisionPro (.NET). Phần Python (Claude, lưu trữ, thống kê) không đổi.

### 10.12 Phương án đã chốt và trạng thái (2026-11-13)

**Đã chốt:** flow editor theo demo `Demo/flow-editor.html`. Các hành vi trong demo là yêu cầu cho bản WPF:

| Hành vi | Mô tả |
| --- | --- |
| Nối dây có kiểm tra kiểu | Kéo cổng ra → cổng vào; cổng hợp kiểu sáng lên, sai kiểu mờ đi; không cho vòng kín; mỗi cổng vào chỉ một dây (nối mới thay dây cũ) |
| Gỡ dây | Kéo dây ra khỏi cổng vào; thả ra nền thì xóa dây |
| Thả dây ra nền | Mở ô tìm tool chỉ gồm tool có cổng vào hợp kiểu, chọn xong tự nối |
| Liên kết tham số 🔗 | Hằng số / output node phía trước cùng kiểu / biến toàn cục / biểu thức |
| Điều kiện dạng bảng | Đầu vào A, B, C; phép ∈ khoảng, =, ≠, >, <; nối VÀ/HOẶC; hiện kết quả từng điều kiện ở lần chạy gần nhất |
| Chạy | Chạy 1 lần, liên tục, từng bước, breakpoint, chạy đến đây; node bị bỏ qua khi nhánh không chạy; node phía sau báo lỗi khi thiếu dữ liệu |
| Kết quả flow | NG nếu bất kỳ node Kết quả NG nào chạy; OK nếu chỉ có node Kết quả OK chạy; LỖI nếu không node Kết quả nào chạy và có node lỗi |
| So sánh | Chạy bản đang chạy và bản nháp trên golden set; báo tỉ lệ bắt lỗi, báo nhầm, thời gian, danh sách ảnh đổi kết quả (bấm để mở) |
| Kích hoạt | Kiểm tra flow hợp lệ, cảnh báo nếu chưa so sánh hoặc báo nhầm vượt 2 %, bắt buộc ghi chú, chọn áp dụng ngay hoặc khi đổi ca |

**Sản phẩm bàn giao hiện có:**

| File | Nội dung | Trạng thái |
| --- | --- | --- |
| `Plan_App/Plan.md` | Kế hoạch tổng + thiết kế giao diện (mục 10) | Đã chốt phần flow editor |
| `Plan_App/Wireframe_UI.md` | Wireframe S1, S2, S4, S7, S8 và luồng L1–L5 | Đã chốt S4; các màn khác chờ review với vận hành |
| `Plan_App/Demo/flow-editor.html` | Demo tương tác flow editor | Đã chốt |
| `csharp/` | Solution WPF: engine flow, 5 node giả lập + 5 node VisionPro 9.0 thật (Camera, PatMax, Fixture, Caliper, Blob), node Điều kiện/Kết quả/Gửi Claude, flow editor Nodify, test engine | Build được (.NET SDK 8 + VisionPro 9.0 CR2), 11/11 test đạt, app chạy flow mẫu ra kết quả đúng như demo; chạy bằng F5 trong VS Code (xem `csharp/README.md`) |

| `backend/` | Backend Python: API FastAPI, định tuyến, lớp Claude (`claude-opus-5-5`, structured outputs, fallback khi từ chối, ngân sách ngày), hàng đợi (Redis Streams / database), lưu trữ và truy vết, hàng đợi duyệt, thống kê, audit log | 30/30 test đạt; đã chạy đầu-cuối với app WPF (nút "Gửi lên server") và Claude giả lập; **chưa gọi Claude thật** (chưa có API key) và chưa chạy PostgreSQL/Redis thật (xem `backend/README.md`) |
| `csharp/src/VisionApp.Publishing` | Gửi kết quả + ảnh từ app lên backend: hàng đợi nền không chặn chu kỳ, thử lại lỗi 5xx, tính `margin` (độ sát ngưỡng) từ node Điều kiện | 21/21 test C# đạt (kèm test đầu-cuối với backend thật) |

| Màn Duyệt (S8) trong app WPF | Hàng đợi ca chờ người (tự làm mới 5 giây, số ca trên thanh điều hướng), ảnh, kết quả tầng nhanh + Claude, nút OK/NG/Bỏ qua, phím 1/2/3 và ←/→, bắt buộc lý do khi ghi đè, xử lý 2 người duyệt cùng ca và mất kết nối | Đã thử trên app thật bằng UI Automation với backend: quyết định được ghi (DECIDED, nguồn human, audit log); chặn ghi đè thiếu lý do. Người duyệt tạm dùng mã cố định (`VISIONAPP_OPERATOR`) cho tới khi có đăng nhập RFID |

| Lịch sử (S9), Thống kê (S10) | Lọc theo thời gian / camera / kết quả / trạng thái / lô, chi tiết + ảnh, xuất CSV; thống kê theo camera, chi phí Claude so với ngân sách, hàng đợi, số lần ghi đè | Đã thử trên app thật với backend |
| Đăng nhập RFID (S1) + phân quyền | Backend: bảng người dùng, phiên, đăng nhập thẻ/mật khẩu, audit theo phiên. App: đầu đọc RFID cổng COM (tự kết nối lại), mật khẩu dự phòng, nhập mã tay, cache ngoại tuyến, tự đăng xuất 15 phút; Setup / Kích hoạt cần Kỹ sư | Đã thử đăng nhập thẻ (nhập tay) và mật khẩu, từ chối Vận hành vào Setup, audit ghi đúng người. **Chưa thử với đầu đọc RFID thật** |
| So sánh / Kích hoạt (F4) | Kho phiên bản theo recipe + camera, so sánh bản đang chạy ↔ nháp trên bộ ảnh có nhãn, kích hoạt có ghi chú + audit | Đã thử trên app thật (CAM3 v1 → v2) |
| Thêm tool | 24 loại node: thêm Màu → xám, Lọc, Tìm đường thẳng / tròn, đo khoảng cách / góc, Histogram, Mã vạch, OCR, Rẽ nhánh, Biểu thức, Biến, Lưu ảnh, Ghi log, ToolBlock (.vpp) — mỗi tool VisionPro có bản thật + editor gốc | 44/44 test C# (bản giả lập); **bản thật chưa chạy trên ảnh thật** (chờ dữ liệu ảnh). Chưa làm: Vòng lặp, Nhóm |
| Màn Run (S2) | Lưới camera (ảnh + đồ họa, OK/NG, thời gian, node NG, bộ đếm, 16 kết quả gần nhất), AUTO, chạy tất cả (F5), reset chu kỳ / bộ đếm, áp dụng bản chờ đổi ca, menu chuột phải ô camera (chạy, chạy từ file, Live, lưu ảnh, phóng to), log, trạng thái camera / PLC / máy chủ; mở app vào màn Run | Đã thử trên app thật (UI Automation): F5, AUTO trigger giả lập, bộ đếm lưu lại |
| Flow editor: thao tác còn thiếu | Menu chuột phải trên node; thả dây ra nền → menu tool hợp kiểu (tự thêm + nối); "Biểu thức…" cho 🔗 (xem trước giá trị); menu theme tối | Đã thử trên app thật |
| Tool: Kiểm tra giới hạn, ToolBlock | Node Min/Max cho 4 giá trị; ToolBlock chấm như SmartInspection (RunStatus / output Bool / cả hai), 4 output số + chuỗi, input `Model` = recipe | 60/60 test C#; ToolBlock thật chưa chạy với file .vpp thật |
| Camera MVS + PLC Modbus (từ SmartInspection) | Project `VisionApp.Devices`: `MvsCamera` (trigger lại khi timeout, tự mở lại camera), `PlcService` (Trigger chung + mã, Trigger riêng từng camera chạy song song, Trạng thái, Kết quả, Mã lỗi, heartbeat, tự kết nối lại); cửa sổ Cài đặt thiết bị (camera / PLC, quét camera, chụp thử, kiểm tra kết nối) | Handshake đã chạy đầu-cuối với PLC giả Modbus TCP. **Chưa thử với camera MVS / PLC thật** (máy dev chưa cài MVS runtime) |

**Ghi chú thay đổi so với kế hoạch gốc:** app gửi lên backend qua HTTP (`POST /api/inspections`) thay vì ghi thẳng vào Redis; Redis Streams dùng giữa API và worker. Ảnh lưu thư mục/NAS trước, MinIO sau.

**Bước tiếp theo (cũ):** build solution trên máy có VisionPro + Visual Studio 2022, sửa lỗi biên dịch nếu có → chạy test → thử flow CAM3 với ảnh thật (train PatMax trong editor VisionPro) → làm phần còn thiếu theo bảng trong `csharp/README.md` (So sánh, Kích hoạt, thả dây ra nền, menu chuột phải).