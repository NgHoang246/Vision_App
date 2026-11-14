# Vision App — mã nguồn C# (flow editor)

Khung app WPF theo phương án đã chốt trong `Plan_App/Plan.md` mục 10.11–10.12 và demo `Plan_App/Demo/flow-editor.html`.

> **Trạng thái (2026-11-13):** build thành công với .NET SDK 8.0.428 + VisionPro 9.0 CR2; 44/44 test đạt. Đã thử trên app thật (UI Automation, backend thử nghiệm): đăng nhập thẻ/mật khẩu + phân quyền, Duyệt, Lịch sử, Thống kê, So sánh, Kích hoạt. **Chưa thử:** đầu đọc RFID thật trên cổng COM, các tool VisionPro thật trên ảnh thật (chờ dữ liệu ảnh), kéo-thả bằng chuột tay.

## Cấu trúc

| Project | Nội dung | Phụ thuộc |
| --- | --- | --- |
| `src/VisionApp.Flow` | Model flow (JSON), engine (nhánh, bỏ qua, breakpoint, chạy đến đây), kiểm tra hợp lệ, bộ tính biểu thức an toàn, 24 loại node (bảng dưới), kho phiên bản + so sánh (`Versioning/`) | Newtonsoft.Json |
| `src/VisionApp.Flow.VisionPro` | Node chạy tool VisionPro thật cùng Key với node giả lập; lưu tool từng node bằng `CogSerializer` (`.vpp`); mở editor gốc; đọc thư mục ảnh thật (+ `labels.csv` làm golden set) | VisionPro 9.0 (`C:\Program Files\Cognex\VisionPro\ReferencedAssemblies`) |
| `src/VisionApp.Publishing` | Gửi kết quả + ảnh lên backend; client API (đăng nhập, duyệt, lịch sử, thống kê, audit) | — |
| `src/VisionApp.Devices` | Thiết bị sản xuất port từ SmartInspection: camera Hikrobot MVS (`MvsCamera`: Software Trigger, đèn qua line output, trigger lại khi timeout, tự mở lại camera), PLC Modbus TCP (`PlcService`: handshake Trigger / Trạng thái / Kết quả / Mã lỗi, mỗi camera một trigger, heartbeat), cấu hình `devices.json` | NModbus4, MvCameraControl.Net (trong `lib/`), VisionPro (cho MVS) |
| `src/VisionApp.UI` | App WPF (MVVM): đăng nhập RFID/mật khẩu, **Run (S2)**, Setup › Flow (Nodify, so sánh / kích hoạt phiên bản), Duyệt (S8), Lịch sử (S9), Thống kê (S10), Cài đặt thiết bị (camera / PLC) | CommunityToolkit.Mvvm, Nodify |
| `tests/VisionApp.Flow.Tests` | 64 test: engine, điều kiện, liên kết, validator, gửi dữ liệu, phiên bản, so sánh, biểu thức, tool đo lường, rẽ nhánh, giới hạn Min/Max, ToolBlock, handshake PLC (thanh ghi giả), Ảnh từ file, Fixture không Pose | xunit |

## Thư viện tool

| Nhóm | Tool | Bản thật (VisionPro) | Editor gốc |
| --- | --- | --- | --- |
| Nguồn ảnh | Camera | Editor: ảnh thư mục / giả lập. Màn Run: camera MVS (Hikrobot) hoặc thư mục ảnh theo Cài đặt thiết bị | — |
| Nguồn ảnh | **Ảnh từ file** | Một file cố định, hoặc lần lượt từng ảnh trong thư mục (mỗi lần chạy lấy ảnh kế tiếp); nút "…" để chọn. Flow không có node Camera đang bật thì màn Run không chụp camera | `CogImageFile` / System.Drawing |
| Xử lý ảnh | Màu → xám, Lọc / ngưỡng | `CogImageConvertTool`, `CogIPOneImageTool` | Có |
| Định vị | PatMax, Fixture, Tìm đường thẳng, Tìm đường tròn | `CogPMAlignTool`, `CogFixtureTool`, `CogFindLineTool`, `CogFindCircleTool` | Có |
| Đo lường | Caliper; Khoảng cách điểm–điểm, điểm–đường, Góc 2 đường | `CogCaliperTool`; 3 tool hình học tính trong app | Caliper có |
| Phát hiện | Blob, Histogram | `CogBlobTool`, `CogHistogramTool` | Có |
| Nhận dạng | Mã vạch / 2D, OCR | `CogIDTool`, `CogOCRMaxTool` | Có |
| Logic | Điều kiện, Rẽ nhiều nhánh, Biểu thức, Biến toàn cục, **Kiểm tra giới hạn** (Min/Max cho 4 giá trị; ra Đạt, số giá trị ngoài, lề) | Logic app | — |
| Kết quả & I/O | Kết quả → PLC, Gửi Python/Claude, Lưu ảnh, Ghi log | Logic app | — |
| Tương thích | ToolBlock (.vpp) | `CogToolBlock`: nạp file; chấm như SmartInspection (kết quả chạy + output Đạt / chỉ kết quả chạy / chỉ output Đạt); 4 output số + 1 output chuỗi ra cổng; tự gán input `Model` = tên recipe | `CogToolBlockEditV2` |

Chưa làm: Vòng lặp, Nhóm (sub-flow), Script C#, VisionPro Deep Learning, hiệu chuẩn. Tool thật cần ảnh xám 8-bit (Caliper, Tìm đường thẳng/tròn) báo lỗi rõ nếu ảnh màu — thêm node Màu → xám phía trước.

## Đăng nhập và phân quyền

- Tạo tài khoản trên backend: `python -m visionapp user --id ks1 --name "Tên" --role engineer --password ... --card <UID thẻ>` (vai trò `operator` / `engineer` / `admin`).
- Đầu đọc RFID: đặt `VISIONAPP_RFID_PORT=COM5` (và `VISIONAPP_RFID_BAUD` nếu khác 9600). Khung dữ liệu hỗ trợ `STX UID ETX` hoặc `UID + CR/LF`. Không đặt: chỉ đăng nhập bằng mật khẩu / nhập mã thẻ tay.
- Quẹt thẻ ở bất kỳ màn nào = đổi người dùng. Tự đăng xuất sau 15 phút không thao tác (`VISIONAPP_AUTO_LOGOUT_MIN`).
- Setup và Kích hoạt cần quyền Kỹ sư; duyệt cần đăng nhập. Người duyệt / kích hoạt ghi vào audit log theo phiên đăng nhập trên máy chủ.

## Phiên bản flow

Lưu tại `%LOCALAPPDATA%\VisionApp\Flows\<recipe>\<camera>` (đổi bằng `VISIONAPP_FLOWS_DIR`): `v<n>.flow.json` + `.meta.json` (người, thời điểm, ghi chú), `active.json`, `draft.flow.json`. Bản đã kích hoạt không bị sửa. Lần chạy đầu, CAM3 có sẵn v1 "đang chạy" mẫu để thử So sánh. **Lưu ý:** tham số tool VisionPro (`.vpp` của từng node, ví dụ pattern đã train) chưa được đóng phiên bản cùng flow.

## Build và chạy

Yêu cầu: Windows x64, .NET SDK 8 trở lên (đã cài 8.0.428). Gói NuGet tự tải từ nuget.org khi build (`csharp/nuget.config` chỉ dùng nuget.org để tránh nguồn gói offline hỏng trên máy).

**VS Code** (mở thư mục `Vision_App`):

| Việc | Cách làm |
| --- | --- |
| Chạy và debug app | **F5** (cấu hình "Vision App (debug)" trong `.vscode/launch.json`, tự build trước) |
| Build | **Ctrl+Shift+B** |
| Chạy test | Ctrl+Shift+P → *Tasks: Run Test Task* |
| Mở app không debug | Ctrl+Shift+P → *Tasks: Run Task* → `run` |

**Dòng lệnh:**

```
cd csharp
dotnet build VisionApp.sln -c Debug
dotnet test tests/VisionApp.Flow.Tests -p:Platform=x64
src\VisionApp.UI\bin\x64\Debug\net48\VisionApp.exe
```

Lỗi khi chạy app được ghi vào `%LOCALAPPDATA%\VisionApp\error.log`.

- **Máy có VisionPro:** thanh trạng thái hiện "VisionPro 9.0". Bấm **Thư mục ảnh…** để chọn ảnh thật. Chọn node PatMax → **Mở editor VisionPro đầy đủ…** để train pattern trên ảnh hiện tại. Tool lưu ở `%LOCALAPPDATA%\VisionApp\Tools\{camera}_{node}.vpp`.
- **Máy không có VisionPro:** bỏ project `VisionApp.Flow.VisionPro` khỏi solution (hoặc build riêng `VisionApp.UI.csproj`). App chạy với node giả lập và ảnh giả lập, giống demo HTML.
- Với "Ảnh giả lập", node VisionPro tự chạy bản giả lập, nên flow mẫu CAM3 luôn chạy được.

## Lưu ý triển khai

- DLL Cognex tham chiếu với `Private=false` (dùng bản trong GAC do bộ cài VisionPro đăng ký); đã chạy được trên máy này. Máy sản xuất cần cài VisionPro runtime và có giấy phép; thiếu thì app báo và chuyển sang node giả lập.
- Nodify 6.0.0 chạy được trên net48 (đã kiểm tra).

## Đã có / chưa có so với demo đã chốt

| Hành vi (Plan.md 10.12) | Trạng thái |
| --- | --- |
| Kéo tool vào canvas, bấm đúp để thêm và tự nối | Có |
| Nối dây kiểm tra kiểu, không vòng kín, mỗi cổng vào một dây | Có (báo lý do ở thanh thông báo) |
| Gỡ dây | Có (Alt + bấm cổng, theo Nodify) |
| Thả dây ra nền → danh sách tool hợp kiểu | Có (menu theo nhóm; chọn là thêm node tại điểm thả và tự nối; thả lên thân node thì nối vào cổng hợp kiểu còn trống) |
| Liên kết tham số 🔗: hằng số / output node trước / biến toàn cục / biểu thức | Có; "Biểu thức…" xem trước giá trị khi gõ |
| Điều kiện dạng bảng + kết quả từng điều kiện | Có |
| Chạy 1 lần, liên tục, từng bước, breakpoint, chạy đến đây | Có; menu chuột phải trên node: chạy đến đây, breakpoint, tắt/bật, editor VisionPro, đổi tên, nhân bản, xóa |
| Undo/redo, nhân bản, xóa, lưu/mở flow JSON | Có (di chuyển node chưa vào undo) |
| Ảnh tại output node + đồ họa | Có (node giả lập vẽ đầy đủ; node thật vẽ dấu vị trí + nhãn, chưa đổi hệ tọa độ fixture) |
| So sánh golden set, Kích hoạt có ghi chú | Có: so sánh trên tối đa 160 ảnh (nhãn từ ảnh giả lập hoặc `labels.csv`), cảnh báo báo nhầm > 2 %, ảnh đổi kết quả bấm đúp để mở; kích hoạt cần Kỹ sư, ghi chú bắt buộc, áp dụng ngay / khi đổi ca, ghi audit log máy chủ. Nút "Quay về bản cũ" có trong kho (`Rollback`) nhưng chưa có nút trên giao diện |
| Theme sáng, đa ngôn ngữ VI/EN | Chưa |
| Màn Run (S2): lưới camera, AUTO, chạy tất cả (F5), bộ đếm, log, Live, chạy từ file | Có, xem mục "Màn Run và thiết bị" |
| Thu ảnh theo trigger PLC | Có: camera MVS + PLC Modbus TCP (port từ SmartInspection). **Chưa thử với camera / PLC thật**; đã thử với PLC giả Modbus TCP |

## Editor VisionPro và ROI

Mở editor VisionPro của node (nút "Mở editor VisionPro đầy đủ…" hoặc chuột phải node) thì tool nhận **đúng ảnh mà node sẽ xử lý**: ảnh ra của node phía trước (đã qua Fixture, Màu → xám…), cùng ROI / Pose đang nối. App dùng kết quả lần chạy gần nhất; nếu các node phía trước chưa chạy thì tự chạy chúng trên ảnh thử.
ROI vẽ ở tab Region nằm trong hệ tọa độ của ảnh đó (vd "ChiTiet" sau Fixture) nên đi theo chi tiết. Đóng editor là lưu `.vpp` và flow tự chạy lại để xem kết quả mới.
Cổng ROI có nối thì vùng nối vào sẽ thay vùng vẽ trong editor.

Fixture: cổng Pose không bắt buộc. Không nối thì dùng Translation / Rotation đặt trong editor; có nối mà node trước không cho Pose (PatMax không tìm thấy) thì báo lỗi.

## Màn Run và thiết bị

Mở app là vào màn **Run**. Mỗi camera là một ô: ảnh + đồ họa, OK/NG, thời gian, tóm tắt node NG, bộ đếm, dải 16 kết quả gần nhất.
Bấm phải vào ô: chụp & kiểm tra, kiểm tra bằng ảnh từ file, Live, lưu ảnh, phóng to (hoặc bấm đúp tiêu đề).
**AUTO** lắng nghe trigger PLC (chưa bật PLC thì dùng trigger giả lập mỗi 1,5 s). **F5** chạy tất cả camera một chu kỳ.
Bộ đếm lưu ở `counters.json`; reset cần Kỹ sư. Kích hoạt flow "khi đổi ca" thì hiện nút "Áp dụng bản chờ đổi ca".

**Thiết bị…** (cần Kỹ sư, dừng AUTO trước):

| Tab | Nội dung |
| --- | --- |
| Camera | Mỗi camera chọn Ảnh giả lập / Thư mục ảnh / Camera MVS. MVS: Serial (nút Quét camera), Exposure, Gain, Timeout, số lần trigger lại khi timeout, ép Mono8, line đèn + thời gian chờ đèn. Nút **Chụp thử** chụp bằng cấu hình đang sửa |
| PLC | IP, port, Unit ID, chu kỳ đọc; thanh ghi Trigger chung, mã chạy tất cả, Trạng thái, Kết quả chu kỳ, Kết quả lần chạy, Heartbeat; theo camera: mã trên Trigger chung, Trigger / Trạng thái riêng, Kết quả, Mã lỗi. Nút **Kiểm tra kết nối** |

Handshake PLC (giống SmartInspection, mở rộng cho mỗi camera một trigger):

1. PLC ghi mã camera (1 = CAM1 …) hoặc mã chạy tất cả (99) vào Trigger chung (D100), hoặc ghi khác 0 vào Trigger riêng của camera.
2. PC ghi Trạng thái = 1 (bận), chụp và chạy flow đang kích hoạt.
3. PC ghi Kết quả camera (1 OK / 2 NG / 3 lỗi) và Mã lỗi (thứ tự "Loại lỗi" của node Kết quả NG đã chạy: 1 Xước, 2 Móp, 3 Thiếu chi tiết, 4 Sai kích thước, 5 Bẩn; 0 = OK). Mã 99 ghi thêm Kết quả chu kỳ.
4. PC ghi Trạng thái = 2 (xong) rồi xóa Trigger (nếu bật "PC tự xóa Trigger"). Mã không khớp camera nào thì Trạng thái = 3.

Camera có trigger riêng chạy song song. Mất kết nối PLC thì tự kết nối lại mỗi 2 giây và báo trên màn Run.

Camera MVS cần **cài MVS runtime của Hikrobot** trên máy chạy (`lib/MvCameraControl.Net.dll` chỉ là lớp bọc .NET). Chưa cài thì ô camera báo "Chưa cài MVS runtime" và app vẫn chạy.
Khác SmartInspection: hết thời gian chờ ảnh thì trigger lại (mặc định 1 lần); 2 lần timeout liên tiếp thì tự đóng và mở lại camera ở lần chụp sau.

Dữ liệu app (flow, bộ đếm, `devices.json`, log lỗi) nằm trong `%LOCALAPPDATA%\VisionApp`; đặt `VISIONAPP_APPDATA` để dùng thư mục khác (vd khi chạy thử).

## Thêm một tool VisionPro mới

1. Thêm node giả lập trong `VisionApp.Flow/Nodes/Simulated` (Key, cổng, tham số) và đăng ký trong `NodeRegistry.CreateSimulated`.
2. Thêm node thật kế thừa `VisionProNode<TTool>` trong `VisionApp.Flow.VisionPro`, viết `ExecuteReal`, đăng ký trong `VisionProSetup.Register`.
3. Thêm editor gốc vào `VisionProToolStore.OpenEditor`.
