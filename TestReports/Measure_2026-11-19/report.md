# Báo cáo test đo lường (ảnh giả lập)

Chạy lúc 2026-11-19 18:01:33 · máy NGUYENHOANG. Mọi ảnh do test tự vẽ với quan hệ mm ↔ pixel biết trước; sai số = kết quả module so với giá trị đúng.

## 1. Tìm đường tròn / đo đường kính (findcircle)

- R thật 150.35 px tại (812.37; 603.71), nhiễu σ=10, mờ 2: tâm lệch **0.0289 px**, bán kính lệch **0.0171 px** · cổng "Bán kính" = 3.0067 mm, "Đường kính" = 6.0133 mm (thật 3.0070 / 6.0140) → ĐẠT (ngưỡng 0.1 px) · ![](1_tron_r150_n10.png)
- R thật 45.8 px tại (400.5; 300.25), nhiễu σ=0, mờ 0: tâm lệch **0.0074 px**, bán kính lệch **0.0746 px** · cổng "Bán kính" = 0.9145 mm, "Đường kính" = 1.8290 mm (thật 0.9160 / 1.8320) → ĐẠT (ngưỡng 0.1 px) · ![](1_tron_r46_n0.png)
- R thật 150.35 px tại (812.37; 603.71), nhiễu σ=0, mờ 0: tâm lệch **0.0083 px**, bán kính lệch **0.0258 px** · cổng "Bán kính" = 3.0065 mm, "Đường kính" = 6.0130 mm (thật 3.0070 / 6.0140) → ĐẠT (ngưỡng 0.1 px) · ![](1_tron_r150_n0.png)
- R thật 420.6 px tại (800.1; 600.9), nhiễu σ=0, mờ 0: tâm lệch **0.0056 px**, bán kính lệch **0.0104 px** · cổng "Bán kính" = 8.4118 mm, "Đường kính" = 16.8236 mm (thật 8.4120 / 16.8240) → ĐẠT (ngưỡng 0.1 px) · ![](1_tron_r421_n0.png)

## 1b. Ảnh hưởng của "chiều dài chiếu" caliper khi tìm tròn (R = 150.35 px)

| Chiều dài chiếu | Bán kính lệch | Lý thuyết L²/(24R) |
|---|---|---|
| 5 px | -0.0079 px | 0.0069 px |
| 10 px | -0.0258 px | 0.0277 px |
| 20 px | -0.1001 px | 0.1109 px |
| 40 px | -0.3903 px | 0.4434 px |
| 80 px | -0.7277 px | 1.7736 px |

→ Đặt chiều dài chiếu ngắn (≤ 5 % bán kính) khi đo đường kính chính xác.

## 2. Tìm đường thẳng (findline)

- Cạnh 17.3°, nhiễu σ=0, mờ 0: góc lệch **0.0016°**, vị trí lệch **0.0062 px** → ĐẠT (ngưỡng 0.05° / 0.15 px) · ![](2_canh_17.3deg_n0.png)
- Cạnh 0°, nhiễu σ=0, mờ 0: góc lệch **0.0038°**, vị trí lệch **0.1131 px** → ĐẠT (ngưỡng 0.05° / 0.15 px) · ![](2_canh_0.0deg_n0.png)
- Cạnh -41.7°, nhiễu σ=0, mờ 0: góc lệch **0.0015°**, vị trí lệch **0.0094 px** → ĐẠT (ngưỡng 0.05° / 0.15 px) · ![](2_canh_-41.7deg_n0.png)
- Cạnh 17.3°, nhiễu σ=10, mờ 2: góc lệch **0.0021°**, vị trí lệch **0.0317 px** → ĐẠT (ngưỡng 0.05° / 0.15 px) · ![](2_canh_17.3deg_n10.png)

## 3. Caliper đo độ rộng cặp cạnh (caliper / khoảng cách cạnh)

- Thanh rộng 40.2 px, xoay 30°, nhiễu σ=0, mờ 0: đo 40.1827 px · lệch **0.0173 px** → ĐẠT (ngưỡng 0.15 px) · ![](3_caliper_w40_30deg_n0.png)
- Thanh rộng 300.7 px, xoay -12.5°, nhiễu σ=0, mờ 0: đo 300.7172 px · lệch **0.0172 px** → ĐẠT (ngưỡng 0.15 px) · ![](3_caliper_w301_-13deg_n0.png)
- Thanh rộng 123.45 px, xoay 30°, nhiễu σ=10, mờ 1: đo 123.4596 px · lệch **0.0096 px** → ĐẠT (ngưỡng 0.15 px) · ![](3_caliper_w123_30deg_n10.png)
- Thanh rộng 123.45 px, xoay 0°, nhiễu σ=0, mờ 0: đo 123.5575 px · lệch **0.1075 px** → ĐẠT (ngưỡng 0.15 px) · ![](3_caliper_w123_0deg_n0.png)

## 4. Chuỗi đo trên chi tiết giả (2 lỗ + tấm hình thang, 0.025 mm/px)

- Tâm–tâm (distpp): 12.8189 mm · thật 12.8189 · lệch **0.0001 mm**
- Tâm lỗ 2 → cạnh trên (distpl): 10.3045 mm · thật 10.3042 · lệch **0.0003 mm**
- Góc cạnh trên – cạnh trái (angle): 88.4549° · thật 88.4674° (hoặc phần bù 91.5326°) · lệch **0.0125°**
- Tâm lỗ 2 → đường tròn lỗ 1 (p2c, px): 432.402 · thật 432.358
- Ảnh: ![](4_chi_tiet_gia.png)

## 5. Histogram / đo cường độ / đếm pixel

- Histogram vùng 400×300 (xám 100, nhiễu σ 5): TB 99.990 (thật 99.990) · σ 5.009 (thật 5.009)
- Đếm pixel ≥ 128 trên đĩa trắng R = 200.25 px: 126045 px · diện tích thật πR² = 125978 px · lệch **0.053 %** · tỉ lệ vùng 50.418 % (thật 50.391 %)
- Ảnh: ![](5_histogram_dem_pixel.png)

## 6. Ảnh trống (không có gì để đo)

- Tìm tròn: Ng — "Không tìm thấy đường tròn"
- Tìm đường: Ng — "Không tìm thấy đường"
- Caliper: Ng — "Không tìm thấy cạnh"

