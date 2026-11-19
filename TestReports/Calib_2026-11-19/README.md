# Test hiệu chuẩn bằng ảnh giả lập – 2026-11-19

**Kết quả cuối: 12/12 test đạt.** Chi tiết số liệu và ảnh từng ca ở [report.md](report.md).

## Cách làm

Test tự vẽ ảnh với quan hệ mm ↔ pixel biết trước:
- tỉ lệ, góc xoay, vị trí;
- méo ống kính k1;
- nhiễu, mờ, sáng không đều.

Mỗi ảnh được chạy qua **module thật của app** (VisionPro + module app), rồi so kết quả với giá trị đúng.

| # | Nội dung | Ngưỡng đạt | Kết quả |
|---|---|---|---|
| 1 | Bàn cờ tuyến tính, 5 tổ hợp tỉ lệ (0.03–0.08 mm/px) × góc xoay (−35°…25°) | Tỉ lệ lệch < 0.3 %, khoảng cách lệch < ½ px | Lệch tỉ lệ 0.000 %, khoảng cách lệch tối đa 0.0003 mm |
| 2 | Ảnh xấu: nhiễu σ=12, mờ 5 px, sáng lệch 90 mức xám | < 1 px (0.05 mm) | Tối đa 0.0003 mm |
| 3 | Ống kính méo k1 = −0.06: tuyến tính so với hiệu chuẩn méo | Hiệu chuẩn méo < 0.05 mm | Tuyến tính sai 2.4 mm; méo 0.0014 mm (VisionPro) / 0.0043 mm (cổng app) |
| 4 | Nhập sai cạnh ô; ảnh không có bàn cờ | Báo đúng | Sai cạnh ô → kết quả sai đúng tỉ lệ 0.8; ảnh trống → báo "Không hiệu chuẩn được" |
| 5 | Lưu .vpp / .calib rồi nạp lại; file .calib hỏng | Không lệch | Lệch 0; file hỏng báo lỗi rõ |
| 6 | N điểm đầu-cuối: 9 ảnh mark → Blob → N điểm → Chuyển đổi, có / không nhiễu | Tọa độ tuyệt đối < 0.02 mm | Tối đa 0.0010 mm |
| 7 | Ánh xạ camera A → B qua tọa độ thực | Gần như 0 | 0.000000 px |

## Lỗi trong app tìm được và đã sửa

### 1. Bàn cờ thường không hiệu chuẩn được

**Triệu chứng:** dùng bàn cờ không có dấu fiducial riêng của Cognex (phần lớn bàn cờ in sẵn đều không có) thì bấm "Hiệu chuẩn" ra lỗi tiếng Anh `CogCalibFixNoFiducialException`.

**Cách sửa:** module thử hiệu chuẩn có fiducial trước, không thấy thì tự chuyển sang chế độ không fiducial. Thông báo lỗi chuyển sang tiếng Việt.

**Sửa ở:** `VpCheckerboardNode.Calibrate`.

### 2. "Hiệu chuẩn méo" mất phần hiệu chỉnh méo khi đưa sang module của app

**Triệu chứng:** cổng "Hiệu chuẩn" chỉ mang phép biến đổi tuyến tính. Các module Chuyển đổi hiệu chuẩn, Chuyển đổi tỷ lệ, Ánh xạ camera vì vậy vẫn bị méo, sai tới **3.58 mm** ở góc ảnh.

**Cách sửa:** `CalibG` có thêm lưới hiệu chỉnh `Grid`, lấy mẫu phép biến đổi đầy đủ của VisionPro rồi nội suy. Lưới này được lưu vào `.calib` và đổi được theo cả hai chiều (mm → pixel). Sau khi sửa, sai số còn 0.0043 mm.

**Sửa ở:** `CalibG.FromMapping` / `Invert`, `VpCheckerboardNode.ToCalib`.

## Lưu ý khi dùng thật

- **Nhập đúng "Cạnh ô bàn cờ".** Kết quả sai đúng theo tỉ lệ nhập sai: nhập 4 mm cho ô 5 mm thì mọi kích thước đo nhỏ đi 20 %.
- **Bàn cờ nên phủ kín vùng đo.** Phần ảnh nằm ngoài bàn cờ không có dữ liệu hiệu chuẩn, nhất là khi dùng hiệu chuẩn méo.
- **Ống kính méo rõ thì dùng "Hiệu chuẩn méo".** Ở ca k1 = −0.06, hiệu chuẩn tuyến tính sai tới 2.4 mm.

## Chạy lại

Chạy lệnh sau trong thư mục `csharp`:

```
set CALIB_REPORT_DIR=<thư mục báo cáo>
dotnet test tests\VisionApp.Flow.Tests --filter FullyQualifiedName~CalibrationSimTests
```

Mã test nằm ở `csharp/tests/VisionApp.Flow.Tests/CalibrationSimTests.cs`. Mỗi lần chạy mất khoảng 4 phút, phần lớn thời gian là vẽ ảnh giả lập 1600×1200 có siêu lấy mẫu.
