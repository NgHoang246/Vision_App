# Test định vị bằng ảnh giả lập – 2026-11-19

**Kết quả cuối: 19/19 ca đạt.** Chi tiết số liệu và ảnh từng ca ở [report.md](report.md).

## Cách làm

Test tự vẽ một **chi tiết chữ L** (sáng trên nền tối), có một rãnh rộng 60.3 px và một lỗ tròn R 40 px. Chi tiết được đặt ở nhiều vị trí và góc xoay biết trước: 0°, 12.5°, −37.2°, 90°, 171.3°, có ca nhiễu σ 12 và ca che mất 15 % chi tiết.

Ngoài ra test vẽ thêm các hình: chữ nhật xoay, hình vuông, hình bình hành, hình thang, tam giác, các đĩa. Tất cả chạy qua **module thật của app**.

| # | Module | Sai số lớn nhất |
|---|---|---|
| 1 | Khớp mẫu (Khớp nhanh / Khớp chính xác cao / Định vị Mark): train 1 lần, tìm ở 7 vị trí / góc | vị trí **0.09 px** · góc **0.004°**; che 15 % vẫn tìm đúng (score 0.84) |
| 1b | Khớp mẫu trên chi tiết khác loại | báo "Không tìm thấy" (đúng) |
| 2 | Hiệu chỉnh vị trí: Khớp mẫu → Fixture → Caliper + vùng đo theo hệ tọa độ chi tiết, 5 vị trí / góc tới 180° | caliper rãnh lệch **0.06 px**; vùng lỗ luôn đúng chỗ |
| 3 | Tìm hình chữ nhật | tâm 0.006 px · góc 0.003° · **cạnh lệch ~1.2 px** |
| 4 | Tìm tứ giác: vuông xoay, bình hành, hình thang | góc lệch ≤ 1.3 px |
| 5 | Tìm đỉnh (lên / phải) | 0.72 px |
| 6 | Phân tích Blob: 3 đĩa + vụn nhỏ bị lọc | tâm 0.07 px · diện tích 0.17 % |
| 7 | Dựng hình từ 4 cạnh tìm được: giao điểm, phân giác, đường giữa, song song, vuông góc | ≤ 0.17 px · góc 0.0002° |

## Đã sửa trong app

**"Tìm tứ giác" sai góc với tứ giác không phải hình chữ nhật.** Module cũ lấy 4 góc của *hình chữ nhật nhỏ nhất bao ngoài* rồi chọn điểm viền gần nhất, nên chỉ đúng với hình chữ nhật. Test đo được sai lệch ở góc: **hình bình hành 36 px, hình thang 148 px**.

Cách làm mới: lấy bao lồi của viền, giảm dần còn 4 đỉnh, khớp đường thẳng cho từng cạnh rồi lấy giao điểm các cạnh kề. Sau khi sửa, sai lệch còn ≤ 1.1 px với hình thang / bình hành và ≤ 1.3 px với hình vuông xoay.

**Sửa ở:** `Vp.Quadrilateral`, `VpQuadNode`.

## Lưu ý khi dùng

- **Chọn module theo độ chính xác cần.** Tìm hình chữ nhật / tứ giác / đỉnh dựng từ **viền blob** (độ phân giải 1 px), nên kích thước và góc lệch khoảng 1 px. Đủ để **định vị**, nhưng muốn **đo kích thước** chính xác thì dùng Caliper / Tìm đường (≈ 0.1 px, xem báo cáo `../Measure_2026-11-19`).
- **Vùng đo phải đặt sau Fixture.** Muốn vùng đo bám theo chi tiết khi chi tiết lệch / xoay, các module đo phải lấy ảnh ra của **Hiệu chỉnh vị trí** (Fixture), không lấy ảnh gốc.
- **Khớp mẫu rất ổn định** (0.1 px, kể cả xoay 171° và che 15 %). Nhưng ngưỡng score cần đặt theo ảnh thật: ca che 15 % chỉ còn score 0.84.

## Chạy lại

Chạy lệnh sau trong thư mục `csharp`:

```
set LOCATE_REPORT_DIR=<thư mục báo cáo>
dotnet test tests\VisionApp.Flow.Tests --filter FullyQualifiedName~LocateSimTests
```

Mã test nằm ở `csharp/tests/VisionApp.Flow.Tests/LocateSimTests.cs`. Mỗi lần chạy mất khoảng 3 phút.
