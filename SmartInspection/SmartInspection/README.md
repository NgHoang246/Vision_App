# SmartInspection

Phần mềm kiểm tra OK/NG nhiều vị trí: camera MVS (Hikrobot) + Cognex VisionPro ToolBlock.
Mọi thứ cài trên phần mềm (nút **CÀI ĐẶT**), không cần sửa code khi đổi dự án.

## Build
- Visual Studio 2019+ / .NET Framework 4.8, cấu hình **x64**.
- Cần cài: VisionPro (`C:\Program Files (x86)\Cognex\VisionPro\ReferencedAssemblies`) và MVS (`C:\Program Files (x86)\MVS\Development\DotNet\AnyCpu`).
  Đường dẫn khác thì sửa `VisionProDir` / `MvsDir` trong `SmartInspection.csproj`.

## Các bước cài cho 1 dự án mới
1. **Camera**: Thêm camera → *Quét camera* → chọn Serial. Có chế độ *Mô phỏng* (lấy ảnh từ thư mục) để chạy thử không cần camera.
2. **Điểm kiểm tra**: mỗi điểm = 1 camera + 1 ToolBlock (.vpp) + exposure/gain riêng + cách phán định:
   - `RunStatus` của ToolBlock, hoặc 1 Output bool (`Result`), hoặc giới hạn Min/Max các Output, hoặc kết hợp.
   - *Sửa ToolBlock...* mở CogToolBlockEditV2 ngay trong phần mềm; *Đọc Output từ ToolBlock* tự thêm các Output.
3. **Log Excel**: tên file (`{recipe}_{yyyy}{MM}{dd}`), tên sheet, tiêu đề, chữ OK/NG, ghi 1 dòng/chu kỳ hoặc 1 dòng/điểm,
   và bảng cột tự do: tên cột, nguồn dữ liệu (ngày giờ, kết quả, giá trị Output, bộ đếm, hằng số...), điểm, định dạng số, độ rộng.
   *Xem trước Excel* để mở file mẫu.
4. **PLC (Modbus TCP)**: PLC ghi mã điểm vào thanh ghi Trigger (mã *chạy tất cả* mặc định 99) → PC ghi Status=1, chụp,
   ghi kết quả từng điểm / lần chạy / chu kỳ (1=OK, 2=NG), Status=2, xóa Trigger. Địa chỉ đều cài được.
5. **Chung / Recipe**: ngôn ngữ (Tiếng Việt / English, áp dụng khi khởi động lại), thư mục dữ liệu, số ngày giữ ảnh,
   tạo recipe mới bằng cách copy recipe hiện tại.

## Đa ngôn ngữ
Mỗi chuỗi giao diện ghi cả 2 thứ tiếng tại chỗ dùng: `L.T("Tiếng Việt", "English")`, `L.F(...)` cho chuỗi có tham số,
và `[LocDisplayName]`, `[LocCategory]`, `[LocDescription]` cho ô thuộc tính (xem `Core/Lang.cs`).

## Dữ liệu
```
<Thư mục dữ liệu>\Recipes\<recipe>\recipe.xml + *.vpp
<Thư mục dữ liệu>\Logs\*.xlsx         (nhật ký an toàn: Logs\_data\*.csv)
<Thư mục dữ liệu>\Images\yyyyMMdd\<recipe>\<điểm>\OK|NG\
<thư mục exe>\Config\AppConfig.xml, SystemLog\
```
Nếu file Excel đang mở, dữ liệu vẫn được lưu vào nhật ký và tự ghi lại vào .xlsx khi file được đóng.

## Thao tác màn hình chính
- Chuột phải vào ô điểm: chụp, chạy bằng ảnh từ file, Live, sửa ToolBlock, lưu ảnh. Double-click tiêu đề ô để phóng to.
- **F5** / *CHẠY TẤT CẢ*: chạy lần lượt mọi điểm. **AUTO**: lắng nghe PLC, khóa thao tác tay.
