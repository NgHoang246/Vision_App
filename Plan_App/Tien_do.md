# Tiến độ — phần còn thiếu của Vision App

Lập 2026-11-15 sau khi xong kế hoạch A–G (nối engine vào giao diện VisionMaster). Cập nhật ô đánh dấu khi làm xong từng việc.
Chi tiết trạng thái dự án: [Handoff.md](Handoff.md).

Ký hiệu: `[x]` xong · `[~]` đang làm / xong một phần · `[ ]` chưa làm.

## 1. Chưa thử với thiết bị thật (rủi ro lớn nhất)

- [ ] Camera MVS thật (máy dev chưa cài MVS runtime): chụp, phơi sáng, timeout, bật đèn theo line.
- [ ] PLC thật: xác nhận bảng thanh ghi D100… của trạm, địa chỉ đếm từ 0 hay 1.
- [ ] Đầu đọc RFID thật: định dạng khung dữ liệu, baud.
- [ ] Claude thật (backend đang chạy chế độ mock vì chưa có API key).
- [ ] Module "Gửi PLC" (plcwrite) chạy trên app (mới có test đơn vị).

## 2. Tool còn giả lập

Lúc lập danh sách: 33 / 86 tool chạy thật. Nguyên tắc: ưu tiên tool của VisionPro; thiếu thì bổ sung bằng OpenCV.

- [x] 2026-11-17: **86 / 86 module có engine thật** (đợt 1: 25 module trong app; đợt 2: 20 module VisionPro + 4 module OpenCV DNN + 3 module thiết bị). Còn phải thử với thiết bị / mô hình thật: Học sâu cần file .onnx của người dùng; Nguồn sáng cần bộ điều khiển đèn; IO camera cần camera MVS.
Bảng chi tiết từng tool ở mục "Tool" cuối file.

## 3. Cửa sổ còn là bản demo

So với hướng dẫn DobotVisionStudio V4.1.2 (cùng gốc VisionMaster 4.1, `E:\ProjectVision\Soft\DobotVisionStudio_User_Guide_en_V4.1.2_220608.pdf`) — 2026-11-17 người dùng chọn làm cả 4 nhóm: A cửa sổ còn giả, B chức năng thiếu, C giao tiếp đầy đủ, D tool thiếu.

- [x] Cài đặt hệ thống (A): chạy cùng Windows (khóa Run, `--autostart`, trễ khởi động), mở thẳng Vận hành, giải pháp nạp khi mở, chạy sản xuất sau khởi động, hỏi lưu khi thoát, tự lưu N phút. Phân quyền = vai trò tài khoản máy chủ (không có mật khẩu riêng trong app). Chiến lược chạy: tuần tự (VisionPro).
- [x] Đèn (bộ điều khiển) (A): thêm / đổi tên / xóa, COM (baud, bit dữ liệu, chẵn lẻ, bit dừng), mẫu lệnh, bật + độ sáng từng kênh, nút Gửi; lưu trong devices.json.
- [x] Script toàn cục (A): biên dịch C# 5 thật, Init() một lần, Process() sau mỗi lần chạy / trigger sản xuất; Get/Set biến toàn cục (cả tên hàm SDK VisionMaster), Log; lưu `global_script.cs` theo recipe.
- [x] Biến toàn cục (A): nhập / xuất CSV, đổi thứ tự.
- [~] Vận hành: [x] "Xuất chương trình" (B: thư mục chạy độc lập app\ + data\ portable + <tên>.cmd, mở thẳng Vận hành với giải pháp đã xuất); [ ] "Chỉnh sửa bố cục".
- [x] Hộp tham số (B): "Vùng loại trừ" (đa giác ≤ 32 đỉnh vẽ trên khung ảnh → mặt nạ VisionPro cho Khớp mẫu, Blob, Tìm hình chữ nhật / tứ giác / đỉnh, Histogram; tọa độ pixel, không bám Fixture), "Nạp / Xuất mô hình" PatMax (.vpp).
- [x] Menu Công cụ (B): Hướng dẫn hiệu chuẩn (tĩnh / động / ánh xạ → tạo luồng dựng sẵn), Hàng đợi dữ liệu (tên, kiểu, số dòng; Gửi dữ liệu đưa vào, module mới Nhận dữ liệu lấy ra).
- [x] Module Vòng lặp (B): engine chạy lại các module phía sau với i = đầu…cuối theo bước, "Dừng khi NG"; chưa hỗ trợ vòng lặp lồng nhau.
- [x] Gửi dữ liệu (B): đích TCP / thiết bị giao tiếp / hàng đợi / biến toàn cục.
- [x] Giao tiếp (C): thiết bị TCP Client / TCP Server / UDP / Serial (tự kết nối lại, ký tự kết thúc, tải dữ liệu lên, gửi thử), sự kiện nhận (tách theo dấu phân cách, so độ dài, trường → biến toàn cục), sự kiện gửi (ghép biến / hằng), heartbeat chuỗi (một / hai giá trị luân phiên), phản hồi (nạp giải pháp, luồng bận / rảnh, camera có / mất), "SetGlobalValue: a=1; b=2".
- [x] Trigger toàn cục (C): trigger sự kiện và trigger chuỗi (khớp hoàn toàn / một phần / bất kỳ) → chạy luồng, chạy tất cả, chạy module, chuyển giải pháp, gửi sự kiện. Đã thử đầu-cuối bằng client TCP.
- [ ] Giao tiếp chưa làm: PLC hãng khác (Mitsubishi MC, Keyence, Omron, Panasonic, Inovance, EtherNet/IP), sự kiện nhận dạng byte / script, trigger "thực hiện hành động module".
- [x] Tool theo sách (D, 16 module): Bộ đệm ảnh; Tìm phân giác, Tìm đường giữa, Tính đường song song, Tìm đường vuông góc; Đo điểm–tròn, Đếm pixel; Căn chỉnh tập điểm, Căn chỉnh đường thẳng; Tăng cường ảnh, Biến đổi hình học, Sao chép và tô, Trung bình khung, Giãn vòng; So sánh chuỗi, Tập điểm.
- [ ] Tool theo sách chưa làm: Khớp ảnh xám, Tìm cặp đường song song, Tìm nhóm đường, Phân tích nhãn Blob, Trích đường đi; Hiệu chuẩn N ảnh / ánh xạ nhiều camera; Hiệu chỉnh méo ảnh, Hiệu chỉnh ảnh, Ghép nối ảnh, Hợp nhất nhiều ảnh, Biến đổi affine; Định vị / nhận dạng ký tự học sâu, Truy xuất ảnh, Phân vùng đối tượng học sâu; lỗi cung / đường cặp, nhóm cạnh, mô hình cạnh; tool robot Dobot (không áp dụng).

## 4. Hạn chế trong phần đã làm

- [x] ROI chữ nhật xoay được trên khung ảnh (tay nắm tròn phía trên, Shift bước 15°) (B).
- [ ] Hoàn tác (Ctrl+Z) không gồm thay đổi bên trong tool.
- [ ] Thay đổi chỉ nằm trong tool không làm tab hiện dấu `*`.
- [ ] Bộ đếm sản xuất và trạng thái Khóa không lưu qua lần mở app sau.
- [ ] Luồng dùng "Ảnh cục bộ" không chạy trong sản xuất (không gắn camera).
- [ ] "Áp dụng khi đổi ca" chỉ có hiệu lực khi dừng rồi chạy lại sản xuất; chưa có nút đổi ca.
- [ ] Xóa module chưa chắc xóa hết file cấu hình tool cũ (lỗi #3 trong Handoff).
- [ ] Chưa thử: bấm đúp ảnh đổi kết quả trong cửa sổ So sánh; chọn thư mục ảnh khi So sánh luồng dùng camera.

## 5. Kế hoạch chưa được duyệt

- [ ] Màn "Kiểm tra thiết bị" (Handoff mục 6.1): bảng theo dõi thanh ghi PLC trực tiếp, ghi tay, thử chụp N lần, dữ liệu thô RFID.
- [ ] Thay dần VisionPro bằng OpenCV (Handoff mục 6.2).

## 6. Quản lý mã nguồn

- [x] Gộp nhánh `vm-engine` về `main` (2026-11-15, fast-forward; làm tiếp trên nhánh `tool-that`).
- [ ] Tạo remote để sao lưu ngoài máy này — **cần người dùng**: chưa có tài khoản / URL remote (máy không có `gh`, không có khóa SSH).
- [ ] Thư mục `.CLAUDE` người dùng chuyển ra gốc: chưa commit (thay đổi của người dùng).

## Thứ tự đề xuất

1. Gộp `vm-engine` về `main`, tạo remote.
2. Thử camera MVS và PLC thật.
3. Nối thật các tool còn giả lập.
4. Cài đặt hệ thống có tác dụng thật (tự nạp giải pháp, mở thẳng màn Vận hành).
5. Lưu bộ đếm sản xuất, nút đổi ca.

## Tool — trạng thái từng module

Cột "Engine": VP = tool VisionPro · CV = OpenCV · App = tính trong app (không cần thư viện ảnh) · — = chưa có.

| Nhóm | Module (khóa) | Engine | Trạng thái |
|---|---|---|---|
| Thu nhận ảnh | Nguồn ảnh (camera) | VP / App | [x] |
| | Xuất ảnh (imgout) | App | [x] |
| | Thu nhiều ảnh (multi) | App (chụp N ảnh từ camera) | [x]|
| | Nguồn sáng (light) | App (lệnh COM tới bộ điều khiển đèn) | [x]|
| Định vị | Khớp nhanh, Khớp chính xác cao, Tìm vòng tròn, Tìm đường thẳng, Blob, Caliper, Tìm cạnh, Hiệu chỉnh vị trí | VP | [x] |
| | Định vị Mark (mark) | VP (khớp mẫu) | [x]|
| | Tìm hình chữ nhật (rect) | VP Blob | [x]|
| | Tìm đỉnh (peak) | VP Blob | [x]|
| | Giao điểm cạnh (edgex) | App | [x]|
| | Tìm tứ giác (quad) | VP Blob | [x]|
| | Tìm nhiều đường (multiline) | VP MultiLineFinder | [x]|
| Đo lường | C2C, đường–tròn, đường–đường, đường kính, cường độ, histogram | VP / App | [x] |
| | Khoảng cách cạnh (edgedist) | VP (Caliper cặp cạnh) | [x]|
| Tạo hình học | Khớp đường tròn (circlefit) | App | [x]|
| | Khớp đường thẳng (linefit) | App | [x]|
| | Tạo hình học (geogen) | App | [x]|
| Nhận dạng | Mã vạch, mã 2D, OCR | VP | [x] |
| | OCR học sâu (dlocr) | VP (OCRMax) | [x]|
| | Đọc mã học sâu (dlcode) | VP (CogID) | [x]|
| Học sâu | Phân vùng ảnh (dlseg) | CV DNN (ONNX) | [x]|
| | Phát hiện đối tượng (dldet) | CV DNN (YOLO ONNX) | [x]|
| | Phân loại ảnh (dlcls) | CV DNN (ONNX) | [x]|
| | Phát hiện bất thường (dlanom) | CV DNN (ONNX) | [x]|
| Hiệu chuẩn | Bàn cờ (calboard) | VP CalibCheckerboard | [x]|
| | N điểm (caln) | App | [x]|
| | Méo (distort) | VP CalibCheckerboard (méo) | [x]|
| | Ánh xạ camera (cammap) | App | [x]|
| | Nạp hiệu chuẩn (loadcal) | App | [x]|
| Tính toán | Tính toán biến, Đọc biến toàn cục | App | [x] |
| | Căn chỉnh 1 điểm (align) | App | [x]|
| | Tính tâm xoay (rotc) | App | [x]|
| | Chuyển đổi hiệu chuẩn (coord) | App | [x]|
| | Chuyển đổi tỷ lệ (scale) | App | [x]|
| Xử lý ảnh | Lọc ảnh | VP | [x] |
| | Ghép ảnh (combine) | VP (ảnh xám) | [x]|
| | Hình thái học (morph) | VP IPOneImage | [x]|
| | Nhị phân hóa (binary) | VP IPOneImage | [x]|
| | Phép toán ảnh (compute) | VP IPTwoImage | [x]|
| | Đánh giá độ nét (clarity) | VP ImageSharpness | [x]|
| | Hiệu chỉnh bóng (shade) | VP HighPass | [x]|
| | Chuẩn hóa ảnh (normalize) | VP Equalize | [x]|
| Xử lý màu | Chuyển đổi màu | VP | [x] |
| | Trích xuất màu (colorext) | VP ColorExtractor | [x]|
| | Đo màu (colormeas) | VP Histogram màu | [x]|
| | Nhận dạng màu (color) | VP ColorMatch | [x]|
| Phát hiện lỗi | Kiểm tra ký tự OCV (ocv) | VP OCVMax | [x]|
| | Lỗi cạnh cung (arcdef) | VP FindCircle | [x]|
| | Lỗi cạnh thẳng (linedef) | VP FindLine | [x]|
| | Tương phản lỗi (defcontrast) | VP PatInspect | [x]|
| Logic | Điều kiện, Rẽ nhánh, Rẽ nhánh chuỗi, Giới hạn, Kết quả, Nhật ký, Job VisionPro | App / VP | [x] |
| | Logic (logicop) | App | [x]|
| | Định dạng chuỗi (format) | App | [x]|
| | Script (script) | App | [x]|
| | Nhóm (group) | App | [x]|
| | Đo thời gian (timer) | App | [x]|
| | Tập dữ liệu (dataset) | App | [x]|
| | Lưu văn bản (savetext) | App | [x]|
| | Vòng lặp (loop) | App (engine lặp thân vòng) | [x] |
| Giao tiếp | Gửi PLC, Lưu ảnh, Gửi máy chủ | App | [x] |
| | Gửi dữ liệu (send) | App (TCP / thiết bị / hàng đợi / biến) | [x]|
| | Nhận dữ liệu (recv) | App (hàng đợi / biến / thiết bị) | [x]|
| | IO camera (camio) | App → MVS line output | [x]|
| | Phân tích giao thức (parse) | App | [x]|
| | Đóng gói giao thức (assemble) | App | [x]|
