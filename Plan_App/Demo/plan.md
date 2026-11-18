Nói rõ những gì không cần làm, ví dụ “chưa cần xử lý ảnh, chưa cần kết nối camera”, để AI không viết thừa code.
Làm từng vùng một: khung tổng trước, rồi canvas luồng, rồi hộp thoại tham số. Làm như vậy tốt hơn nhiều so với yêu cầu tất cả trong một lần.
Phần canvas kéo thả là phần khó nhất. Bạn nên chỉ định thư viện sẵn có cho AI dùng: Nodify hoặc NodeNetwork với WPF, QtNodes với Qt, React Flow với web.
Lưu ý là bố cục mình viết ở trên dựa theo hiểu biết chung về VM 4.x. Phiên bản bạn đang dùng có thể khác, nên hãy kiểm tra lại theo ảnh thật.
---

## Kế hoạch test tiếp để tối ưu (ghi ngày 2026-11-18)

Hiện có 166 test tự động (engine luồng, các tool VisionPro, giao tiếp / Modbus, sản xuất, phiên bản, xuất chương trình) và trạng thái thử giao diện `VISIONAPP_UI_TEST` (run, panel, comm, trig, cam, set, light, queue, export, script, gv, op, model, mask, stress…). Những phần dưới đây **chưa được test**, hoặc mới chỉ test tay một lần. Xếp theo mức ưu tiên.

### A. Ưu tiên cao: dễ gây dừng máy khi chạy sản xuất

1. **Chạy dài (soak test) 8–24 giờ** với ảnh lớn (3842 × 3843, thư mục ImageOR6) ở chế độ Liên tục, 4 camera:
   - Ghi lại theo thời gian: RAM (private bytes), số handle GDI / USER, số thread, thời gian mỗi vòng.
   - Đạt khi: RAM ổn định quanh ngân sách lịch sử 600 MB, không tăng dần; handle không tăng; thời gian vòng không trôi lên.
   - Lý do: lỗi GDI+ và OOM trước đây chỉ lộ ra sau khi chạy lâu.
2. **Thao tác giao diện trong lúc đang chạy liên tục:** bấm qua lại các module, mở / đóng hộp tham số, đổi tab Ảnh / Kết quả, kéo thanh chia, thu về / phóng to cửa sổ, chuyển luồng. Mở rộng trạng thái `stress` hiện có thành vài nghìn lần thao tác ngẫu nhiên. Đạt khi không có exception và giao diện không đứng quá 200 ms (đo độ trễ của Dispatcher).
3. **PLC thật / Modbus Slave trong các tình huống xấu:**
   - Rút cáp hoặc tắt Slave giữa chừng: app tự kết nối lại, thanh trạng thái báo MẤT KẾT NỐI, không treo luồng chạy.
   - PLC đổi mã trigger liên tục, nhanh hơn thời gian chạy luồng: không mất trigger, không chạy chồng.
   - Trả trigger về 0 trước khi app xử lý xong.
   - Unit ID sai, địa chỉ ngoài vùng: thông báo đúng câu tiếng Việt.
   - Đo thời gian từ khi PLC ghi trigger đến khi app ghi kết quả về PLC (mục tiêu < chu kỳ máy).
4. **Camera MVS thật:**
   - Mất camera giữa chừng, cắm lại.
   - Timeout chờ ảnh, ảnh lỗi khung, 4 camera chụp song song.
   - Mở cùng một camera từ 2 luồng (CameraPool phải dùng chung, không mở 2 lần).
5. **Tắt app đột ngột / mất điện** khi đang lưu giải pháp hoặc devices.json: file không bị hỏng, lần mở sau đọc được, hoặc báo rõ lỗi (DevicesLoadError) và giữ bản cũ.

### B. Hiệu năng: đo để biết chỗ cần tối ưu

6. **Đo thời gian từng tool trên ảnh lớn** (Luồng / Công cụ / Thuật toán đã hiện trên thanh luồng): lập bảng tool chậm nhất. Hiện "Định vị chi tiết" mất khoảng 1000–1200 ms và Nguồn ảnh khoảng 1100–3600 ms trên ảnh 3843², cần xem:
   - Có nên thu nhỏ ảnh (pyramid) khi khớp mẫu.
   - Có nên giới hạn ROI.
   - Có nên đọc ảnh trước ở luồng nền.
7. **Thời gian vẽ giao diện:** vẽ ảnh lớn + overlay, đổi module đang chọn, cập nhật bảng kết quả / lịch sử khi chạy liên tục ở tốc độ cao. Đạt khi giữ được ≥ 20 khung hình/giây khi kéo, phóng to ảnh.
8. **Chạy song song nhiều luồng:** hiện EngineLock xếp hàng các lần chạy tool. Đo xem 4 camera có bị nghẽn vì khóa chung không. Nếu có, cân nhắc khóa theo từng luồng / camera (VisionPro cho phép tool khác nhau chạy song song).
9. **Thời gian mở app và mở giải pháp lớn** (nhiều luồng, nhiều tool PatMax đã train): mục tiêu < 10 giây.

### C. Giao diện: hiển thị và thao tác

10. **Nhiều độ phân giải và DPI:**
    - Cỡ màn: 1366 × 768, 1920 × 1080 ở 100 %, 125 %, 150 %, 2560 × 1440.
    - Hai màn hình có DPI khác nhau, kéo cửa sổ qua lại giữa hai màn.
    - Đạt khi không lẹm chữ, không mất nút. Ngày 2026-11-18 mới kiểm ở 100 % (1366 × 768 → 1920 × 1080).
11. **Chụp tự động mọi cửa sổ con ở cỡ nhỏ nhất** (MinWidth 1100 × MinHeight 680): đưa vào một script so ảnh để phát hiện lẹm chữ khi sửa giao diện về sau. Cửa sổ Hướng dẫn hiệu chuẩn chưa kiểm được vì cần đăng nhập.
12. **Đối chiếu với visionmaster-ui.html và MO_TA.md:** đi từng mục trong MO_TA.md (bản chữ), đánh dấu mục nào app đã có, mục nào còn thiếu hoặc khác.
13. **Hoàn tác / làm lại** qua chuỗi dài thao tác (thêm, xóa, nối module, sửa tham số, đổi tên luồng): kết quả sau hoàn tác phải giống hệt trước khi sửa.
14. **Phân quyền:**
    - Vận hành không sửa được gì.
    - Kỹ sư sửa được, nhưng không sửa được khi giải pháp đang Khóa.
    - Hết phiên / đổi người bằng thẻ RFID khi đang mở hộp thoại.

### D. Backend và dữ liệu

15. **Máy chủ (VISIONAPP_SERVER) mất kết nối:**
    - Lưu / kích hoạt phiên bản, đăng nhập, gửi kết quả cho Claude khi server tắt.
    - Đạt khi app vẫn chạy sản xuất được, dữ liệu xếp hàng và gửi lại khi có mạng.
16. **Xuất chương trình (portable):** chạy bản xuất trên máy sạch không cài VisionPro license / không có server. Kiểm tra đọc đúng data\ của nó và không đụng dữ liệu app gốc.
17. **Script toàn cục / Shell module:**
    - Script lỗi biên dịch, script ném exception, script chạy vô hạn: phải có timeout và không làm treo luồng chạy.
18. **Giao tiếp chuỗi (TCP Server / Client, UDP, Serial):**
    - Gói tin bị cắt đôi, dính nhiều gói, ký tự kết thúc lạ, tiếng Việt UTF-8.
    - Nhiều client cùng nối vào TCP Server.
    - Tốc độ gửi cao (100 gói/giây).
19. **Biến toàn cục và hàng đợi dữ liệu** khi nhiều luồng ghi / đọc cùng lúc: không mất, không trùng dữ liệu.

### Cách làm đề xuất

- Viết thêm trạng thái `VISIONAPP_UI_TEST=soak` (chạy liên tục + ghi RAM / handle / thời gian ra CSV mỗi phút) để mục 1–2 chạy qua đêm mà không cần người ngồi.
- Dùng `tools\plc_sim.py` (thêm chế độ đổi trigger ngẫu nhiên và ngắt kết nối giả) cho mục 3, chạy được trong test tự động.
- Mỗi lỗi tìm được thì thêm một test tái hiện vào `tests\VisionApp.Flow.Tests` trước khi sửa.

### Kết quả chạy phần A (2026-11-18)

- **A1 + A2. Chạy dài + bấm giao diện ngẫu nhiên:** dùng `VISIONAPP_UI_TEST=soak`. Các biến môi trường: `VISIONAPP_SOAK_MIN` (số phút), `VISIONAPP_SOAK_UI=1` (bấm ngẫu nhiên), `VISIONAPP_SOAK_QUIET=1` (cửa sổ ngoài màn hình), `VISIONAPP_SOAK_CSV` (tệp kết quả).
  - Lần chạy: 40 phút, ảnh 3842 × 3843, 2 luồng → 5214 vòng, 7320 thao tác giao diện, **0 lỗi**.
  - RAM dao động 600–1180 MB, không tăng dần. Handle GDI 30, USER 51, handle 1076, thread 23: đứng yên suốt lần chạy.
  - Thời gian vòng ổn định khoảng 450 ms.
  - Độ trễ giao diện: trung bình 13–17 ms, cao nhất mỗi phút khoảng 80–160 ms. Phút đầu có lần 1,1 s, lúc nạp ảnh / VisionPro lần đầu.
  - **Còn phải làm:** chạy qua đêm 8–24 giờ trên máy thật có camera.
- **A3. PLC tình huống xấu:** `PlcRobustnessTests`.
  - Đã sửa: mất trigger khi PLC ghi mã mới ngay lúc thấy Xong, hoặc đổi mã giữa lần chạy. Thứ tự bắt tay mới: kết quả → D100 = 0 → D101 = Xong.
  - Đã sửa: chạy tất cả có camera lỗi nay báo Lỗi (3) thay vì NG.
  - Độ trễ từ trigger đến kết quả (chưa tính thời gian camera): trung vị 22 ms, tối đa 35 ms.
- **A4. Camera MVS thật:** chưa test, vì không có thiết bị. Logic mất / có lại camera đã kiểm bằng camera giả.
- **A5. Mất điện khi lưu:** ngắt tiến trình 30 lần giữa lúc ghi tệp. Cách cũ (File.WriteAllText) hỏng 23/30 lần, cách mới (AtomicFile) 0/30. Test: `CrashSafeSaveTests`.
