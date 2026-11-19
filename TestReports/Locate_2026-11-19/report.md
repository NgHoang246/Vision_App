# Báo cáo test định vị (ảnh giả lập)

Chạy lúc 2026-11-19 18:22:14 · máy NGUYENHOANG. Mọi ảnh do test tự vẽ với quan hệ mm ↔ pixel biết trước; sai số = kết quả module so với giá trị đúng.

## 1. Khớp mẫu (patmax: Khớp nhanh / Khớp chính xác cao / Định vị Mark)

- (700.4; 650.2) xoay 12.5°: score 1.000 · vị trí lệch **0.0091 px** · góc lệch **0.0025°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_700_650_12.5deg.png)
- (760.2; 610.6) xoay 90°: score 1.000 · vị trí lệch **0.0925 px** · góc lệch **0.0003°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_760_611_90.0deg.png)
- (830.6; 640.9) xoay 171.3°: score 1.000 · vị trí lệch **0.0389 px** · góc lệch **0.0020°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_831_641_171.3deg.png)
- (900.8; 520.1) xoay -37.2°: score 1.000 · vị trí lệch **0.0152 px** · góc lệch **0.0021°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_901_520_-37.2deg.png)
- (820.3; 590.7) xoay 0°: score 1.000 · vị trí lệch **0.0838 px** · góc lệch **0.0016°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_820_591_0.0deg.png)
- (805.5; 595.5) xoay 8°, **che 15 %**: score 0.838 · vị trí lệch **0.0059 px** · góc lệch **0.0014°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_806_596_8.0deg_che.png)
- (790.1; 580.4) xoay 23°, nhiễu σ=12: score 1.000 · vị trí lệch **0.0128 px** · góc lệch **0.0036°** → ĐẠT (ngưỡng 0.1 px / 0.05°) · ![](1_khop_790_580_23.0deg_nhieu.png)

## 1b. Khớp mẫu trên chi tiết khác loại

- Tấm vuông có lỗ giữa (không phải chữ L): Ng — "Không tìm thấy" (ngưỡng chấp nhận 0.5)

## 2. Hiệu chỉnh vị trí (Khớp mẫu → Fixture → công cụ đo theo hệ tọa độ chi tiết)

| Vị trí / góc chi tiết | Caliper rãnh (thật 60.3 px) | Xám vùng lỗ – có fixture (lỗ ≈ 40) | Cùng vùng – không fixture |
|---|---|---|---|
| (800; 600) 0° | 60.2746 px (lệch 0.0254) | 40.0 | 40.0 |
| (870.4; 560.2) 15° | 60.3583 px (lệch 0.0583) | 40.0 | 40.0 |
| (720.7; 660.3) -28.5° | 60.3515 px (lệch 0.0515) | 40.0 | 215.0 |
| (830.1; 610.9) 63° | 60.3448 px (lệch 0.0448) | 40.0 | 40.0 |
| (780.6; 590.2) 180° | 60.2646 px (lệch 0.0354) | 40.0 | 40.0 |

→ Có fixture: vùng đo bám chi tiết ở mọi vị trí / góc (rãnh lệch tối đa 0.0583 px, vùng lỗ luôn tối). Không fixture: vùng đứng yên trên ảnh; số 40 ở cột này phần lớn là nền tối ngoài chi tiết (cũng xám 40), ca −28.5° rơi vào thân chi tiết (215) → kết quả không còn gắn với lỗ.

## 3. Tìm hình chữ nhật (rect)

- 500.4 × 120.6 px, xoay -61.3°: tâm lệch **0.006 px** · cạnh lệch **1.250 px** · góc lệch **0.000°** (đo 121.8 × 501.6, 28.70°) → ĐẠT (ngưỡng 0.5 px / 1.5 px / 0.3°) · ![](3_chu_nhat_500x121_-61.3deg.png)
- 400.6 × 220.3 px, xoay 23.7°: tâm lệch **0.000 px** · cạnh lệch **1.241 px** · góc lệch **0.003°** (đo 401.8 × 221.5, 23.70°) → ĐẠT (ngưỡng 0.5 px / 1.5 px / 0.3°) · ![](3_chu_nhat_401x220_23.7deg.png)
- 300.2 × 300.2 px, xoay 0°: tâm lệch **0.000 px** · cạnh lệch **1.200 px** · góc lệch **0.000°** (đo 299.0 × 299.0, 0.00°) → ĐẠT (ngưỡng 0.5 px / 1.5 px / 0.3°) · ![](3_chu_nhat_300x300_0.0deg.png)

## 4. Tìm tứ giác (quad)

- Hình thang: sai lệch 4 góc 0.54 / 0.36 / 1.00 / 1.08 px → ĐẠT (ngưỡng 2 px) · ![](4_tu_giac_2.png) (đỏ: góc tìm được, xanh: góc thật)
- Hình bình hành: sai lệch 4 góc 0.36 / 0.50 / 0.50 / 0.30 px → ĐẠT (ngưỡng 2 px) · ![](4_tu_giac_1.png) (đỏ: góc tìm được, xanh: góc thật)
- Hình vuông xoay 20°: sai lệch 4 góc 0.38 / 1.08 / 1.32 / 1.16 px → ĐẠT (ngưỡng 2 px) · ![](4_tu_giac_0.png) (đỏ: góc tìm được, xanh: góc thật)

## 5. Tìm đỉnh (peak)

- Tam giác nhọn hướng Lên: đỉnh lệch **0.42 px** (theo hướng tìm 0.30 px) → ĐẠT (ngưỡng 2 px — đỉnh lấy trên viền blob, độ phân giải 1 px) · ![](5_dinh_0.png)
- Tam giác nhọn hướng Phải: đỉnh lệch **0.72 px** (theo hướng tìm 0.60 px) → ĐẠT (ngưỡng 2 px — đỉnh lấy trên viền blob, độ phân giải 1 px) · ![](5_dinh_1.png)

## 6. Phân tích Blob

- 3 đĩa + 1 vụn nhỏ (lọc diện tích ≥ 500 px): tìm được 3 blob · R 60.25: tâm lệch 0.072 px · diện tích lệch 0.17 % · R 95.5: tâm lệch 0.006 px · diện tích lệch 0.09 % · R 140.1: tâm lệch 0.020 px · diện tích lệch 0.06 % → ĐẠT (ngưỡng 0.1 px / 1 %) · ![](6_blob.png)

## 7. Dựng hình từ 4 cạnh tìm được (hình thang)

- Giao điểm cạnh (edgex) cạnh trên × cạnh trái: lệch **0.174 px**
- Tìm phân giác (anglebis) 2 cạnh bên: giao điểm (ngoài ảnh, cách ~865 px) lệch 0.048 px · góc phân giác lệch **0.0002°**
- Tìm đường giữa (medianline) 2 đáy: lệch 0.120 · khoảng cách 2 đáy 579.793 (thật 579.700) lệch **0.093 px**
- Đường song song (parline) qua điểm thử: lệch 0.000
- Đường vuông góc (perpline) từ điểm thử xuống cạnh trái: chân lệch **0.007 px** · khoảng cách lệch 0.002 px
- Ảnh: ![](7_dung_hinh.png)

