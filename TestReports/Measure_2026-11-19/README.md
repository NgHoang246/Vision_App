# Test đo lường bằng ảnh giả lập – 2026-11-19

**Kết quả cuối: 16/16 ca đạt.** Chi tiết số liệu và ảnh từng ca ở [report.md](report.md).

## Cách làm

Test tự vẽ ảnh 1600×1200 với hình học biết chính xác tới số lẻ: đường tròn, cạnh thẳng, thanh có độ rộng, tấm hình thang có 2 lỗ, vùng xám đều, đĩa trắng. Ảnh được vẽ siêu lấy mẫu 4×4 nên mép hình mịn như ảnh camera; có ca thêm nhiễu, mờ và sáng không đều.

Mỗi ảnh chạy qua **module thật của app**, rồi so kết quả với giá trị đúng:
- module VisionPro: Tìm tròn, Tìm đường, Caliper, Histogram, Đếm pixel;
- module tính toán: tâm–tâm, điểm–đường, góc, điểm–tròn.

| # | Module | Ca thử | Sai số lớn nhất |
|---|---|---|---|
| 1 | Tìm đường tròn / Đo đường kính | R 45.8 – 420.6 px, có ca nhiễu σ 10 + mờ | tâm 0.029 px · bán kính 0.075 px |
| 2 | Tìm đường thẳng | góc 0°, 17.3°, −41.7°, có ca nhiễu | góc 0.004° · vị trí 0.11 px |
| 3 | Caliper (độ rộng cặp cạnh) | rộng 40.2 – 300.7 px, xoay 0° / 30° / −12.5°, có ca nhiễu | 0.11 px |
| 4 | Chuỗi đo trên chi tiết giả (0.025 mm/px) | tâm–tâm, lỗ → cạnh, góc 2 cạnh, điểm–tròn | 0.0003 mm · 0.0125° |
| 5 | Histogram / Đếm pixel | xám 100 ± 5; đĩa trắng R 200.25 px | trung bình / độ lệch đúng tới 0.001; diện tích 0.05 % |
| 6 | Ảnh trống | không có gì để đo | cả 3 module báo NG kèm câu rõ ràng |

## Đã sửa trong app

**"Đo đường kính" chỉ hiện "Bán kính".** Mục "Đo đường kính" trên thanh công cụ chạy module Tìm tròn, nhưng module này chỉ có cổng ra "Bán kính", nên người dùng dễ đọc nhầm, ra kích thước bằng một nửa. Đã thêm cổng **"Đường kính"** (= 2 × bán kính), và dòng tóm tắt giờ hiện cả `R … · Ø …`.

## Lưu ý cài đặt rút ra từ test

**1. Chiều dài chiếu của caliper khi tìm tròn phải ngắn.** Trên cạnh cong, chiều dài chiếu L làm bán kính đo lệch khoảng L²/(24R):

| L | R lệch (R = 150 px) |
|---|---|
| 10 px | 0.03 px |
| 20 px | 0.10 px |
| 40 px | 0.39 px |

Khi đo đường kính chính xác, nên đặt L ≤ 5 % bán kính.

**2. Cạnh song song với trục ảnh có sai số dưới pixel lớn hơn.** Cạnh nằm ngang / dọc lệch khoảng 0.11 px, cạnh xiên chỉ lệch 0.01–0.03 px. Đây là đặc tính "bám lưới pixel" của phép nội suy dưới pixel. Nếu cần độ chính xác cao hơn 0.1 px, hãy đặt chi tiết hơi xiên so với camera, hoặc chấp nhận sai số này khi tính dung sai.

**3. Hệ số mm/px trên mỗi module đo phải khớp với hiệu chuẩn.** Ví dụ ô "Hệ số" của Tìm tròn, Khoảng cách… (xem báo cáo hiệu chuẩn `../Calib_2026-11-19`).

## Chạy lại

Chạy lệnh sau trong thư mục `csharp`:

```
set MEASURE_REPORT_DIR=<thư mục báo cáo>
dotnet test tests\VisionApp.Flow.Tests --filter FullyQualifiedName~MeasureSimTests
```

Mã test nằm ở `csharp/tests/VisionApp.Flow.Tests/MeasureSimTests.cs`. Mỗi lần chạy mất khoảng 1 phút.
