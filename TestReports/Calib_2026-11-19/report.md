# Báo cáo test hiệu chuẩn (ảnh giả lập)

Chạy lúc 2026-11-19 17:03:22 · máy NGUYENHOANG. Mọi ảnh do test tự vẽ với quan hệ mm ↔ pixel biết trước; sai số = kết quả module so với giá trị đúng.

## 1. Bàn cờ tuyến tính (calboard) — đủ tỉ lệ / góc xoay

- **0.08 mm/px, xoay 25°**: 161 góc · RMS 0.0065 mm · tỉ lệ đo 0.080000 (lệch 0.000 %) · sai số khoảng cách 190 cặp: TB 0.0000 / max 0.0001 mm → ĐẠT (ngưỡng ½ px = 0.0400 mm) · ![](1_tuyen_tinh_0.08_25deg.png)
- **0.05 mm/px, xoay 0°**: 66 góc · RMS 0.0012 mm · tỉ lệ đo 0.050000 (lệch 0.000 %) · sai số khoảng cách 190 cặp: TB 0.0000 / max 0.0000 mm → ĐẠT (ngưỡng ½ px = 0.0250 mm) · ![](1_tuyen_tinh_0.05_0deg.png)
- **0.03 mm/px, xoay 7°**: 11 góc · RMS 0.0021 mm · tỉ lệ đo 0.030000 (lệch 0.000 %) · sai số khoảng cách 190 cặp: TB 0.0001 / max 0.0002 mm → ĐẠT (ngưỡng ½ px = 0.0150 mm) · ![](1_tuyen_tinh_0.03_7deg.png)
- **0.05 mm/px, xoay 12°**: 66 góc · RMS 0.0085 mm · tỉ lệ đo 0.050000 (lệch 0.000 %) · sai số khoảng cách 190 cặp: TB 0.0001 / max 0.0002 mm → ĐẠT (ngưỡng ½ px = 0.0250 mm) · ![](1_tuyen_tinh_0.05_12deg.png)
- **0.05 mm/px, xoay -35°**: 67 góc · RMS 0.0057 mm · tỉ lệ đo 0.050000 (lệch 0.000 %) · sai số khoảng cách 190 cặp: TB 0.0001 / max 0.0003 mm → ĐẠT (ngưỡng ½ px = 0.0250 mm) · ![](1_tuyen_tinh_0.05_-35deg.png)

## 2. Ảnh xấu: nhiễu σ=12, mờ 5 px, sáng lệch 90 mức xám

- 100 góc · RMS 0.0173 mm · sai số khoảng cách TB 0.0001 / max 0.0003 mm → ĐẠT (ngưỡng 1 px = 0.05 mm) · ![](2_anh_xau.png)

## 3. Ống kính méo (k1 = −0.06, góc ảnh lệch ~6 %)

- Tuyến tính (calboard): RMS 8.6143 mm · sai số khoảng cách TB 0.7059 / max 2.4156 mm
- Hiệu chuẩn méo (distort), phép biến đổi VisionPro đầy đủ: RMS 0.0178 mm · TB 0.0004 / max 0.0014 mm
- Hiệu chuẩn méo, cổng "Hiệu chuẩn" đưa sang module app (Chuyển đổi hiệu chuẩn / tỷ lệ / ánh xạ): TB 0.0013 / max 0.0043 mm
- Ảnh: ![](3_meo_k1.png)

## 4. Nhập sai / thiếu dữ liệu

- Nhập cạnh ô 4 mm cho bàn cờ 5 mm: tỉ lệ đo = 0.800 × thật (kỳ vọng 0.800) → kết quả sai đúng tỉ lệ, cần nhập đúng cạnh ô
- Ảnh không có bàn cờ: "Không hiệu chuẩn được: không thấy đủ ô bàn cờ (This object cannot be calibrated because the CalibrationImage contains too few features.  At least 9 features must be found.  Please provide a well-focused, high-contrast CalibrationImage that contains a sufficient number of features.)" · chạy module: Error — "Chưa hiệu chuẩn: đặt ảnh bàn cờ rồi bấm "Hiệu chuẩn" trong hộp tham số"

## 5. Lưu / nạp lại

- Lưu .vpp rồi mở lại bằng kho tool mới: còn hiệu chuẩn = True · lệch phép đổi 0.000000 mm
- Ghi .calib → module "Nạp hiệu chuẩn": board.calib · 0.05 mm/px · lệch 0.000000 mm
- File .calib hỏng: Error — "File hiệu chuẩn lỗi: Unexpected end while parsing unquoted property name. Path '', line 1, position 6."

## 6. Hiệu chuẩn N điểm (9 vị trí robot, ảnh mark giả lập → Blob → N điểm → Chuyển đổi)

- Nhiễu σ=8, mờ 1: tỉ lệ 0.040002 (thật 0.04) · RMS khớp 0.0007 mm · sai số tọa độ tuyệt đối tại 25 điểm: TB 0.0006 / max 0.0010 mm → ĐẠT (ngưỡng 0.02 mm) · ![](6_npoint_nhieu8.png) (đỏ: tâm Blob tìm được, xanh: vị trí thật)
- Nhiễu σ=0, mờ 0: tỉ lệ 0.040001 (thật 0.04) · RMS khớp 0.0006 mm · sai số tọa độ tuyệt đối tại 25 điểm: TB 0.0005 / max 0.0009 mm → ĐẠT (ngưỡng 0.02 mm) · ![](6_npoint_nhieu0.png) (đỏ: tâm Blob tìm được, xanh: vị trí thật)

## 7. Ánh xạ camera A → B

- 20 điểm: sai số pixel camera B TB 0.000000 / max 0.000000 px
- Không nối camera B: trả tọa độ thực (21.318; 14.196) mm — thật (21.318; 14.196)

