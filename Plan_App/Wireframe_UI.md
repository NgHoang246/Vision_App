# Wireframe giao diện Vision App (bước 2)

Cập nhật: 2026-11-13 · Thuộc mục 10.9 – Bước 2 trong file `Plan`

Wireframe đen trắng, chỉ thể hiện bố cục, nội dung và thao tác; màu sắc và kiểu chữ theo mục 10.6. Kích thước tham chiếu 1920×1080, bố cục co giãn theo cửa sổ (tối thiểu 1366×768).

Ràng buộc đã chốt: VisionPro 9.0 · tối đa 4 camera/trạm, mỗi camera một trigger riêng · PLC chỉ qua Ethernet, không có ID sản phẩm · RFID qua cổng COM · chuột + bàn phím · VI/EN.

Ký hiệu: `[Nút]` · `●` đèn bật · `○` đèn tắt · `▾` danh sách chọn · `☐/☑` ô chọn · `▓▓` vùng ảnh · `⚠` cảnh báo.

---

## 0. Khung chung (Shell)

Mọi màn đều nằm trong khung này. Chỉ vùng nội dung thay đổi.

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ VISION APP │ Trạm: LINE1-ST2 │ Recipe: ABC-01 v3 ▾ │ ▶ RUN │ PLC● Server● Claude● RFID● │ 👤 Nguyễn A (Kỹ sư) ▾ │ VI │
├──────┬─────────────────────────────────────────────────────────────────────────────────────────┤
│  ▶   │                                                                                         │
│ Run  │                                                                                         │
│──────│                                                                                         │
│  ⚙   │                                                                                         │
│Setup │                              VÙNG NỘI DUNG                                              │
│──────│                                                                                         │
│  ✔ 3 │                                                                                         │
│Duyệt │                                                                                         │
│──────│                                                                                         │
│  🕘  │                                                                                         │
│Lịch sử│                                                                                        │
│──────│                                                                                         │
│  📊  │                                                                                         │
│TKê   │                                                                                         │
│──────│                                                                                         │
│  ⚒   │                                                                                         │
│Hệ thống│                                                                                       │
├──────┴─────────────────────────────────────────────────────────────────────────────────────────┤
│ ⚠ 10:41:02 CAM4: trigger bỏ lỡ (2 lần trong 1 phút)                          [Xem tất cả (5)] │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
```

| Vùng | Nội dung | Thao tác |
| --- | --- | --- |
| Thanh trạng thái | Tên trạm; recipe đang chạy (bấm để đổi, chỉ khi Stop); chế độ RUN/STOP/SETUP; đèn PLC (Ethernet), Server Python, Claude, đầu đọc RFID; người dùng và vai trò; ngôn ngữ | Bấm vào đèn → popup chi tiết (thời điểm mất kết nối, lỗi gần nhất). Menu người dùng: Đổi người dùng, Đăng xuất, Đổi mật khẩu |
| Thanh điều hướng | Run, Setup, Duyệt (kèm số ca chờ), Lịch sử, Thống kê, Hệ thống | Mục không đủ quyền bị ẩn. Phím tắt `Ctrl+1`…`Ctrl+6` |
| Thanh thông báo | Thông báo mới nhất | Bấm → danh sách thông báo; cảnh báo vàng/đỏ cần bấm "Đã biết" |

Thanh điều hướng thu gọn thành chỉ còn icon khi cửa sổ hẹp hơn 1600 px.

---

## S1. Đăng nhập

```
┌──────────────────────────────────────────────────────────────┐
│                                                              │
│                         VISION APP                           │
│                    Trạm LINE1-ST2                            │
│                                                              │
│                    ┌──────────────────┐                      │
│                    │   ▭▭▭  ))) RFID  │                      │
│                    └──────────────────┘                      │
│                 QUẸT THẺ ĐỂ ĐĂNG NHẬP                         │
│                                                              │
│                 Dùng mật khẩu ▸                              │
│                                                              │
│  RFID ● sẵn sàng (COM5)                         [VI] [EN]    │
└──────────────────────────────────────────────────────────────┘
```

Khi bấm "Dùng mật khẩu ▸":

```
│                 Tên đăng nhập [_______________]              │
│                 Mật khẩu      [_______________]              │
│                 [ Đăng nhập ]   ◂ Quay lại quẹt thẻ           │
```

| Trạng thái | Hiển thị |
| --- | --- |
| Thẻ hợp lệ | Vào thẳng màn Run (hoặc màn trước đó), thông báo "Xin chào, Nguyễn A" ở thanh dưới |
| Thẻ chưa được gán | "Thẻ chưa đăng ký. Liên hệ quản trị." — giữ ở màn đăng nhập |
| Mất đầu đọc RFID | Đèn RFID đỏ "Không tìm thấy đầu đọc (COM5)"; tự mở phần mật khẩu |
| Mất server | Vẫn đăng nhập bằng cache cục bộ; thanh dưới báo "Đăng nhập ngoại tuyến" |

Ghi chú: đây không phải màn khóa toàn app. Khi chưa ai đăng nhập, app vẫn chạy kiểm tra ở quyền Operator; màn đăng nhập mở dưới dạng hộp thoại khi bấm vào ô người dùng hoặc khi cần quyền cao hơn.

---

## S2. Run — sản xuất

### S2-a. 4 camera (lưới 2×2)

```
┌──────┬────────────────────────────────────────────┬────────────────────────────────────────────┬──────────────────┐
│ Nav  │ CAM1 Mặt trên   Cam● Trig●   ┌──────────┐  │ CAM2 Mặt dưới   Cam● Trig○   ┌──────────┐  │ TỔNG HỢP CA      │
│      │                              │    OK    │  │                              │    OK    │  │ Ca 2 · 06:00–14:00│
│      │                              └──────────┘  │                              └──────────┘  │                  │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ Cam  Tổng   NG % │
│      │ ▓▓▓▓▓▓▓▓▓  ảnh + ROI + đồ họa  ▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓  ảnh + ROI + đồ họa  ▓▓▓▓▓▓▓▓▓  │ CAM1 3 120  1.1  │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ CAM2 3 118  0.6  │
│      │ #3120 · 38 ms · NG ca 1.1% · Bỏ lỡ 0       │ #3118 · 41 ms · NG ca 0.6% · Bỏ lỡ 0       │ CAM3 3 121  2.3 ⚠│
│      ├────────────────────────────────────────────┼────────────────────────────────────────────┤ CAM4 3 119  1.0  │
│      │ CAM3 Cạnh trái  Cam● Trig○   ┌──────────┐  │ CAM4 Cạnh phải  Cam● Trig○   ┌──────────┐  │──────────────────│
│      │                              │    NG    │  │                              │    OK    │  │ Chờ duyệt   3    │
│      │                              └──────────┘  │                              └──────────┘  │ [Mở hàng đợi]    │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │──────────────────│
│      │ ▓▓▓▓▓▓▓▓  ảnh + khung lỗi đỏ  ▓▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓  ảnh + ROI + đồ họa  ▓▓▓▓▓▓▓▓▓  │ Kênh   Bật       │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ CAM1   ☑         │
│      │ #3121 · 45 ms · Xước 2.4 mm · Bỏ lỡ 0      │ #3119 · 39 ms · NG ca 1.0% · Bỏ lỡ 2 ⚠     │ CAM2   ☑         │
│      ├────────────────────────────────────────────┴────────────────────────────────────────────┤ CAM3   ☑         │
│      │ Gần nhất: CAM1 [OK][OK][OK][OK]  CAM2 [OK][OK][OK][OK]  CAM3 [OK][NG][OK][NG]  CAM4 [..] │ CAM4   ☑         │
│      │                                                                                         │                  │
│      │                                                                                         │ [▶ START] [■ STOP]│
└──────┴─────────────────────────────────────────────────────────────────────────────────────────┴──────────────────┘
```

### S2-b. Phóng to một camera (`F3` hoặc bấm đúp CAM3)

```
┌──────┬──────────────────────────────────────────────────────────────────────────────┬──────────────────┐
│ Nav  │ CAM3 Cạnh trái   Cam● Trig○                     ┌──────────────┐  [⊞ Lưới Esc] │ CHI TIẾT #3121   │
│      │                                                 │      NG      │               │ Thời gian 10:41:07│
│      │                                                 └──────────────┘               │ Xử lý     45 ms  │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │──────────────────│
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ Tool       Kết quả│
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  ảnh lớn, zoom/pan  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ PatMax     ✔ 0.94│
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ Caliper W  ✔ 12.02│
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ Blob xước  ✘ 2.4 │
│      │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │   (ngưỡng ≤ 1.0) │
│      │ Lớp hiển thị: ☑ ROI  ☑ Lỗi  ☑ Số đo  ☐ Lưới    Zoom 100% [Vừa khung]            │──────────────────│
│      ├──────────────────────────────────────────────────────────────────────────────┤ Gửi Claude: Có   │
│      │ CAM3 [OK][OK][NG][OK][OK][OK][OK][NG][OK][OK][OK][OK][OK][OK][OK][NG] ◂ ▸     │ (gần ngưỡng)     │
└──────┴──────────────────────────────────────────────────────────────────────────────┴──────────────────┘
```

### S2-c. Các trạng thái của một ô camera

```
┌───────────────────────────┐ ┌───────────────────────────┐ ┌───────────────────────────┐ ┌───────────────────────────┐
│ CAM2  Cam● Trig○  [ OK ]  │ │ CAM2  Cam● Trig○ [UNSURE] │ │ CAM2  Cam✕ Trig○ [ LỖI ]  │ │ CAM2  Cam● Trig○ [ TẮT ]  │
│                           │ │                           │ │  Mất kết nối camera       │ │                           │
│   ảnh live                │ │   ảnh + vùng nghi ngờ     │ │  từ 10:39:55 (1m12s)      │ │   Kênh đang tắt           │
│                           │ │   → đã gửi Claude          │ │  Kiểm tra cáp/nguồn cam   │ │   [Bật kênh]              │
│ #3118 · 41 ms             │ │ #3118 · 41 ms             │ │  [Thử kết nối lại]        │ │                           │
└───────────────────────────┘ └───────────────────────────┘ └───────────────────────────┘ └───────────────────────────┘
       Bình thường                 Không chắc chắn                  Lỗi (đỏ/xám)                    Tắt (xám)
```

Thêm một trạng thái "XEM LẠI": khi bấm một ô ảnh cũ trong dải "Gần nhất", ô camera hiện viền vàng và chữ "Đang xem #3110 — [Quay lại live]". Kiểm tra vẫn chạy, chỉ màn hình tạm dừng cập nhật ô đó.

### S2-d. Mất kết nối PLC (Ethernet)

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ ✕ MẤT KẾT NỐI PLC (Ethernet 192.168.1.10:5000) từ 10:42:03 — đang thử lại (lần 4)       │
│   Toàn bộ kênh đã dừng. Kiểm tra cáp mạng và PLC.        [Xem hướng dẫn] [Thử ngay]      │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```

Dải đỏ phủ ngang đầu vùng nội dung; mọi ô camera chuyển LỖI; nút START bị khóa. Khi kết nối lại, dải chuyển xanh "Đã kết nối lại" trong 5 giây, người dùng phải bấm START lại.

### S2 — thao tác và phím tắt

| Thao tác | Chuột | Phím |
| --- | --- | --- |
| Start / Stop toàn trạm | Nút bên phải (Stop hỏi xác nhận) | `F5` / `Shift+F5` |
| Bật/tắt từng kênh | Ô chọn trong panel tổng hợp (chỉ khi Stop hoặc quyền Kỹ sư) | — |
| Phóng to camera / về lưới | Bấm đúp ô camera / nút "Lưới" | `F1`–`F4` / `Esc` |
| Zoom, kéo ảnh | Con lăn, kéo chuột giữa | `Ctrl +` / `Ctrl -` / `Ctrl 0` |
| Xem lại ảnh cũ | Bấm ô trong dải "Gần nhất" | `←` `→` khi đang phóng to |
| Tạm dừng cập nhật màn hình | — | `Space` |
| Menu ảnh | Chuột phải: Lưu ảnh, Copy, Mở trong Lịch sử, Bật/tắt lớp hiển thị | — |

Bố cục khi số camera ít hơn: 1 camera → 1 ô lớn; 2 camera → 2 ô cạnh nhau; 3 camera → lưới 2×2, ô thứ 4 để trống ghi "Không dùng".

---

## S4. Setup — Flow editor (dựng luồng tool bằng node)

> **Đã chốt (2026-11-13)** theo demo `Demo/flow-editor.html`. Demo bổ sung so với wireframe dưới đây: thả dây ra nền để mở danh sách tool hợp kiểu và tự nối; kéo dây ra khỏi cổng vào để gỡ; panel "Kiểm tra trước khi kích hoạt" hiện khi không chọn node; giao diện sáng/tối. Danh sách hành vi bắt buộc: `Plan.md` mục 10.12.

Kỹ sư kéo tool từ thư viện vào canvas, nối các node bằng dây để tạo luồng xử lý cho từng camera. Mỗi node bên dưới là một tool VisionPro (PatMax, Blob, Caliper…) hoặc node logic của app. Cách làm tương tự các phần mềm dạng flow như VisionMaster, nhưng giao diện là thiết kế riêng.

### S4-a. Màn chính

```
┌──────┬──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────┐
│ Nav  │ SETUP › Flow   Recipe ABC-01   Bản [v4 nháp ▾]    Flow: [CAM1] [CAM2] [■CAM3] [CAM4]                                  │
│      │ [▶ Chạy 1 lần F5] [⟳ Liên tục] [⏭ Từng bước F10] [■ Dừng] │ [↶] [↷] │ [Lưu nháp] [So sánh] [Kích hoạt…] │ 90% [Vừa] [Sắp xếp]│
│      ├─────────────────┬────────────────────────────────────────────────────────────┬─────────────────────────────────────┤
│      │ THƯ VIỆN TOOL   │ CANVAS                                                     │ ẢNH                    [Output ▾]   │
│      │ [🔍 Tìm tool…  ] │                                                            │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │
│      │                 │   ┌─────────┐   ┌─────────┐   ┌─────────┐                  │ ▓▓  ảnh tại output của node    ▓▓ │
│      │ ▾ Nguồn ảnh     │   │📷 Ảnh   │──▶│◎ Định vị│──▶│⌖Fixture │──┬──▶┌─────────┐ │ ▓▓  đang chọn + đồ họa         ▓▓ │
│      │   Camera        │   │ CAM3    │   │ PatMax  │   │         │  │   │⟷Caliper │ │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │
│      │   Thư mục ảnh   │   │✔ 11 ms  │   │✔ 8 ms   │   │✔ 1 ms   │  │   │✔ 3 ms   │─┐│─────────────────────────────────────│
│      │ ▾ Xử lý ảnh     │   └─────────┘   └────┬────┘   └─────────┘  │   └─────────┘ ││ THAM SỐ: Tìm xước (Blob)            │
│      │ ▾ Định vị       │                    │ không tìm thấy        └──▶┌─────────┐ ││ [Cơ bản] [ROI] [Kết quả] [Nâng cao] │
│      │   PatMax  ◀kéo  │                    ▼                           │▣ Tìm    │ ││ Ảnh vào   🔗 Fixture.Ảnh            │
│      │   Fixture       │               ┌─────────┐                      │  xước   │ ││ Ngưỡng    [ 40 ] 🔗                 │
│      │   Tìm cạnh      │               │■ Kết quả│                      │✘ 6 ms   │ ││ Cực tính  [Tối trên nền sáng ▾]     │
│      │ ▾ Đo lường      │               │ NG: Ko  │                      └────┬────┘ ││ Diện tích [ 20 ] – [ 99999 ] px     │
│      │ ▾ Phát hiện     │               │ thấy CT │               ┌───────────▼───▼┐ ││ ROI       🔗 Fixture.Vùng gờ trái   │
│      │ ▾ Nhận dạng     │               └─────────┘               │◆ Điều kiện     │ ││                                     │
│      │ ▾ Logic         │                                         │ rộng∈[11.9;12.1]│ ││ [Mở editor VisionPro đầy đủ…]       │
│      │ ▾ Kết quả & I/O │                                         │ VÀ số blob = 0 │ │├─────────────────────────────────────┤
│      │ ▾ Tương thích   │                                         │✘ 0 ms          │ ││ OUTPUT                              │
│      │                 │                                         └──┬──────────┬──┘ ││ Số blob     2                       │
│      │                 │                                     đúng ▼      sai ▼    ││ Diện tích max 412 px               │
│      │                 │                               ┌─────────┐  ┌─────────┐    ││ Kết quả     ✘ (yêu cầu = 0)         │
│      │                 │                               │■ Kết quả│  │■ Kết quả│    ││                                     │
│      │                 │                               │   OK    │  │   NG    │    ││                                     │
│      │                 │                               └─────────┘  └─────────┘    ││                                     │
│      ├─────────────────┴────────────────────────────────────────────────────────────┴─────────────────────────────────────┤
│      │ [Kết quả] [Thời gian] [Biến] [Log]       Ảnh thử: ◉ Thư mục D:\Images\CAM3  ○ Golden set GS-ABC01 v2  ○ Camera     │
│      │ Node          Trạng thái  Thời gian  Output chính                     Ảnh 12/480 [◂][▸]  Tổng: ✘ NG · 29 ms       │
│      │ Ảnh CAM3      ✔           11 ms      2448×2048                                                                     │
│      │ Định vị       ✔            8 ms      Score 0.94, (812.3; 640.1; 0.8°)                                             │
│      │ Tìm xước      ✘            6 ms      2 blob, max 412 px                                                           │
└──────┴──────────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

| Vùng | Chức năng |
| --- | --- |
| Thanh công cụ | Chạy 1 lần trên ảnh thử, chạy liên tục qua thư mục, chạy từng bước (từng node), dừng; undo/redo; lưu nháp, so sánh, kích hoạt; zoom canvas, "Vừa" (fit), "Sắp xếp" (tự xếp node trái → phải) |
| Tab Flow | Mỗi camera một flow trong cùng recipe; tab có dấu `■` là tab đang sửa, có dấu `*` nếu chưa lưu |
| Thư viện tool | Cây tool theo nhóm + ô tìm kiếm; kéo vào canvas hoặc bấm đúp để thêm vào sau node đang chọn |
| Canvas | Node và dây nối; màu viền node theo trạng thái lần chạy gần nhất (✔ xanh, ✘ đỏ, chưa chạy xám, lỗi cam) |
| Panel ảnh | Ảnh tại output của node đang chọn, kèm đồ họa của node đó; chọn output khác bằng `[Output ▾]` |
| Panel tham số | Tham số của node đang chọn; mỗi tham số nhập tay hoặc liên kết `🔗` tới output của node trước / biến toàn cục |
| Panel dưới | Bảng kết quả từng node, thời gian, biến, log; chọn nguồn ảnh thử và duyệt ảnh |

### S4-b. Cấu tạo một node

```
                 ┌───────────────────────────────────┐
   Ảnh vào  ●────┤ ◎  Định vị chi tiết        ✔ 8 ms │────●  Pose (vị trí + góc)
   ROI      ○────┤    PatMax                         │────●  Score
                 │    Score 0.94                     │────●  Tìm thấy (Bool)
                 └───────────────┬───────────────────┘
                                 ●  Nhánh "không tìm thấy"
```

- Đầu vào bên trái, đầu ra bên phải; `●` cổng bắt buộc/đã nối, `○` cổng tùy chọn.
- Dòng 1: icon nhóm, tên do người dùng đặt (bấm `F2` để đổi), trạng thái và thời gian chạy.
- Dòng 2: loại tool; dòng 3: 1 giá trị kết quả chính (chọn được).
- Node có thể thu gọn thành 1 dòng; bấm đúp mở tab Tham số; chuột phải: Chạy đến đây, Đặt breakpoint, Tắt node, Nhân bản, Xóa, Đổi tên, Đưa vào nhóm.

Kiểu dữ liệu của cổng (màu dây theo kiểu; chỉ nối được cổng cùng kiểu, sai kiểu thì dây đỏ và không nhận):

| Kiểu | Ví dụ | Màu dây |
| --- | --- | --- |
| Ảnh | Ảnh camera, ảnh sau lọc | Xanh dương |
| Pose / hệ tọa độ | Output PatMax, Fixture | Tím |
| Vùng (ROI) | Hình chữ nhật, vòng tròn, polygon | Cam |
| Số | Score, độ rộng, diện tích | Xanh lá |
| Bool | Tìm thấy, Đạt | Vàng |
| Chuỗi | Mã vạch, OCR | Xám |
| Danh sách | Danh sách blob, danh sách điểm | Viền nét đứt theo màu kiểu phần tử |

### S4-c. Liên kết tham số (🔗)

Bấm `🔗` cạnh một tham số mở hộp chọn nguồn; chỉ liệt kê output **cùng kiểu** từ các node đứng trước:

```
┌──────────────────────────────────────────────┐
│ LIÊN KẾT "Ngưỡng" (kiểu Số)            [✕]   │
│ [🔍 Tìm…                    ]               │
│ ◉ Hằng số        [ 40 ]                     │
│ ○ Output node                               │
│    ▾ Ảnh CAM3                               │
│        Độ sáng trung bình         128.4     │
│    ▾ Định vị chi tiết                       │
│        Score                      0.94      │
│ ○ Biến toàn cục                             │
│        NguongXuoc                 40        │
│ ○ Biểu thức   [ =Var.NguongXuoc * 1.1 ]     │
│                          [Hủy]  [Chọn]      │
└──────────────────────────────────────────────┘
```

Dây nối trên canvas dùng cho luồng dữ liệu chính (ảnh, pose); tham số phụ dùng liên kết `🔗` để canvas không bị rối. Node có tham số đang liên kết hiện chấm nhỏ ở góc.

### S4-d. Node logic

```
 Điều kiện (rẽ nhánh)            Vòng lặp (duyệt danh sách)                 Nhóm (sub-flow)
┌──────────────────┐            ┌──────────────────────────────────┐       ┌────────────────────┐
│◆ Điều kiện        │            │↻ Mỗi blob                        │       │▤ Đo 4 cạnh   ✔ 9 ms │
│ A ∈ [11.9;12.1]  │            │ ┌────────┐   ┌────────┐          │       │ (6 node bên trong) │
│ VÀ B = 0         │            │ │Đo dài  │──▶│So sánh │          │       │ [Mở nhóm ⤢]        │
├──────┬───────────┤            │ └────────┘   └────────┘          │       └────────────────────┘
│ đúng │ sai       │            │ Gộp kết quả: [Tất cả đạt ▾]      │
└──▼───┴──▼────────┘            └──────────────────────────────────┘
```

- **Điều kiện:** soạn bằng bảng (cột Nguồn / Phép so sánh / Giá trị, nối VÀ/HOẶC), không bắt buộc gõ biểu thức.
- **Rẽ nhiều nhánh (Switch):** theo giá trị số/chuỗi, ví dụ theo mã vạch đọc được để chọn kiểm tra khác nhau.
- **Vòng lặp:** chạy các node bên trong cho từng phần tử của danh sách; chọn cách gộp: tất cả đạt / ít nhất 1 đạt / đếm số đạt.
- **Nhóm:** gom nhiều node thành 1 node để canvas gọn; lưu nhóm làm "tool tự tạo" dùng lại ở flow khác.
- **Kết quả:** node cuối của mỗi nhánh; đặt OK/NG, loại lỗi, điểm số. Đây là thứ app gửi về PLC, hiển thị ở màn Run và publish sang Python/Claude. Flow phải có ít nhất 1 node Kết quả trên mọi nhánh, nếu không nút Kích hoạt bị khóa.

### S4-e. Gỡ lỗi (debug)

- **Chạy từng bước (`F10`):** node đang chạy viền nhấp nháy; panel ảnh và tham số tự nhảy sang node đó.
- **Breakpoint (`F9`):** chấm đỏ trên node; chạy liên tục sẽ dừng tại đó.
- **Chạy đến đây:** chuột phải trên node, chỉ chạy các node cần thiết phía trước.
- **Xem dữ liệu trên dây:** rê chuột vào dây hiện giá trị (số, pose) hoặc ảnh thu nhỏ.
- **Tắt node:** node mờ đi, bị bỏ qua khi chạy (để thử nhanh); không cho kích hoạt flow có node tắt mà chưa xác nhận.
- **Tab Thời gian:** biểu đồ thanh thời gian mỗi node, đánh dấu node chậm nhất.

### S4-f. Phím tắt canvas

| Thao tác | Chuột | Phím |
| --- | --- | --- |
| Thêm node | Kéo từ thư viện / bấm đúp trong thư viện | `Ctrl+Space` mở ô tìm tool tại vị trí chuột |
| Nối dây | Kéo từ cổng ra sang cổng vào | — |
| Xóa dây | Chuột phải trên dây › Xóa / bấm giữa dây | `Delete` khi chọn dây |
| Chọn nhiều | Kéo khung / `Ctrl`+bấm | `Ctrl+A` |
| Copy / dán / nhân bản | — | `Ctrl+C` / `Ctrl+V` / `Ctrl+D` |
| Undo / redo | — | `Ctrl+Z` / `Ctrl+Y` |
| Pan / zoom | Kéo chuột giữa / con lăn | `Ctrl 0` vừa khung |
| Nhóm node | Chuột phải › Đưa vào nhóm | `Ctrl+G` |
| Chạy 1 lần / từng bước / breakpoint | Nút trên thanh công cụ | `F5` / `F10` / `F9` |
| Đổi tên node | Bấm đúp vào tên | `F2` |

### S4-g. Editor VisionPro đầy đủ

Tab "Cơ bản" chỉ hiện các tham số hay dùng. Nút "Mở editor VisionPro đầy đủ…" mở hộp thoại chứa control edit gốc của tool (ví dụ `CogPMAlignEditV2`, `CogBlobEditV2`, `CogCaliperEditV2`) để train pattern, vẽ ROI, chỉnh tham số nâng cao. Đóng hộp thoại thì tham số được ghi lại vào node.

### S4-h. So sánh bản đang chạy và bản nháp

Bấm "So sánh" trên thanh công cụ: chạy cả v3 (đang chạy) và v4 (nháp) trên golden set.

```
┌──────────────────────────────────────────────────────────────────────────────────────┐
│ SO SÁNH TRÊN GOLDEN SET GS-ABC01 v2 (CAM3, 480 ảnh)                    [Xuất CSV] [✕] │
├──────────────────────────────────────────────────────────────────────────────────────┤
│              │ v3 đang chạy │ v4 nháp  │ Thay đổi                                    │
│ Recall NG    │ 96.2 %       │ 98.1 %   │ ▲ +1.9                                      │
│ Báo nhầm     │ 1.8 %        │ 2.6 %    │ ▲ +0.8  ⚠ vượt mục tiêu 2 %                 │
│ Thời gian TB │ 41 ms        │ 44 ms    │ ▲ +3                                        │
├──────────────────────────────────────────────────────────────────────────────────────┤
│ 14 ảnh đổi kết quả   Lọc: [Tất cả ▾]                                                 │
│ ┌────┐ ┌────┐ ┌────┐ ┌────┐ ┌────┐ ┌────┐ ┌────┐                                     │
│ │OK→ │ │OK→ │ │NG→ │ │OK→ │ │OK→ │ │OK→ │ │NG→ │  …   (bấm để mở ảnh trong editor)   │
│ │ NG │ │ NG │ │ OK │ │ NG │ │ NG │ │ NG │ │ OK │   (bấm để mở ảnh đó trong flow editor) │
│ └────┘ └────┘ └────┘ └────┘ └────┘ └────┘ └────┘                                     │
│  nhãn:  nhãn:  nhãn:  …                                                              │
│   NG ✔   OK ✘   NG ✘                                                                 │
└──────────────────────────────────────────────────────────────────────────────────────┘
```

Ảnh có nhãn (golden set) hiện thêm "đúng/sai so với nhãn" để kỹ sư biết thay đổi là tốt hay xấu.

### S4-i. Hộp thoại Kích hoạt

```
┌───────────────────────────────────────────────────────────┐
│ KÍCH HOẠT Flow CAM3 — ABC-01 v4                           │
├───────────────────────────────────────────────────────────┤
│ ✔ Mọi nhánh đều kết thúc bằng node Kết quả                │
│ ✔ Không có node bị tắt, không có cổng bắt buộc chưa nối   │
│ ✔ Đã chạy so sánh trên golden set (10:52)                 │
│ ⚠ Báo nhầm 2.6 % vượt mục tiêu 2 %                         │
│                                                           │
│ Ghi chú thay đổi (bắt buộc):                              │
│ [Hạ ngưỡng Blob xước từ 1.5 xuống 1.0 theo yêu cầu QA___] │
│                                                           │
│ Áp dụng: ◉ Ngay (kênh CAM3 dừng ~1 s)  ○ Khi đổi ca       │
│                                                           │
│                       [Hủy]  [Kích hoạt v4]               │
└───────────────────────────────────────────────────────────┘
```

Sau khi kích hoạt: ghi audit log; v3 vẫn giữ để quay lại bằng "Bản: [v3 ▾] → [Quay về bản này]".

---

## S8. Duyệt — hàng đợi ca chờ người

```
┌──────┬─────────────────────────────┬──────────────────────────────────────────────────────────┬──────────────────────────────┐
│ Nav  │ HÀNG ĐỢI (3)                │ #LINE1-ST2-CAM3-20261113-104107.512-3121                  │ TẦNG NHANH (ToolBlock v3)    │
│      │ Lọc: [Tất cả cam ▾][Mọi lý do▾]│                                                         │ Kết quả   NG                 │
│      │─────────────────────────────│  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ Blob xước 1.3 (≤ 1.0)        │
│      │ ▶ CAM3 10:41:07  UNSURE     │  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ Gần ngưỡng → gửi Claude      │
│      │   Xước? · Claude 0.55       │  ▓▓▓▓▓▓▓▓▓▓▓▓▓  ảnh đầy đủ, khung ROI  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │──────────────────────────────│
│      │─────────────────────────────│  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ CLAUDE (prompt v003)         │
│      │   CAM1 10:38:22  PENDING    │  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓  │ Kết quả   UNSURE             │
│      │   Claude timeout            │                                                          │ Tin cậy   0.55               │
│      │─────────────────────────────│  ┌────────────────────┐ ┌────────────────────┐           │ Lỗi: scratch · gờ trái,      │
│      │   CAM3 10:35:50  NG≠Claude  │  │ ROI phóng to       │ │ Ảnh mẫu OK         │           │      góc trên · minor        │
│      │   Claude OK · nhanh NG      │  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │           │ Lý do: "Vệt mảnh dài ~2 mm   │
│      │─────────────────────────────│  │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │ │ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓ │           │ ở gờ trái, có thể là bụi;    │
│      │                             │  └────────────────────┘ └────────────────────┘           │ cần xem trực tiếp."          │
│      │                             │  ☑ Hiện đồ họa ToolBlock   ☐ So sánh với ảnh mẫu NG       │──────────────────────────────│
│      │                             │                                                          │ QUYẾT ĐỊNH CỦA BẠN           │
│      │                             │                                                          │ [ 1  OK ] [ 2  NG ] [ 3 Bỏ qua]│
│      │                             │                                                          │ Loại lỗi: [Xước ▾]           │
│      │                             │                                                          │ Ghi chú: [_______________]   │
│      │ Đã duyệt hôm nay: 27        │                                         ◂ Trước  Sau ▸   │ Ghi đè Claude → cần lý do    │
└──────┴─────────────────────────────┴──────────────────────────────────────────────────────────┴──────────────────────────────┘
```

| Thao tác | Phím | Ghi chú |
| --- | --- | --- |
| Chọn OK / NG / Bỏ qua | `1` / `2` / `3` | Chọn xong tự sang ca tiếp theo |
| Ca trước / sau | `←` / `→` | — |
| Phóng to ROI | `Z` | — |
| Ghi đè ngược với Claude hoặc tầng nhanh | — | Bắt buộc chọn lý do: "Bụi/bẩn", "Lỗi thật", "Tiêu chuẩn không rõ", "Khác" |

Trạng thái đặc biệt:
- Hàng đợi rỗng: "Không có ca nào chờ duyệt 🎉" và số đã duyệt hôm nay.
- Mất server: "Không kết nối được máy chủ — danh sách sẽ tải lại khi có kết nối"; nút quyết định bị khóa, kiểm tra trên dây chuyền không bị ảnh hưởng.
- Ca đã được người khác duyệt (2 người cùng mở): "Ca này đã được Trần B duyệt lúc 10:44" và tự sang ca tiếp.

---

## S7. Setup — I/O và PLC (bản rút gọn)

```
┌──────┬──────────────────────────────────────────────────────────────────────────────────────────┐
│ Nav  │ SETUP › I/O và PLC                                                                       │
│      │ Kết nối Ethernet  IP [192.168.1.10]  Cổng [5000]  Chu kỳ đọc [10] ms  Timeout [500] ms    │
│      │ Trạng thái: ● Đã kết nối · trễ trung bình 4 ms      [Kiểm tra kết nối]  [Lưu]             │
│      ├──────────────────────────────────────────────────────────────────────────────────────────┤
│      │ Kênh │ Trigger (địa chỉ) │ OK out │ NG out │ Busy  │ Live      │ Nhận / Bỏ lỡ │ Test        │
│      │ CAM1 │ [D100.0]          │[D200.0]│[D200.1]│[D200.2]│ Trig ○   │ 3120 / 0     │[Trig][OK][NG]│
│      │ CAM2 │ [D100.1]          │[D201.0]│[D201.1]│[D201.2]│ Trig ●   │ 3118 / 0     │[Trig][OK][NG]│
│      │ CAM3 │ [D100.2]          │[D202.0]│[D202.1]│[D202.2]│ Trig ○   │ 3121 / 0     │[Trig][OK][NG]│
│      │ CAM4 │ [D100.3]          │[D203.0]│[D203.1]│[D203.2]│ Trig ○   │ 3119 / 2 ⚠   │[Trig][OK][NG]│
│      │ Heartbeat  ghi [D300] mỗi [500] ms · PLC trả [D301]  ● OK                                 │
│      ├──────────────────────────────────────────────────────────────────────────────────────────┤
│      │ ⚠ Nút Test chỉ dùng được khi trạm đang STOP.                                             │
└──────┴──────────────────────────────────────────────────────────────────────────────────────────┘
```

Địa chỉ trong ô chỉ là ví dụ; định dạng thật phụ thuộc module Ethernet bạn viết.

---

## Luồng thao tác chính

**L1. Đổi sản phẩm (Operator)**
Run → `Shift+F5` Stop → bấm "Recipe ▾" trên thanh trạng thái → chọn ABC-02 (xem ảnh mẫu) → [Nạp] → app kiểm tra camera/ToolBlock của từng kênh → `F5` Start.

**L2. Xử lý ca NG/UNSURE (Operator / QA)**
Ô camera báo UNSURE → số trên mục "Duyệt" tăng → mở Duyệt (`Ctrl+3`) → xem ảnh, ROI, lý do Claude → `1`/`2` → tự sang ca kế.

**L3. Chỉnh ngưỡng (Kỹ sư)**
Quẹt thẻ kỹ sư → Setup › Flow → chọn tab camera → app tạo nháp → chọn node, sửa tham số (hoặc thêm/nối node mới) → `F5` chạy thử → [So sánh] trên golden set → [Kích hoạt…] → ghi chú → áp dụng ngay hoặc khi đổi ca.

**L5. Dựng flow mới cho một camera (Kỹ sư)**
Setup › Flow → tab camera trống (có sẵn node "Ảnh CAMx") → kéo PatMax, nối từ ảnh → mở editor VisionPro để train pattern → kéo Fixture, nối Pose → kéo tool đo/phát hiện, liên kết ROI vào Fixture → kéo Điều kiện → nối 2 nhánh tới 2 node Kết quả OK/NG → chạy trên thư mục ảnh → so sánh → kích hoạt.

**L4. Mất kết nối (bất kỳ)**
PLC mất → dải đỏ + mọi kênh LỖI → app tự thử lại → khi kết nối lại người dùng bấm START.
Một camera mất → chỉ ô đó LỖI, các kênh khác chạy → [Thử kết nối lại] trên ô.

---

## Cần review với người dùng

- [ ] Ô OK/NG mỗi camera đã đủ to để nhìn từ chỗ đứng của người vận hành chưa (thử in tỉ lệ 1:1 trên màn hình thật).
- [ ] Panel tổng hợp bên phải có cần thiết khi chạy 1 camera không, hay cho ẩn.
- [ ] Danh sách lý do ghi đè ở S8.
- [ ] Kỹ sư có cần sửa flow khi dây chuyền đang chạy (chỉ trên nháp) hay bắt buộc Stop.
- [ ] Danh sách tool cần có ở bản đầu tiên (xem Plan mục 10.11) — bổ sung tool đang dùng thực tế.
- [ ] Thử dựng 1 flow thật của sản phẩm hiện có trên wireframe/prototype để kiểm tra canvas có đủ rõ khi flow 20–30 node.
