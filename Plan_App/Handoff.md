# Handoff — Vision App (cập nhật 2026-11-15, sau bước G + xóa màn cũ)

File này tóm tắt trạng thái dự án để bắt đầu session mới. Đọc kèm [Plan.md](Plan.md) (mục 10.11, 10.12) và [csharp/README.md](../csharp/README.md).

## 0. Bắt đầu session mới (đọc trước)

- **Đang làm:** nối engine thật vào giao diện kiểu VisionMaster (`csharp/src/VisionApp.UI/Demo/`).
  - Plan đã duyệt: `C:\Users\hnguy\.claude\plans\b-y-gi-1-l-curried-matsumoto.md` (7 bước A–G).
  - Nhánh git **`vm-engine`**, mỗi bước một commit; `main` còn ở trước khi nối engine.
- **Đã xong A–G** (xem mục 3, "Nối engine vào giao diện VisionMaster"). Build sạch, **105 test đạt**.
- **Việc tiếp theo:**
  - **Đã xóa màn cũ (người dùng duyệt 2026-11-15):** flow editor Nodify (FlowEditorView + FlowEditorViewModel, ToolEditorWindow, Inspector…), màn Sản xuất cũ (RunView / RunViewModel), DeviceSettingsWindow, VisionImageView, gói Nodify. **Giữ** Duyệt ca (Claude), Lịch sử, Thống kê — mở qua Hệ thống › Duyệt và truy vết. Code cũ tra cứu ở commit trước `xóa màn cũ` hoặc nhánh `ui-truoc-visionmaster`.
  - Người dùng sẽ tự thử trigger bằng Modbus Poll + `tools/plc_sim.py` (xem mục 5). Chờ phản hồi.
  - Chưa thử: camera MVS thật, PLC thật, node "Gửi PLC" (plcwrite) trên app, chọn thư mục ảnh khi So sánh luồng dùng camera.
- **File chính của phần mới:**
  - Engine: `VisionApp.Flow/Vm/VmFlow.cs`, `Engine/FlowEngine.cs` (Checks, VerdictOfModules), `Model/FlowDocument.cs` (Sequence, Checks, Ui, ToolDir), `Versioning/FlowVersionStore.cs` (ToolDir, DraftFrom, PruneDraftTools).
  - Giao diện: `UI/Demo/Bridge/` (ToolMap, VmBridge, EngineRun, ResultAdapter, VmVersionHost, VmProduction), `UI/Demo/DemoApp.Panel.Real.cs` (hộp tham số module thật), `DemoApp.Run.cs` (chạy bằng engine), `DemoApp.Versions.cs` (kích hoạt / so sánh / phân quyền), `DemoApp.Production.cs` (AUTO, Vận hành, thanh trạng thái), `DemoApp.Devices.cs` (Camera / Giao tiếp / Trigger), `DemoFrame.cs` (ảnh thật).
  - Sản xuất: `VisionApp.Flow/Vm/Production.cs` (ProductionPlan, ProductionChannel), `UI/Services/CameraPool.cs` (camera dùng chung), `UI/Services/PlcRunner.cs` (IPlcHost).
  - Test: `tests/VisionApp.Flow.Tests/` VmEngineTests, VmFlowTests, ToolVersionTests, ToolSettingsTests (VisionPro thật).
- **Thử trên app (không đụng dữ liệu thật):**
  - Chép `csharp/src/VisionApp.UI/bin/x64/Debug/net48` ra thư mục tạm, đặt `VISIONAPP_APPDATA` = thư mục tạm, chạy app.
  - Màn mới mở recipe trong `<APPDATA>/Flows/` (recipe mở lần trước ghi trong `ui-settings.json`).
  - Backend thử: cổng 8765 (mục 5). Backend thật: task `backend: run` (cổng 8000); DB thật chỉ có tài khoản `admin`.
  - UI Automation: cửa sổ phóng to lệch -8 px; luôn đưa app lên trước khi bấm, để không bấm vào cửa sổ khác.
- **Hạn chế đang biết:** ROI trên khung ảnh chỉ chữ nhật thẳng / tròn (góc xoay nhập số); Undo không gồm thay đổi trong tool; ResultAdapter đặt nhãn chữ ở góc trái trên ảnh.
- **Lưu ý môi trường:**
  - `csharp/global.json` ghim SDK 8.0.428 (máy có SDK 9.0.321 cài thiếu, làm lỗi build) — giữ file này.
  - Người dùng vừa chuyển `Vision_App/.CLAUDE` ra gốc `.CLAUDE` (thay đổi của người dùng, chưa commit).

## 0b. Tool của giao diện VisionMaster (2026-11-17, nhánh `tool-that`)

- Danh sách phần còn thiếu của app và trạng thái từng tool: [Tien_do.md](Tien_do.md).
- **86 / 86 module có engine thật**:
  - Trong app (`VisionApp.Flow/Nodes/VmNodes.cs`, `Calib.cs`): tạo hình học, căn chỉnh / tâm xoay / đổi tọa độ / tỷ lệ, hiệu chuẩn N điểm, nạp hiệu chuẩn (.calib), ánh xạ camera, logic, định dạng chuỗi, script biểu thức, nhóm, đo thời gian, tập dữ liệu, lưu văn bản, phân tích / đóng gói giao thức, gửi TCP, thu nhiều ảnh, nguồn sáng (COM), IO camera (MVS line output). Gửi / ghi file chỉ khi chạy sản xuất (`PlcHooks.InProduction`).
  - VisionPro (`VisionApp.Flow.VisionPro/VisionProNodes3.cs`): hình chữ nhật / tứ giác / đỉnh (Blob), nhiều đường (MultiLineFinder), bàn cờ + méo (CalibCheckerboard), ghép ảnh, hình thái học, nhị phân, phép toán ảnh (IPTwoImage), độ nét (ImageSharpness), hiệu chỉnh bóng, chuẩn hóa, trích / đo / nhận dạng màu (ColorExtractor / ColorMatch), OCV (OCVMax), lỗi cạnh cung / thẳng (FindCircle / FindLine), tương phản lỗi (PatInspect). Định vị Mark, khoảng cách cạnh, OCR / mã "học sâu" dùng PatMax / Caliper / OCRMax / CogID.
  - OpenCV (`VisionApp.Flow.OpenCv`, OpenCvSharp4 4.13, mô hình ONNX): phân loại, phát hiện (YOLO v5 / v8), phân vùng, bất thường.
  - Khai báo cổng / tham số chung ở `VisionApp.Flow/Nodes/ImageToolSpecs.cs` (máy không có thư viện vẫn mở / lưu flow được, chạy thì báo rõ thiếu gì). Kiểu cổng mới: `Calib` (CalibG px → mm), hình học `RectG`.
- Chưa thử với thiết bị / dữ liệu thật: mô hình .onnx của người dùng, bộ điều khiển đèn, IO camera MVS, OCV / ColorMatch / ColorExtractor (cần train trong editor VisionPro qua "Nâng cao…").
- Test: 124 đạt (có test VisionPro thật trên ảnh tổng hợp: chữ nhật xoay, tứ giác, đỉnh, nhị phân, hình thái, phép toán, ghép, tương phản lỗi).

## 1. Dự án là gì

- **App desktop kiểm tra ngoại quan công nghiệp:** tối đa 4 camera mỗi trạm, mỗi camera có trigger riêng và trả OK/NG riêng về PLC.
- **Gửi kết quả lên backend**, nơi Claude review kết quả.
- **Ngôn ngữ giao diện:** VI / EN.
- **Đăng nhập:** thẻ RFID (đầu đọc qua cổng COM), có đăng nhập bằng mật khẩu dự phòng.

| Thư mục | Nội dung |
|---|---|
| `csharp/` | `VisionApp.sln`: app WPF .NET Framework 4.8 x64 (MVVM, CommunityToolkit.Mvvm; giao diện kiểu VisionMaster tự vẽ, không dùng Nodify) |
| `backend/` | Python FastAPI (venv `backend/.venv`); dev dùng SQLite + hàng đợi DB + Claude mock |
| `Plan_App/` | `Plan.md`, `Wireframe_UI.md`, `Demo/` |
| `SmartInspection/` | App cũ của người dùng; nguồn port camera MVS + PLC Modbus |

### Project trong `csharp/src`

| Project | Vai trò |
|---|---|
| `VisionApp.Flow` | Engine flow node, node giả lập, node logic/hình học, phiên bản flow, so sánh, runtime `CameraChannel` |
| `VisionApp.Flow.VisionPro` | Node VisionPro 9.0 thật (cùng Key với node giả lập), `VisionProToolStore` (.vpp), đọc thư mục ảnh |
| `VisionApp.Devices` | Camera Hikrobot MVS (`MvsCamera`), PLC Modbus TCP (`PlcService`), `devices.json` |
| `VisionApp.Publishing` | Gửi kết quả lên backend |
| `VisionApp.UI` | Shell, Run (S2), Setup › Flow, Duyệt (S8), Lịch sử (S9), Thống kê (S10), Cài đặt thiết bị |
| `tests/VisionApp.Flow.Tests` | xunit, **96 test đạt** (máy có VisionPro chạy thêm test với tool Cognex thật) |

## 2. Quyết định đã chốt (không hỏi lại)

- **Nền tảng:** VisionPro 9.0 CR2 x64 có license, cài ở `C:\Program Files\Cognex\VisionPro`. App là WPF (không dùng Python UI vì không nhúng được editor VisionPro). Thao tác chuột + bàn phím, một màn hình, độ phân giải mỗi trạm khác nhau.
- **Truyền thông:** PLC chỉ qua Ethernet, giao thức **Modbus TCP**. Ngoại vi chỉ gồm **camera MVS, PLC và đầu đọc RFID (COM)**.
- **PLC không gửi mã sản phẩm**, app tự sinh `inspection_id`. **Cách đặt mã sản phẩm: người dùng tự quyết sau, KHÔNG hỏi lại.**
- **Setup = flow editor dạng node** (giống cách làm của Hikrobot VisionMaster, nhưng giao diện riêng).
- **Quyết định 2026-11-14 (thay quyết định 2026-11-13 về editor):** người dùng thấy phải mở editor Cognex để chỉnh là bất tiện → **cài đặt tool ngay trong app** (panel + vẽ ROI + Train PatMax), engine vẫn là Cognex. Editor gốc chỉ còn là nút "Nâng cao (editor VisionPro)…". Plan đã duyệt: `C:\Users\hnguy\.claude\plans\b-y-gi-1-l-curried-matsumoto.md`.
- **Quyết định 2026-11-13:**
  - Giữ giao diện node.
  - **Phần app cần tối ưu là tích hợp camera và kiểm tra truyền thông** với PLC và ngoại vi.
- **Phản hồi người dùng:** app còn **nhiều thao tác thừa**. Cần cắt bước quanh editor VisionPro: không để tham số trùng hoặc không có tác dụng, có mặc định hợp lý.
- **Hướng dài hạn (2026-11-14):** người dùng muốn **bỏ hẳn VisionPro về lâu dài** và **chạy được khi không có VisionPro**. Hiện mọi trạm có license đầy đủ. Kế hoạch ở mục 6.2, **chưa được duyệt**.
- **Không dùng FG003** (`E:\PROJECT2026\FG003`) trong dự án này: người dùng yêu cầu bỏ ra.

## 3. Đã làm xong (đã thử trên app thật)

- **Màn Run (S2):**
  - Lưới camera, AUTO, chạy tất cả (F5), bộ đếm, log, Live, chạy từ file, trạng thái thiết bị.
  - Nút "Thiết bị…" mở cài đặt camera / PLC.
- **Flow editor:**
  - Menu chuột phải trên node: chạy đến đây, breakpoint, tắt, mở editor VisionPro, đổi tên, nhân bản, xóa.
  - Thả dây ra nền → menu tool hợp kiểu, chọn là tự thêm + nối.
  - Liên kết 🔗 dạng biểu thức, xem trước giá trị khi gõ.
  - Menu theme tối.
- **Tool:**
  - Kiểm tra giới hạn (Min/Max cho 4 giá trị).
  - ToolBlock chấm như SmartInspection; input `Model` = tên recipe.
- **Camera MVS + PLC Modbus** (port từ SmartInspection):
  - Handshake: Trigger chung D100 (mã camera 1–4, 99 = chạy tất cả), Trạng thái D101 (1 bận / 2 xong / 3 lỗi), Kết quả chu kỳ D102.
  - Mỗi camera: thanh ghi Kết quả 110 / 112 / … (1 OK / 2 NG / 3 lỗi) và Mã lỗi 111 / 113 / …; trigger riêng chạy song song.
  - Heartbeat, tự kết nối lại.
  - Đã chạy đầu–cuối với PLC giả; **chưa thử camera / PLC thật** (máy dev chưa cài MVS runtime).
- **Sửa lỗi ROI / editor VisionPro (2026-11-13):**
  - Editor nhận đúng ảnh / ROI / Pose đầu vào của node (`FlowEditorViewModel.InputsForEditor` → `VisionProToolStore.OpenEditor(..., inputs)`). Trước đó editor Fixture không có ảnh.
  - Đóng editor thì lưu `.vpp` và flow tự chạy lại.
  - Pose của Fixture không bắt buộc: không nối thì dùng phép biến đổi đặt trong editor; có nối mà thiếu Pose thì báo lỗi.
- **Node mới "Ảnh từ file"** (`imagefile`):
  - Chế độ một file hoặc thư mục lần lượt; nút "…" chọn đường dẫn (`ParamSpec.Browse`).
  - Khung ảnh hiện ảnh đã đọc (`DisplayFrame`).
  - Màn Run không chụp camera nếu flow chỉ dùng ảnh file (`ImageFileNode.NeedsCamera`).
- **Engine:**
  - Node VisionPro chọn chạy thật hay giả lập theo ảnh ở cổng vào (`VisionProNode.Execute`).
  - Có `FlowEngine.InputsOf`.

- **Panel cài đặt tool trong app (2026-11-14, đã thử trên app thật với Blob và PatMax):**
  - Schema trung lập `VisionApp.Flow/Settings/ToolSettings.cs` (trường, ROI, thao tác); adapter Cognex ở `VisionApp.Flow.VisionPro/VisionProSettings.cs`. Backend OpenCV sau này chỉ cần adapter mới.
  - Có adapter: PatMax (score, góc, co giãn, số kết quả, timeout, vùng tìm, vùng mẫu + Train), Blob, Caliper (mũi tên hướng tìm), Fixture (tên hệ tọa độ; gốc/góc khi không nối Pose), Histogram, Màu → xám, Mã vạch (bật loại mã, số mã), Tìm đường thẳng / tròn, vùng của Lọc và OCR. Chuỗi phép lọc, font OCR, ToolBlock vẫn dùng "Nâng cao…".
  - Tool Cognex là nơi giữ tham số duy nhất. `ParamSpec.ToolOwned` đánh dấu tham số cũ; mở node lần đầu thì chuyển giá trị cũ vào tool, xóa khỏi JSON và ghi file đánh dấu `Tools/<CAM>_<node>.params-migrated` (khóa cũ còn sót trong flow chưa lưu không ghi đè nữa). Tham số đang 🔗 vẫn ghi đè lúc chạy. Tham số chưa từng có tác dụng (góc PatMax, phép lọc, số caliper, loại mã) chỉ bị bỏ, không áp vào tool.
  - Khung ảnh `VisionImageView`: zoom con lăn, kéo nền để di chuyển, bấm đúp vừa khung; ROI kéo / đổi cỡ / xoay (Shift 15°), phím mũi tên dịch 1 px. Khung ảnh và panel phải kéo giãn được.
  - Đổi tham số → sau 250 ms lưu `.vpp` + chạy lại flow (`FlowEditorViewModel.RerunNow`); panel giữ nguyên khi chạy lại.
  - ROI và đồ họa kết quả đổi tọa độ qua `ICogImage.GetTransform`, nên đúng cả sau Fixture.
  - `.vpp` lưu không kèm ảnh vào / kết quả (khoảng 5 KB thay vì 4,9 MB); PatMax giữ ảnh train.
- **Cửa sổ chỉnh tool + vẽ kết quả (2026-11-14, đã thử trên app thật với PatMax, Blob, Fixture):**
  - Bấm đúp node / menu "Chỉnh tool…" / nút "⤢ Mở cửa sổ chỉnh tool…" → `Views/ToolEditorWindow` (ảnh lớn, ROI, panel đầy đủ, bảng KẾT QUẢ TOOL, Chạy F5, ảnh trước/sau). Dùng chung InspectorViewModel với panel bên phải. Node chưa có panel (ToolBlock) thì bấm đúp mở editor VisionPro.
  - Node thật vẽ kết quả + bảng chi tiết: PatMax (khung mẫu tại từng kết quả), Blob (viền từng blob), Caliper (vạch cạnh), Fixture (trục X/Y), Mã vạch (viền mã + chuỗi), Histogram, OCR; vẽ cả viền vùng tìm.
  - Thêm tham số (mục "Nâng cao" trong panel): PatMax (tương phản, ngoài vùng, clutter, thuật toán chạy/train, bỏ qua cực tính), Blob (kiểu ngưỡng cố định / tương đối), Mã vạch (IDMax/IDQuick, timeout, kết quả một phần), Fixture (kéo gốc tọa độ trên ảnh).
  - Chạy ngầm khi chỉnh tham số / lấy ảnh vào giữ nguyên ảnh (`FlowRun.HoldImage`), node "Ảnh từ file" chế độ thư mục không nhảy ảnh.
  - **Nhiều ROI trong một node Mã vạch (2026-11-14, đã thử trên app thật với ảnh 3 mã QR):** nút "+ Thêm vùng", mỗi vùng có tên sửa được và nút ×. Danh sách vùng lưu trong tham số `regions` của flow JSON (`Settings/RegionList.cs`, tọa độ "."), nên đi theo phiên bản flow / Undo / Nhân bản. Node đọc lần lượt từng vùng (mỗi vùng 1 mã); cổng ra mới "Các mã (theo vùng)" (vùng không đọc được = chuỗi rỗng) và "Số mã đọc được"; OK khi mọi vùng đều đọc được. Xóa hết vùng → về một vùng của tool như cũ. Cổng ROI có vùng thật thì cổng đó thắng.
  - CogIDTool: bật một mã 2D thì mọi loại mã khác phải tắt → panel tự tắt (bật QR tự tắt DataMatrix / mã 1D…).
  - `csharp/global.json` ghim .NET SDK 8.0.428: máy có thêm SDK 9.0.321 cài thiếu workload, làm hỏng mọi lệnh build.
  - Sửa 2026-11-14 (người dùng báo): đóng editor VisionPro gốc không còn nhảy ảnh (chạy lại bằng `RerunNow`); vùng chỉ bị khóa khi cổng ROI thật sự có vùng (dây `Fixture.roiEdge → roi` không còn khóa vùng); thêm tay nắm giữa cạnh để kéo dãn một chiều; Blob thêm kiểu ngưỡng "Tự động (động)" (mặc định của CogBlobTool mới).

- **Giao diện app = bản sao của demo VisionMaster đã chốt (2026-11-14, người dùng yêu cầu "y hệt demo"):**
  - Demo gốc: `Plan_App/Demo/visionmaster-ui.html`; ảnh tham khảo `Plan_App/Demo/VisionMaster_UI/`.
  - Code ở `csharp/src/VisionApp.UI/Demo/` (port 1-1 từ JavaScript của demo). **Tool hoàn toàn GIẢ LẬP**; engine / VisionPro cũ không dùng ở màn này. Người dùng sẽ tự lên kế hoạch phần tool sau.
    - `DemoCatalog`: 13 nhóm, khoảng 80 tool, tham số, kiểm tra kết quả, ROI mặc định, trợ giúp.
    - `DemoModel`: giải pháp → luồng → module 1 cổng vào / 1 cổng ra; JSON `.vsol` / `.vflow`.
    - `DemoFrame`: ảnh giả 1280×960, 20% khung có lỗi (lỗ nhỏ, QR bẩn, thiếu ký tự).
    - `DemoSim`: kết quả giả của từng tool.
    - `DemoFlowCanvas` + `DemoMinimap`: canvas tự vẽ, không dùng Nodify.
    - `DemoImageView`: zoom, ROI chữ nhật / tròn, vẽ kết quả, X,Y + RGB.
    - `DemoApp*.cs`: menu, thanh công cụ, hộp công cụ bung / ghim, tab luồng, tổng quan luồng, thanh luồng, vùng ảnh / kết quả, hộp tham số nổi, các cửa sổ (Biến toàn cục, Giao tiếp, Camera, Đèn, Trigger, Script, Cài đặt, Nhật ký, Trang chào, Vận hành, Cài đặt mô hình), hoàn tác / làm lại, khóa, chạy 1 lần / liên tục.
    - `DemoSettings`: màu nhấn + trang chào lưu ở `%LOCALAPPDATA%\VisionApp\ui-settings.json`; màu nhấn áp ở `App.OnStartup` (đổi màu cần khởi động lại app).
  - `MainWindow`: khung cửa sổ tự vẽ (WindowChrome, thanh menu kiêm thanh tiêu đề); cửa sổ con là lớp phủ trong cửa sổ chính như demo.
  - Duyệt, Lịch sử, Thống kê mở qua **Hệ thống › Duyệt và truy vết** (màn sản xuất cũ và flow editor Nodify đã xóa sau bước G).
  - **Thử giao diện:** đặt biến môi trường `VISIONAPP_UI_TEST` = run / panel / fly / res / model / op / gv / comm / cam / set / hist / welcome, app sẽ tự mở sẵn trạng thái đó (giống `#hash` của demo).
  - 74 test vẫn đạt. Mã UI trước khi đổi nằm ở nhánh git `ui-truoc-visionmaster` (chỉ thay thư mục VisionApp.UI, dùng để tra cứu).

- **Nối engine vào giao diện VisionMaster (2026-11-14/15, nhánh git `vm-engine`, plan đã duyệt `~/.claude/plans/b-y-gi-1-l-curried-matsumoto.md`):**
  - **Đã xong A–E:**
    - A (engine): `FlowDocument.Sequence` (dây thứ tự), `FlowNode.Checks` (min/max theo cổng ra), kết luận theo module khi không có node Kết quả, node camera chọn CAMn qua `FrameImaging.Grab`.
    - B: `VisionApp.Flow/Vm` (tự nối đầu vào, node giả lập `vm:*`, RecipeStore) + `UI/Demo/Bridge` (ToolMap, VmBridge). Màn mới mở / lưu theo recipe (Flows/<recipe>/<luồng>), luồng không gắn camera.
    - C: `.vpp` theo bản (draft/tools, vN/tools; sửa lỗi #1), biến toàn cục `Flows/<recipe>/globals.json`.
    - D: chạy bằng FlowEngine thật, ảnh thật, kết quả / đồ họa / lịch sử (Bridge/EngineRun, ResultAdapter).
    - E: hộp tham số của module thật đọc / ghi ToolSettings (đầu vào, tiêu chí, tham số tool, vùng ROI nhiều vùng, Train, Checks, Nâng cao…) — `Demo/DemoApp.Panel.Real.cs`.
    - F (2026-11-15, đã thử trên app thật):
      - Chuột phải tab luồng: dòng phiên bản, "Kích hoạt…", "So sánh với bản đang chạy…". `ActivateWindow` / `CompareWindow` nhận `ViewModels/IFlowVersionHost` (cài đặt bởi `Demo/Bridge/VmVersionHost`).
      - Kích hoạt ghi vN + chép draft/tools → vN/tools, ghi audit. So sánh: bộ ảnh = thư mục của module "Ảnh từ file" (chế độ một file: thư mục chứa file), luồng dùng camera thì hỏi chọn thư mục; module Nguồn ảnh của hai bản đổi thành "ảnh của lần chạy". Bấm đúp ảnh đổi kết quả: nhảy tới ảnh đó (`ImageFileNode.Seek`) và chạy lại luồng — **chưa thử trên app**.
      - Tab hiện phiên bản: "v2" (xanh, đang chạy, không có nháp), "v2 → nháp*", "nháp*" (* = chưa lưu; so JSON FlowDocument với lần mở / lưu / kích hoạt gần nhất, `VmBridge.IsDirty`). Cập nhật mỗi giây.
      - Phân quyền (`DemoApp.Versions.cs`): sửa / lưu / khóa / hoàn tác cần Kỹ sư (`CanEdit` mở đăng nhập; giữa thao tác chuột thì chỉ báo). Chưa đủ quyền hoặc đang khóa: không kéo module / nối dây / sửa ROI; hộp tham số ở chế độ chỉ xem (dải vàng + nút Đăng nhập / Mở khóa, vẫn Thực thi được). Đổi người dùng / tự đăng xuất → hộp tham số dựng lại theo quyền mới.
      - Sửa lỗi cũ của `FlowComparer`: hai bản dùng chung một ảnh, Fixture VisionPro của bản chạy trước sửa ảnh làm bản sau ra LỖI → mỗi bản đọc ảnh riêng.
      - `FlowVersionStore.Active` / `Meta` / `HasDraft` không tạo thư mục rỗng nữa (trước đây hỏi trạng thái là tạo `Flows/<recipe>/<luồng>` rỗng — dữ liệu thật của người dùng có `ABC-01/CAM1`, `CAM2` rỗng vì vậy).
    - G (2026-11-15, đã thử trên app thật với PLC giả `tools/plc_sim.py`):
      - Bắt đầu sản xuất ở **Giao diện vận hành** (như VisionMaster: nút Chạy liên tục = chờ trigger PLC, Chạy một lần = trigger tay mọi camera, Dừng; cần đăng nhập, PLC đã bật). Không có nút AUTO riêng trên thanh công cụ: dựng kênh theo camera từ **bản đang chạy vN** của mọi luồng đang bật (`ProductionPlan.Build`). Trigger CAMn → chụp **một** ảnh → chạy mọi luồng có Nguồn ảnh = CAMn → kết luận gộp (LỖI > NG > OK) → `PlcService` ghi thanh ghi của CAMn. Đang AUTO thì khóa Chạy 1 lần / Liên tục; kích hoạt bản mới "áp dụng ngay" thì nạp lại kênh.
      - Đã thử: D100=3 → D101 1→2, D114=1, D103=1, D100 về 0; D100=99 → D102=1; D100=7 → D101=3. Kết quả từng module hiện trên màn chỉnh, có lịch sử, gửi máy chủ.
      - `PlcService` qua `IPlcHost` (VmProduction).
      - Camera dùng chung `AppServices.Cameras` (SharedCamera đếm tham chiếu, chụp có khóa): màn cũ, màn chỉnh, kênh sản xuất cùng một camera MVS. Lưu cấu hình camera → đóng hết, lần chụp sau tạo theo cấu hình mới.
      - Các cửa sổ giữ đúng bố cục demo / MO_TA.md, dữ liệu thật bên dưới: Camera (Thông tin: Giao tiếp sim / thư mục / MVS, địa chỉ, trạng thái + Kết nối lại; Thông số chụp; Chụp thử), Giao tiếp (cột icon Thiết bị / Nhận / Gửi / Heartbeat / Phản hồi; thiết bị "1 PLC Modbus TCP"; thanh ghi bắt tay nằm ở Nhận / Gửi / Heartbeat / Phản hồi; Dữ liệu nhận / gửi = nhật ký PLC), Trigger toàn cục (STT / Sự kiện "PLC D100 = n" / Kiểu / Cấu hình "Chạy CAMn: luồng" / Bật; thêm trigger riêng) đọc / ghi `devices.json`; sửa cần Kỹ sư và không đang AUTO. App luôn tạo đủ kênh PLC CAM1…4 khi nạp cấu hình.
      - Màn Vận hành (bố cục demo): ảnh, 3 nút lớn, OK/NG lớn, bộ đếm, bảng biến, dòng thời gian / kênh / PLC.
      - **Nguyên tắc (người dùng nhắc 2026-11-15): mọi UI bám `Plan_App/Demo/visionmaster-ui.html` và `Plan_App/Demo/VisionMaster_UI/VisionMaster_UI/MO_TA.md`** — không thêm nút / bố cục riêng; chức năng thật gắn vào đúng chỗ tương ứng của VisionMaster.
      - Thanh trạng thái thật: Cam1–4 (chưa mở / kết nối / lỗi), PLC (số trigger / mất kết nối), Máy chủ (hàng đợi gửi).
      - Node `plcwrite` (module "Gửi PLC"): ghi giá trị × hệ số vào D (số âm ghi bù hai). Chỉ ghi khi AUTO (`PlcHooks.Write`), chạy thử thì chỉ báo giá trị.
      - Nguồn ảnh = Camera mà chưa chọn camera → camera hiện trong ô (mặc định Cam1), thấy gì chạy nấy. Luồng CAM1…4 cũ chưa chọn camera → camera cùng tên.
  - **Hạn chế đang biết:**
    - ROI trên khung ảnh chỉ chữ nhật thẳng / tròn; góc xoay nhập số.
    - Camera trong màn chỉnh mở riêng (`EngineRun`), có thể tranh chấp MVS với kênh sản xuất cũ — xử lý ở G.
    - Undo không bao gồm thay đổi trong tool.
    - Thay đổi chỉ nằm trong tool (.vpp, ghi ngay vào draft/tools) không làm tab hiện "*".
    - Trạng thái Khóa chưa lưu theo recipe (mở lại app là mở khóa).
    - Luồng có Nguồn ảnh "Ảnh cục bộ" không chạy trong sản xuất (không gắn camera).
  - **Sửa sau khi tự mô phỏng (2026-11-15):**
    - **Nghiêm trọng:** `VmFlow.AutoLink` xóa dây vào đầu vào tùy chọn (A/B/C của module điều kiện) của flow cũ khi chưa có lựa chọn đã lưu → module điều kiện không kiểm gì → `All()` rỗng = đạt → OK sai, PLC nhận OK. Sửa: giữ dây hợp lệ đang có (lưu thành lựa chọn); module điều kiện không kiểm được điều kiện nào → LỖI. Dữ liệu thật của người dùng (ABC-01/CAM3 nháp, v1) còn đủ dây, không bị ảnh hưởng.
    - Ảnh giả lập của engine (SimulatedPart 2448×2048) giờ vẽ thật (`ImageUtil.RenderPart`) thay vì tấm demo "LOT 2611-A" → đồ họa kết quả khớp ảnh; ảnh gửi máy chủ cũng đúng.
    - `devices.json` hỏng: giữ bản `.bad-<thời gian>` và báo lên nhật ký / toast (trước đây lặng lẽ dùng mặc định, lần Lưu sau ghi đè mất cấu hình).
    - Đăng nhập chờ backend tự chạy sẵn sàng (tối đa 20 s); màn Vận hành làm mới dòng PLC mỗi giây (PLC rớt thấy ngay, chữ đỏ); lỗi mạng PLC dịch sang tiếng Việt (`PlcService.Friendly`); bố cục hộp Camera (trạng thái lỗi dài, ô Line bật đèn).
    - Nhóm "Thu nhận ảnh" (2026-11-15): Nguồn ảnh đổi Camera ↔ Ảnh cục bộ thì hộp tham số dựng lại ngay; Ảnh cục bộ có Kiểu (Một file / Thư mục lần lượt), đường dẫn + nút mở, số ảnh trong thư mục (trước đây không có chỗ chọn thư mục → không đọc được ảnh). "Xuất ảnh" nối node `saveimg` (ghi file thật). "Thu nhiều ảnh", "Nguồn sáng" vẫn giả lập (cần điều khiển đèn / phơi sáng nhiều lần — trạm không có bộ điều khiển đèn).
    - Test tích hợp Modbus TCP thật (`ModbusIntegrationTests`, PLC giả trong test): bắt tay, chạy tất cả, mã lạ, PLC rớt / có lại, PLC bật sau, trigger dồn dập, trigger riêng song song + heartbeat, kiểm tra kết nối, dừng khi đang chạy.
    - Bộ đếm sản xuất chưa lưu xuống đĩa (mở lại app về 0).
  - Test: 105 đạt.

## 4. Lỗi / việc còn tồn

| # | Mức | Vấn đề |
|---|---|---|
| 1 | — | **Đã sửa (bước C, nhánh vm-engine)**: tool theo bản draft/tools, vN/tools |
| 2 | — | **Đã sửa 2026-11-14** (panel cài đặt tool, node không ghi đè tham số nữa) |
| 3 | TB | `.vpp` không còn kèm ảnh (đã sửa). Còn: xóa node không xóa `.vpp` / file đánh dấu; node mới trùng id có thể nhận nhầm cấu hình cũ |
| 6 | TB | Panel cài đặt: chưa có Undo (Ctrl+Z) cho thay đổi trong tool. Mới thử trên app thật với Blob và PatMax; Caliper, Fixture, Mã vạch, Tìm đường thẳng / tròn mới qua build và test đơn vị, cần ảnh thật để thử |
| 4 | TB | Ba chấm PLC / Server / Claude trên thanh tiêu đề vẫn tĩnh |
| 5 | Thấp | Chưa có node Vòng lặp và Nhóm; chưa ghi giá trị đo lên PLC; chưa thử RFID thật |

**Bản nháp CAM4 của người dùng** (`%LOCALAPPDATA%\VisionApp\Flows\ABC-01\CAM4\draft.flow.json`):
- Gồm 3 node: Ảnh từ file → Fixture → Mã vạch.
- **Thiếu node Kết quả**, nên không kích hoạt được.
- Dây `Fixture.roiEdge → ID.roi` thừa (Fixture VisionPro không xuất vùng này).
- Fixture không có Pose nên không có tác dụng.
- Thư mục ảnh `E:\ProjectVision\04. Vision\Vision` lẫn nhiều ảnh khác loại.
- Đã báo người dùng; người dùng tự sửa flow.

## 5. Môi trường và cách thử

- **Git (2026-11-14):** repo ở `E:\ProjectVision\Vision_App`, nhánh `main`. Không đưa vào git: bin/obj/.vs, `backend/.venv`, `backend/data` (DB + ảnh thật). Chưa có remote.
- **Build / test:**
  - `cd csharp; dotnet build VisionApp.sln -p:Platform=x64`
  - `dotnet test tests/VisionApp.Flow.Tests -p:Platform=x64`
  - `csharp/nuget.config` xóa các nguồn NuGet: giữ nguyên file này.
- **Backend tự chạy (2026-11-15):** mở app mà máy chủ (`VISIONAPP_SERVER`, mặc định http://127.0.0.1:8000) là máy này và chưa có gì nghe ở cổng đó → app chạy `backend/.venv/Scripts/python.exe -m visionapp all --port N` (ẩn, log `<dữ liệu app>/backend.log`), đóng app thì tắt (`Services/BackendLauncher.cs`). Backend chạy sẵn / máy chủ ở máy khác: không đụng tới. Tắt: `VISIONAPP_BACKEND_AUTOSTART=0`; thư mục backend: `VISIONAPP_BACKEND_DIR` (mặc định tìm `backend` ở thư mục cha của exe). Biến môi trường của app (vd `VISIONAPP_DATA_DIR`) truyền sang backend.
- **Dữ liệu app:** `%LOCALAPPDATA%\VisionApp` (Flows, Tools/*.vpp, devices.json, counters.json).
  - Biến môi trường: `VISIONAPP_APPDATA` (thư mục khác), `VISIONAPP_DEVICES`, `VISIONAPP_SERVER`.
- **Không động vào dữ liệu thật của người dùng khi test:**
  - Backend thử chạy cổng **8765**: `VISIONAPP_DATA_DIR=<scratch>\bedata`, `.venv\Scripts\python.exe -m visionapp all --port 8765`, tài khoản `eng` / `123`.
  - App thử: chép build vào thư mục tạm và đặt `VISIONAPP_APPDATA` ra thư mục tạm.
  - `admin` / `123` chỉ dùng cho dev.
- **Thử trigger PLC không cần PLC thật:** `python tools/plc_sim.py --port 1502` (slave Modbus TCP, in mọi lệnh ghi). App: Giao tiếp › Thiết bị › 1 PLC: 127.0.0.1:1502, Lưu; Giao diện vận hành › Chạy liên tục. Modbus Poll (master) kết nối cùng cổng, ghi D100 (địa chỉ 0-based), đọc D101–D117. Hai master không nói chuyện trực tiếp với nhau được, phải qua slave này.
- **Thử giao diện:** script PowerShell UI Automation (Click-At, Drag, chụp màn hình). PLC giả Modbus TCP viết bằng Python (FC3 / FC6 / FC16).
- Thông tin cá nhân của người dùng (email) là riêng tư.

## 6. Kế hoạch đang chờ duyệt

### 6.1 Node theo VisionPro + màn "Kiểm tra thiết bị"
(Người dùng muốn lên plan trước khi làm, chưa duyệt.)

1. ~~Editor VisionPro là nơi cấu hình duy nhất~~ → đã thay bằng panel cài đặt trong app (2026-11-14, xem mục 3).
2. **Tách `.vpp` theo phiên bản:** `Flows/<recipe>/<cam>/draft/tools`, `.../vN/tools`. Kích hoạt thì chép sang; không lưu ảnh vào `.vpp` (trừ ảnh train PatMax); xóa node thì xóa `.vpp`.
3. **Màn "Kiểm tra thiết bị"** (cần quyền Kỹ sư):
   - **Camera:** quét, Live + FPS, chỉnh Exposure/Gain, thử chụp N lần (thời gian, timeout), thử đèn.
   - **PLC:** bảng theo dõi thanh ghi, ghi tay, thử handshake từng bước, nhật ký gói tin, thời gian phản hồi. Chỉ khi không ở AUTO và phải xác nhận.
   - **RFID:** dữ liệu thô hex, quy tắc tách mã, thử đăng nhập.
   - **Máy chủ:** ping, số kết quả chờ gửi.
4. **Chấm trạng thái thật** trên thanh tiêu đề + nhật ký thiết bị ghi theo ngày.
5. **Còn hỏi người dùng:**
   - Bảng thanh ghi PLC ở trạm thật có giống SmartInspection không (D100…), địa chỉ Modbus bắt đầu từ 0 hay 1?
   - Định dạng khung dữ liệu và baud của đầu đọc RFID.

### 6.2 Thay dần VisionPro bằng OpenCV
Bản đầy đủ: `C:\Users\hnguy\.claude\plans\shiny-cuddling-pillow.md`. Người dùng đã **từ chối gọi ExitPlanMode**, nên coi là **chưa duyệt**; cần hỏi lại trước khi làm.

- **Nguyên tắc:** sản xuất chạy VisionPro cho tới khi từng tool OpenCV đạt chuẩn trên golden set ảnh thật.
- **Các bước:**
  - **Bước 0:** lõi ảnh trung lập `VisionApp.Imaging` (OpenCvSharp4, `VImage` bọc `Mat`); MVS trả `VImage`.
  - **Bước 1:** chọn backend theo trạm / theo loại tool; cấu hình tool OpenCV lưu trong flow JSON; công cụ chuyển `.vpp` sang JSON.
  - **Bước 2:** editor tool WPF bố cục giống VisionPro (Settings / Region / Graphics / Results, vẽ ROI).
  - **Bước 3:** thay theo đợt:
    - A: lọc, chuyển màu, Blob, Histogram, Fixture, ảnh / camera
    - B: Caliper subpixel, Tìm đường thẳng/tròn
    - C: Đọc mã (ZXing), OCR
    - D: PatMax (shape matching, DLL C++) — rủi ro cao nhất
    - E: AI phát hiện bất thường (ONNX)
  - ToolBlock `.vpp` không thay được, phải dựng lại thành flow.
- **Kiểm chứng:** mở rộng `FlowComparer` để đối chiếu hai backend (khớp OK/NG, sai lệch px, thời gian), cộng unit test bằng ảnh tổng hợp.
- **Cần từ người dùng:** golden set ảnh có nhãn OK/NG cho từng camera; danh sách tool thực sự dùng trong sản xuất.

### 6.3 Tham khảo đã đánh giá
- Tài liệu "Cognex VisionPro: danh sách tool và cách thay thế bằng OpenCV" (claude.ai/artifact/8Xo9vTCBK1nif6UUxhV8hs).
- Đánh giá: đáng tin để làm bản đồ tổng quan (tên hàm, thư viện đúng). Nhưng tài liệu viết cho VisionPro 9.5 / 9.8, không có số đo, ví dụ bằng Python. Các tool khó (PatMax, Caliper subpixel, OCV) là phần quyết định chất lượng.
