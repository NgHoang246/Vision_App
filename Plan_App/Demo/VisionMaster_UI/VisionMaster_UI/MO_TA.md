# Bộ ảnh giao diện VisionMaster (trích từ DobotVisionStudio User Guide V4.1.2)

Nguồn: DobotVisionStudio User Guide V4.1.2 (2022). Phần mềm này dựa trên VisionMaster 4.1 nên giao diện gần như giống hệt. Đã loại bỏ logo, ảnh cài đặt, ảnh minh họa thuật toán, ảnh camera thuần, Visual Studio/Explorer. Trang ghi trong tên file là số trang trong tài liệu.

## Bố cục cửa sổ chính (theo tài liệu, xem ảnh 01_Giao_dien_chinh/002_*)

| Vùng | Tên | Nội dung |
|---|---|---|
| 1 | Menu Bar | File, Settings, System, Tools, Help |
| 2 | Control Toolbar | Save, Open, Undo, Redo, Lock, Camera Set, Controller Mgmt, Global Variable, Communication, Global Trigger, Global Script, Once, Continuous, Stop, Operation Interface |
| 3 | Tool Box | Cột icon dọc: Acquisition, Location, Measurement, Image Generation, Recognition, Deep Learning, Calibration, Calculation, Image Processing, Color Processing, Defect Detection, Logic Tools, Communication |
| 4 | Flow Process | Canvas kéo thả module, nối dây theo luồng từ trên xuống |
| 5 | Image | Khung hiển thị ảnh và kết quả vẽ chồng |
| 6 | Results | Tab Current Result / History / Help |
| 7 | Status | Flow time, tool time, algorithm time |
| 8 | Flow Toolbar | Thao tác nhanh cho từng flow |
| 9 | Overview | Bản đồ thu nhỏ của luồng |

Mẫu hộp thoại module chung: tiêu đề nền tối, tab **Basic Params / Run Params / Result Show**, nhóm Image Input, ROI Area (Draw/Inherit, Shape, Blind Region, Position Fixture), toggle màu cam, nút **Continue / Execute / Confirm** ở góc dưới phải.

## 1. Giao diện chính (quan trọng nhất)  (52 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `01_Giao_dien_chinh/001_Trang_chao_Welcome_Page_p7.png` | 7 | Trang chào (Welcome Page) | Màn hình khởi động nền tối: 4 ô chọn kiểu giải pháp (General Solution, Location Measure, Defect Detection, Recognition) bên trái; danh sách 'Open Recent' bên phải; ô 'Do not ask again' góc trên. |
| `01_Giao_dien_chinh/002_Man_hinh_chinh_9_vung_p8.png` | 8 | Màn hình chính – 9 vùng | Ảnh tổng thể cửa sổ chính có đánh dấu 9 vùng: menu, control toolbar, hộp công cụ (cột trái), vùng luồng, vùng ảnh, vùng kết quả, thanh trạng thái, flow toolbar, overview. |
| `01_Giao_dien_chinh/003_Menu_File_p9.png` | 9 | Menu File | Menu thả xuống nền tối: Open, Open Recent, Open Example, Save, Save As, Import Process, Exit. |
| `01_Giao_dien_chinh/004_Settings_Authority_p10.png` | 10 | Settings – Authority | Hộp thoại Settings nền sáng, tab dọc bên trái (Authority, Software Set, Solution Set, Run Strategy); bật mã hóa, mật khẩu admin/technician/operator. |
| `01_Giao_dien_chinh/005_Settings_quyen_module_p10.png` | 10 | Settings – quyền module | Cây checkbox chọn module/công cụ mở cho technician (Global Tools, Flow0, các module con). |
| `01_Giao_dien_chinh/006_Settings_Software_Set_p11.png` | 11 | Settings – Software Set | Start-up Settings: Auto Start, Run Interface, File Auto Load, đường dẫn, mật khẩu, Start State; Exit Settings. |
| `01_Giao_dien_chinh/007_Settings_Solution_Set_p12.png` | 12 | Settings – Solution Set | Solution Manager: bảng No./Path/Password/String/Enable; CallBack Set; Auto Save Set. |
| `01_Giao_dien_chinh/008_Dat_mat_khau_solution_p13.png` | 13 | Đặt mật khẩu solution | Hộp thoại lưu file kèm popup 'Set Solution Password'. |
| `01_Giao_dien_chinh/009_Settings_Run_Strategy_p13.png` | 13 | Settings – Run Strategy | Chế độ chạy (Normal Mode), danh sách Process, Thread Count, gán CPU (CPU0..CPU3). |
| `01_Giao_dien_chinh/010_Menu_Tools_p14.png` | 14 | Menu Tools | Menu nền tối: Log, Communication Management, Controller Management, Camera Set. |
| `01_Giao_dien_chinh/011_Calibration_Guide_p15.png` | 15 | Calibration Guide | Hộp thoại hướng dẫn hiệu chuẩn 1 phím: 3 thẻ Static / Dynamic / Mapping Calibration, nút Create. |
| `01_Giao_dien_chinh/012_Calibration_boot_buoc_1_p15.png` | 15 | Calibration boot – bước 1 | Wizard nền tối có thanh bước 1→4 (Communication, Image source, Calibration, Results view); cấu hình thiết bị & tín hiệu trigger. |
| `01_Giao_dien_chinh/013_Calibration_boot_tin_hieu_p16.png` | 16 | Calibration boot – tín hiệu | Bảng tín hiệu giao tiếp: Start/Calibration/End/Teach signal. |
| `01_Giao_dien_chinh/014_Calibration_boot_nhieu_camera_p17.png` | 17 | Calibration boot – nhiều camera | Cấu hình tín hiệu trigger camera chính/phụ, Teach Signal. |
| `01_Giao_dien_chinh/015_Menu_Help_p20.png` | 20 | Menu Help | Menu nền tối: Language, Help, Version, More, Welcome Page. |
| `01_Giao_dien_chinh/016_Keo_tha_cong_cu_vao_luong_p21.png` | 21 | Kéo thả công cụ vào luồng | Cửa sổ chính minh họa thao tác kéo công cụ từ hộp công cụ sang vùng luồng và nối dây. |
| `01_Giao_dien_chinh/017_Hop_thoai_module_Basic_Params_p22.png` | 22 | Hộp thoại module – Basic Params | Mẫu hộp thoại tham số chuẩn: tab Basic Params / Run Params / Result Show; Image Input, ROI Area (Draw/Inherit, Shape, Blind Region, Position Fixture); nút Continue/Execute/Confirm. |
| `01_Giao_dien_chinh/018_Hop_thoai_module_Result_Show_p25.png` | 25 | Hộp thoại module – Result Show | Tab Result Show: Check Result (các toggle kiểm tra), Image Display (icon mắt/bút). |
| `01_Giao_dien_chinh/019_Module_Result_p26.png` | 26 | Module Result | Bảng kết quả module nền tối: cây kết quả, cột Current Result và Global Variable (icon liên kết). |
| `01_Giao_dien_chinh/020_Chon_Global_Variable_p26.png` | 26 | Chọn Global Variable | Hộp thoại chọn biến toàn cục: ô tìm kiếm, bảng Number/Global Variable, phân trang. |
| `01_Giao_dien_chinh/021_Vung_ket_qua_Current_Result_p27.png` | 27 | Vùng kết quả – Current Result | Thanh tab Current Result / History / Help, bảng Number, CenterX, CenterY, Radius, Fit Error. |
| `01_Giao_dien_chinh/022_Vung_ket_qua_History_p27.png` | 27 | Vùng kết quả – History | Bảng lịch sử: Time, Module Data. |
| `01_Giao_dien_chinh/023_Vung_ket_qua_Help_p27.png` | 27 | Vùng kết quả – Help | Tab Help hiển thị mô tả chức năng công cụ. |
| `01_Giao_dien_chinh/024_Menu_chuot_phai_cua_Flow_p28.png` | 28 | Menu chuột phải của Flow | Tab 'Flow1' với nút chạy; menu: Flow Export, Flow Copy, Delete, Run Interval, Stop Process Executed NG (toggle), Rename. |
| `01_Giao_dien_chinh/025_Multi_flow_the_flow_p29.png` | 29 | Multi-flow – thẻ flow | Các thẻ Flow1/Flow2: nút chạy 1 lần/liên tục, số lần chạy, thời gian (ms), toggle bật/tắt màu cam. |
| `01_Giao_dien_chinh/026_Module_Output_Params_p29.png` | 29 | Module Output Params | Hộp thoại tab Output Params / Display Settings: bảng Param, Type, Subscribe; nút + thêm. |
| `01_Giao_dien_chinh/027_Module_Display_Settings_p30.png` | 30 | Module Display Settings | Tab Display Settings: Image Display với Param/Type/Association Relation. |
| `01_Giao_dien_chinh/028_Controller_Management_p32.png` | 32 | Controller Management | Hộp thoại quản lý bộ điều khiển: Device List bên trái (Light-0, Light-1 có toggle), Basic Params / Com Param bên phải. |
| `01_Giao_dien_chinh/029_Global_Variables_p36.png` | 36 | Global Variables | Bảng biến toàn cục: Index, Name, Remark, Type, Current Value, Input Source, Target Output, Initial, Operate; nút Import/Save. |
| `01_Giao_dien_chinh/030_Lien_ket_bien_toan_cuc_p36.png` | 36 | Liên kết biến toàn cục | Bảng kết quả module với cột Global Variable được gán (khung đỏ). |
| `01_Giao_dien_chinh/031_Chon_tham_so_lien_ket_p37.png` | 37 | Chọn tham số liên kết | Hộp thoại 2 cột: cây chọn (Flow1 → Find Circle1 → tham số) và danh sách Target Parameters. |
| `01_Giao_dien_chinh/032_Communication_trong_p38.png` | 38 | Communication – trống | Cửa sổ quản lý giao tiếp: thanh icon dọc trái (Devices, Receive, Send, Heart, Response Config), Device List, Parameter Settings, vùng Receive Data/Send Data. |
| `01_Giao_dien_chinh/033_Communication_TCP_Client_p38.png` | 38 | Communication – TCP Client | Thiết lập TCP Client: Target IP, Target Port, Data upload, AutoReconnect, Receive end char. |
| `01_Giao_dien_chinh/034_Communication_UDP_p39.png` | 39 | Communication – UDP | Thiết lập UDP: Local IP/Port, Target IP/Port. |
| `01_Giao_dien_chinh/035_Communication_Serial_p40.png` | 40 | Communication – Serial | Thiết lập cổng nối tiếp: Port Number, Baudrate, Data Bit, Parity, Stop Bit. |
| `01_Giao_dien_chinh/036_Communication_PLC_Keyence_p41.png` | 41 | Communication – PLC (Keyence) | Popup cấu hình thiết bị PLC: kiểu dữ liệu, địa chỉ, timeout, polling. |
| `01_Giao_dien_chinh/037_Communication_Modbus_p43.png` | 43 | Communication – Modbus | Popup cấu hình Modbus: SlaveMode, ProtocolType, IntType, địa chỉ thanh ghi. |
| `01_Giao_dien_chinh/038_Receive_Event_p44.png` | 44 | Receive Event | Danh sách Event List, Bind Device, Basic Configuration (Delimiter), Output List. |
| `01_Giao_dien_chinh/039_Tao_Receive_Event_p44.png` | 44 | Tạo Receive Event | Popup chọn Process Method / Event Type (Protocol Parse). |
| `01_Giao_dien_chinh/040_Send_Event_p47.png` | 47 | Send Event | Danh sách sự kiện gửi, Bind Device, Params List. |
| `01_Giao_dien_chinh/041_Tao_Send_Event_p47.png` | 47 | Tạo Send Event | Popup chọn Process Method / Event Type (Direct Output). |
| `01_Giao_dien_chinh/042_Heartbeat_p48.png` | 48 | Heartbeat | Bảng heartbeat: Device, Heart Type, Send Content, Time Interval, On/Off. |
| `01_Giao_dien_chinh/043_Response_Settings_p49.png` | 49 | Response Settings | Cấu hình phản hồi: Communication Device, Trigger Character, Flow Control, Camera Response... |
| `01_Giao_dien_chinh/044_Global_Trigger_Event_p50.png` | 50 | Global Trigger – Event | Bảng trigger: Index, Trigger Event, Type, Trigger Configuration, Operate. |
| `01_Giao_dien_chinh/045_Global_Trigger_Params_p51.png` | 51 | Global Trigger – Params | Bảng Parameters List: Index, Name, Type, Target Output, Enter Settings. |
| `01_Giao_dien_chinh/046_Global_Trigger_String_p52.png` | 52 | Global Trigger – String | Bảng trigger theo chuỗi: Index, String, Mode (Exact/Partial Match), Type. |
| `01_Giao_dien_chinh/047_Global_Script_editor_p53.png` | 53 | Global Script editor | Trình soạn C# nền trắng có đánh số dòng; nút Precompile / Execute / Confirm ở dưới. |
| `01_Giao_dien_chinh/048_Add_Assembly_p56.png` | 56 | Add Assembly | Hộp thoại danh sách DLL tham chiếu với nút + Add và nút xóa từng dòng. |
| `01_Giao_dien_chinh/049_Operation_Interface_che_do_sua_p59.png` | 59 | Operation Interface – chế độ sửa | Trình thiết kế giao diện vận hành nền tối: 1 Tool Bar trên, 2 Function (cột icon control trái), 3 Edit Area giữa (khung ảnh, nút chạy, ô NG đỏ), 4 Parameter Area phải. |
| `01_Giao_dien_chinh/050_Operation_Interface_khi_chay_p62.png` | 62 | Operation Interface – khi chạy | Màn hình vận hành: khung ảnh lớn, 2 nút chạy tròn, ô kết quả NG màu đỏ. |
| `01_Giao_dien_chinh/051_Export_Program_p63.png` | 63 | Export Program | Hộp thoại xuất chương trình: Name, Icon (Change), Choose Type (exe), Storage Path, nút Export. |
| `01_Giao_dien_chinh/052_Data_Queue_p64.png` | 64 | Data Queue | Cấu hình hàng đợi: Queue Column number (No., Data Type, Queue Name), Queue Cache Row Number. |

## 4. Phần riêng của Dobot (có thể bỏ qua)  (3 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `04_Rieng_cua_Dobot/001_Dobot_Panel_p65.png` | 65 | Dobot Panel | Giao diện riêng của Dobot (Dobot Panel), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/002_Dobot_Panel_p66.png` | 66 | Dobot Panel | Giao diện riêng của Dobot (Dobot Panel), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/003_Dobot_Panel_p67.png` | 67 | Dobot Panel | Giao diện riêng của Dobot (Dobot Panel), không có trong VisionMaster gốc. |

## 2. Hộp thoại tham số của từng công cụ  (154 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `02_Hop_thoai_cong_cu/01_Thu_nhan_anh/001_Image_Source_p69.png` | 69 | Image Source | Công cụ "Image Source" (nhóm Acquisition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/01_Thu_nhan_anh/002_Multi_image_Acquisition_p71.png` | 71 | Multi-image Acquisition | Công cụ "Multi-image Acquisition" (nhóm Acquisition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/01_Thu_nhan_anh/003_Image_Output_p73.png` | 73 | Image Output | Công cụ "Image Output" (nhóm Acquisition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/01_Thu_nhan_anh/004_Light_Source_p75.png` | 75 | Light Source | Công cụ "Light Source" (nhóm Acquisition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/01_Thu_nhan_anh/005_Light_Source_p75.png` | 75 | Light Source | Công cụ "Light Source" (nhóm Acquisition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/001_Feature_Match_p77.png` | 77 | Feature Match | Công cụ "Feature Match" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/002_Feature_Match_p79.png` | 79 | Feature Match | Công cụ "Feature Match" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/003_Feature_Match_p82.png` | 82 | Feature Match | Công cụ "Feature Match" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/004_Mark_Location_p87.png` | 87 | Mark Location | Công cụ "Mark Location" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/005_Mark_Location_p87.png` | 87 | Mark Location | Công cụ "Mark Location" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/006_Circle_Search_p90.png` | 90 | Circle Search | Công cụ "Circle Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/007_Line_Search_p93.png` | 93 | Line Search | Công cụ "Line Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/008_Blob_Analysis_p94.png` | 94 | Blob Analysis | Công cụ "Blob Analysis" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/009_Caliper_p98.png` | 98 | Caliper | Công cụ "Caliper" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/010_Edge_Search_p100.png` | 100 | Edge Search | Công cụ "Edge Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/011_Position_Correction_p103.png` | 103 | Position Correction | Công cụ "Position Correction" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/012_Rect_Search_p104.png` | 104 | Rect Search | Công cụ "Rect Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/013_Peak_Search_p105.png` | 105 | Peak Search | Công cụ "Peak Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/014_Edge_Intersection_p106.png` | 106 | Edge Intersection | Công cụ "Edge Intersection" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/015_Quadrilateral_Search_p108.png` | 108 | Quadrilateral Search | Công cụ "Quadrilateral Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/016_Quadrilateral_Search_p109.png` | 109 | Quadrilateral Search | Công cụ "Quadrilateral Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/017_Multi_line_Search_p110.png` | 110 | Multi-line Search | Công cụ "Multi-line Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/018_Multi_line_Search_p110.png` | 110 | Multi-line Search | Công cụ "Multi-line Search" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/019_Blob_Label_Analysis_p112.png` | 112 | Blob Label Analysis | Công cụ "Blob Label Analysis" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/020_Path_Extraction_p114.png` | 114 | Path Extraction | Công cụ "Path Extraction" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/021_Path_Extraction_p115.png` | 115 | Path Extraction | Công cụ "Path Extraction" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/022_Find_Angle_Bisector_p117.png` | 117 | Find Angle Bisector | Công cụ "Find Angle Bisector" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/023_Find_Median_Line_p118.png` | 118 | Find Median Line | Công cụ "Find Median Line" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/024_Calculate_Parallel_Lines_p119.png` | 119 | Calculate Parallel Lines | Công cụ "Calculate Parallel Lines" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/025_Calculate_Parallel_Lines_p120.png` | 120 | Calculate Parallel Lines | Công cụ "Calculate Parallel Lines" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/026_Calculate_Parallel_Lines_p121.png` | 121 | Calculate Parallel Lines | Công cụ "Calculate Parallel Lines" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/027_Find_Vertical_Line_p122.png` | 122 | Find Vertical Line | Công cụ "Find Vertical Line" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/02_Dinh_vi/028_Find_Vertical_Line_p123.png` | 123 | Find Vertical Line | Công cụ "Find Vertical Line" (nhóm Location): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/001_L2C_Measure_p124.png` | 124 | L2C Measure | Công cụ "L2C Measure" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/002_L2C_Measure_p124.png` | 124 | L2C Measure | Công cụ "L2C Measure" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/003_L2C_Measure_p125.png` | 125 | L2C Measure | Công cụ "L2C Measure" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/004_L2L_C2C_Measure_p128.png` | 128 | L2L, C2C Measure | Công cụ "L2L, C2C Measure" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/005_Intensity_Measure_p129.png` | 129 | Intensity Measure | Công cụ "Intensity Measure" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/006_Edge_Distance_p130.png` | 130 | Edge Distance | Công cụ "Edge Distance" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/007_Edge_Distance_p131.png` | 131 | Edge Distance | Công cụ "Edge Distance" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/03_Do_luong/008_Histogram_p132.png` | 132 | Histogram | Công cụ "Histogram" (nhóm Measurement): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/04_Tao_hinh_hoc/001_Circle_Fit_and_Line_Fit_p133.png` | 133 | Circle Fit and Line Fit | Công cụ "Circle Fit and Line Fit" (nhóm Image Generation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/04_Tao_hinh_hoc/002_Geometry_Generation_p134.png` | 134 | Geometry Generation | Công cụ "Geometry Generation" (nhóm Image Generation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/001_Recognition_p135.png` | 135 | Recognition | Công cụ "Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/002_2D_BCR_Recognition_p136.png` | 136 | 2D BCR Recognition | Công cụ "2D BCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/003_2D_BCR_Recognition_p136.png` | 136 | 2D BCR Recognition | Công cụ "2D BCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/004_OCR_Recognition_p138.png` | 138 | OCR Recognition | Công cụ "OCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/005_OCR_Recognition_p140.png` | 140 | OCR Recognition | Công cụ "OCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/006_OCR_Recognition_p141.png` | 141 | OCR Recognition | Công cụ "OCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/007_OCR_Recognition_p141.png` | 141 | OCR Recognition | Công cụ "OCR Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/008_DL_Character_Recognition_p142.png` | 142 | DL Character Recognition | Công cụ "DL Character Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/009_DL_Character_Recognition_p143.png` | 143 | DL Character Recognition | Công cụ "DL Character Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/010_DL_Character_Recognition_p143.png` | 143 | DL Character Recognition | Công cụ "DL Character Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/011_DL_Code_Reading_p144.png` | 144 | DL Code Reading | Công cụ "DL Code Reading" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/012_DL_Code_Reading_p144.png` | 144 | DL Code Reading | Công cụ "DL Code Reading" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/013_DL_Character_Location_p146.png` | 146 | DL Character Location | Công cụ "DL Character Location" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/05_Nhan_dang/014_DL_Single_Character_Recognition_p147.png` | 147 | DL Single Character Recognition | Công cụ "DL Single Character Recognition" (nhóm Recognition): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/001_Deep_Learning_p148.png` | 148 | Deep Learning | Công cụ "Deep Learning" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/002_DL_Image_Segmentation_p149.png` | 149 | DL Image Segmentation | Công cụ "DL Image Segmentation" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/003_DL_Object_Detection_p151.png` | 151 | DL Object Detection | Công cụ "DL Object Detection" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/004_DL_Object_Detection_p151.png` | 151 | DL Object Detection | Công cụ "DL Object Detection" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/005_DL_Image_Retrieval_p152.png` | 152 | DL Image Retrieval | Công cụ "DL Image Retrieval" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/006_DL_Image_Retrieval_p153.png` | 153 | DL Image Retrieval | Công cụ "DL Image Retrieval" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/007_DL_Image_Retrieval_p154.png` | 154 | DL Image Retrieval | Công cụ "DL Image Retrieval" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/008_DL_Anomaly_Detection_p155.png` | 155 | DL Anomaly Detection | Công cụ "DL Anomaly Detection" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/009_DL_Anomaly_Detection_p155.png` | 155 | DL Anomaly Detection | Công cụ "DL Anomaly Detection" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/06_Deep_Learning/010_DL_Instance_Segmentation_p156.png` | 156 | DL Instance Segmentation | Công cụ "DL Instance Segmentation" (nhóm Deep Learning): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/001_Camera_Mapping_p157.png` | 157 | Camera Mapping | Công cụ "Camera Mapping" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/002_Camera_Mapping_p158.png` | 158 | Camera Mapping | Công cụ "Camera Mapping" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/003_CalibBoard_Calibration_p160.png` | 160 | CalibBoard Calibration | Công cụ "CalibBoard Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/004_N_Point_Calibration_p163.png` | 163 | N-Point Calibration | Công cụ "N-Point Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/005_N_Point_Calibration_p163.png` | 163 | N-Point Calibration | Công cụ "N-Point Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/006_Distortion_Calibration_p168.png` | 168 | Distortion Calibration | Công cụ "Distortion Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/007_Mapping_Calibration_p169.png` | 169 | Mapping Calibration | Công cụ "Mapping Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/008_N_Image_Calibration_p172.png` | 172 | N-Image Calibration | Công cụ "N-Image Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/07_Hieu_chuan/009_Load_Calibration_p174.png` | 174 | Load Calibration | Công cụ "Load Calibration" (nhóm Calibration): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/001_Single_Point_Alignment_p175.png` | 175 | Single Point Alignment | Công cụ "Single Point Alignment" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/002_Calculate_Rotation_p176.png` | 176 | Calculate Rotation | Công cụ "Calculate Rotation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/003_Calculate_Rotation_p177.png` | 177 | Calculate Rotation | Công cụ "Calculate Rotation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/004_Point_Set_Alignment_p178.png` | 178 | Point Set Alignment | Công cụ "Point Set Alignment" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/005_Calibration_Transformation_p179.png` | 179 | Calibration Transformation | Công cụ "Calibration Transformation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/006_Calibration_Transformation_p180.png` | 180 | Calibration Transformation | Công cụ "Calibration Transformation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/007_Scale_Transformation_p181.png` | 181 | Scale Transformation | Công cụ "Scale Transformation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/008_Line_Alignment_p182.png` | 182 | Line Alignment | Công cụ "Line Alignment" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/009_Variable_Calculation_p183.png` | 183 | Variable Calculation | Công cụ "Variable Calculation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/08_Tinh_toan/010_Variable_Calculation_p184.png` | 184 | Variable Calculation | Công cụ "Variable Calculation" (nhóm Calculation): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/001_Image_Combination_p186.png` | 186 | Image Combination | Công cụ "Image Combination" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/002_Image_Morphology_p187.png` | 187 | Image Morphology | Công cụ "Image Morphology" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/003_Image_Binarization_p190.png` | 190 | Image Binarization | Công cụ "Image Binarization" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/004_Image_Filter_p191.png` | 191 | Image Filter | Công cụ "Image Filter" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/005_Image_Computing_p193.png` | 193 | Image Computing | Công cụ "Image Computing" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/006_Distortion_Correction_p194.png` | 194 | Distortion Correction | Công cụ "Distortion Correction" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/007_Image_Clarity_p195.png` | 195 | Image Clarity | Công cụ "Image Clarity" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/008_Shade_Correction_p197.png` | 197 | Shade Correction | Công cụ "Shade Correction" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/009_Ring_Expansion_p198.png` | 198 | Ring Expansion | Công cụ "Ring Expansion" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/010_Frame_Mean_p200.png` | 200 | Frame Mean | Công cụ "Frame Mean" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/011_Image_Normalization_p201.png` | 201 | Image Normalization | Công cụ "Image Normalization" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/012_Image_Stitch_p205.png` | 205 | Image Stitch | Công cụ "Image Stitch" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/013_Image_Stitch_p205.png` | 205 | Image Stitch | Công cụ "Image Stitch" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/014_Image_Stitch_p206.png` | 206 | Image Stitch | Công cụ "Image Stitch" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/09_Xu_ly_anh/015_Multiple_Images_Fusion_p208.png` | 208 | Multiple Images Fusion | Công cụ "Multiple Images Fusion" (nhóm Image Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/001_Color_Extraction_p209.png` | 209 | Color Extraction | Công cụ "Color Extraction" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/002_Color_Extraction_p210.png` | 210 | Color Extraction | Công cụ "Color Extraction" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/003_Color_Extraction_p210.png` | 210 | Color Extraction | Công cụ "Color Extraction" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/004_Color_Extraction_p211.png` | 211 | Color Extraction | Công cụ "Color Extraction" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/005_Color_Extraction_p212.png` | 212 | Color Extraction | Công cụ "Color Extraction" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/006_Color_Measurement_p213.png` | 213 | Color Measurement | Công cụ "Color Measurement" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/007_Color_Measurement_p213.png` | 213 | Color Measurement | Công cụ "Color Measurement" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/008_Color_Transformation_p214.png` | 214 | Color Transformation | Công cụ "Color Transformation" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/10_Xu_ly_mau/009_Color_Recognition_p215.png` | 215 | Color Recognition | Công cụ "Color Recognition" (nhóm Color Processing): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/001_OCV_p216.png` | 216 | OCV | Công cụ "OCV" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/002_OCV_p217.png` | 217 | OCV | Công cụ "OCV" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/003_OCV_p218.png` | 218 | OCV | Công cụ "OCV" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/004_OCV_p219.png` | 219 | OCV | Công cụ "OCV" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/005_OCV_p220.png` | 220 | OCV | Công cụ "OCV" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/006_Arc_Edge_Defect_Detection_p222.png` | 222 | Arc Edge Defect Detection | Công cụ "Arc Edge Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/007_Linear_Edge_Defect_Detection_p223.png` | 223 | Linear Edge Defect Detection | Công cụ "Linear Edge Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/008_Arc_Pair_Defect_Detection_p224.png` | 224 | Arc-Pair Defect Detection | Công cụ "Arc-Pair Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/009_Line_Pair_Defect_Detection_p225.png` | 225 | Line-Pair Defect Detection | Công cụ "Line-Pair Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/010_Edge_Pair_Group_Defect_Detection_p226.png` | 226 | Edge Pair Group Defect Detection | Công cụ "Edge Pair Group Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/011_Edge_Model_Defect_Detection_p227.png` | 227 | Edge Model Defect Detection | Công cụ "Edge Model Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/012_Edge_Model_Defect_Detection_p227.png` | 227 | Edge Model Defect Detection | Công cụ "Edge Model Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/013_Edge_Model_Defect_Detection_p228.png` | 228 | Edge Model Defect Detection | Công cụ "Edge Model Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/014_Edge_Pair_Model_Defect_Detection_p229.png` | 229 | Edge Pair Model Defect Detection | Công cụ "Edge Pair Model Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/015_Edge_Pair_Model_Defect_Detection_p229.png` | 229 | Edge Pair Model Defect Detection | Công cụ "Edge Pair Model Defect Detection" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/016_Defect_Contrast_p230.png` | 230 | Defect Contrast | Công cụ "Defect Contrast" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/017_Defect_Contrast_p231.png` | 231 | Defect Contrast | Công cụ "Defect Contrast" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/11_Phat_hien_loi/018_Defect_Contrast_p232.png` | 232 | Defect Contrast | Công cụ "Defect Contrast" (nhóm Defect Detection): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/001_Condition_Detection_p233.png` | 233 | Condition Detection | Công cụ "Condition Detection" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/002_Condition_Detection_p233.png` | 233 | Condition Detection | Công cụ "Condition Detection" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/003_Branch_p234.png` | 234 | Branch | Công cụ "Branch" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/004_Branch_String_p235.png` | 235 | Branch String | Công cụ "Branch String" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/005_Branch_String_p235.png` | 235 | Branch String | Công cụ "Branch String" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/006_Save_Text_p236.png` | 236 | Save Text | Công cụ "Save Text" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/007_Logic_p237.png` | 237 | Logic | Công cụ "Logic" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/008_Logic_p237.png` | 237 | Logic | Công cụ "Logic" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/009_Format_p238.png` | 238 | Format | Công cụ "Format" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/010_Script_p240.png` | 240 | Script | Công cụ "Script" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/011_Script_p241.png` | 241 | Script | Công cụ "Script" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/012_Group_p248.png` | 248 | Group | Công cụ "Group" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/013_Group_p249.png` | 249 | Group | Công cụ "Group" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/014_Group_p250.png` | 250 | Group | Công cụ "Group" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/015_Group_p251.png` | 251 | Group | Công cụ "Group" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/016_Group_p251.png` | 251 | Group | Công cụ "Group" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/017_Time_Consuming_p252.png` | 252 | Time Consuming | Công cụ "Time Consuming" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/018_Data_Set_p253.png` | 253 | Data Set | Công cụ "Data Set" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/019_Data_Set_p254.png` | 254 | Data Set | Công cụ "Data Set" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/12_Cong_cu_logic/020_Data_Set_p254.png` | 254 | Data Set | Công cụ "Data Set" (nhóm Logic Tools): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/001_Send_Data_p255.png` | 255 | Send Data | Công cụ "Send Data" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/002_Camera_IO_Communication_p256.png` | 256 | Camera IO Communication | Công cụ "Camera IO Communication" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/003_Protocol_Parsing_p257.png` | 257 | Protocol Parsing | Công cụ "Protocol Parsing" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/004_Protocol_Parsing_p258.png` | 258 | Protocol Parsing | Công cụ "Protocol Parsing" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/005_Protocol_Parsing_p258.png` | 258 | Protocol Parsing | Công cụ "Protocol Parsing" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |
| `02_Hop_thoai_cong_cu/13_Giao_tiep/006_Protocol_Assembly_p259.png` | 259 | Protocol Assembly | Công cụ "Protocol Assembly" (nhóm Communication): hộp thoại tham số và/hoặc cảnh luồng + khung ảnh khi chạy. |

## 4. Phần riêng của Dobot (có thể bỏ qua)  (14 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `04_Rieng_cua_Dobot/004_Moving_to_a_Point_p260.png` | 260 | Moving to a Point | Giao diện riêng của Dobot (Moving to a Point), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/005_Moving_to_a_Point_p260.png` | 260 | Moving to a Point | Giao diện riêng của Dobot (Moving to a Point), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/006_Moving_to_a_Point_p261.png` | 261 | Moving to a Point | Giao diện riêng của Dobot (Moving to a Point), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/007_Moving_to_a_Point_p261.png` | 261 | Moving to a Point | Giao diện riêng của Dobot (Moving to a Point), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/008_Home_Calibration_p263.png` | 263 | Home Calibration | Giao diện riêng của Dobot (Home Calibration), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/009_Home_Calibration_p263.png` | 263 | Home Calibration | Giao diện riêng của Dobot (Home Calibration), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/010_Gripper_Switch_p264.png` | 264 | Gripper Switch | Giao diện riêng của Dobot (Gripper Switch), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/011_I_O_Multiplexing_p265.png` | 265 | I/O Multiplexing | Giao diện riêng của Dobot (I/O Multiplexing), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/012_I_O_Multiplexing_p265.png` | 265 | I/O Multiplexing | Giao diện riêng của Dobot (I/O Multiplexing), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/013_I_O_Multiplexing_p266.png` | 266 | I/O Multiplexing | Giao diện riêng của Dobot (I/O Multiplexing), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/014_I_O_Output_p267.png` | 267 | I/O Output | Giao diện riêng của Dobot (I/O Output), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/015_I_O_Input_p268.png` | 268 | I/O Input | Giao diện riêng của Dobot (I/O Input), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/016_I_O_Input_p268.png` | 268 | I/O Input | Giao diện riêng của Dobot (I/O Input), không có trong VisionMaster gốc. |
| `04_Rieng_cua_Dobot/017_I_O_Input_p269.png` | 269 | I/O Input | Giao diện riêng của Dobot (I/O Input), không có trong VisionMaster gốc. |

## 3. Ví dụ dựng luồng hoàn chỉnh  (48 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `03_Vi_du_luong/Location_for_USB_Hole/001_Location_for_USB_Hole_p271.png` | 271 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Location_for_USB_Hole/002_Location_for_USB_Hole_p271.png` | 271 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Location_for_USB_Hole/003_Location_for_USB_Hole_p272.png` | 272 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Location_for_USB_Hole/004_Location_for_USB_Hole_p273.png` | 273 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Location_for_USB_Hole/005_Location_for_USB_Hole_p273.png` | 273 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Location_for_USB_Hole/006_Location_for_USB_Hole_p273.png` | 273 | Location for USB Hole | Ví dụ "Location for USB Hole" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/001_Detection_for_Detective_Metal_p274.png` | 274 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/002_Detection_for_Detective_Metal_p275.png` | 275 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/003_Detection_for_Detective_Metal_p276.png` | 276 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/004_Detection_for_Detective_Metal_p276.png` | 276 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/005_Detection_for_Detective_Metal_p277.png` | 277 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/006_Detection_for_Detective_Metal_p277.png` | 277 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/007_Detection_for_Detective_Metal_p278.png` | 278 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Detection_for_Detective_Metal/008_Detection_for_Detective_Metal_p278.png` | 278 | Detection for Detective Metal | Ví dụ "Detection for Detective Metal" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Distance_Detection/001_Distance_Detection_p279.png` | 279 | Distance Detection | Ví dụ "Distance Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Distance_Detection/002_Distance_Detection_p280.png` | 280 | Distance Detection | Ví dụ "Distance Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Distance_Detection/003_Distance_Detection_p281.png` | 281 | Distance Detection | Ví dụ "Distance Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Loop_Function/001_Loop_Function_p282.png` | 282 | Loop Function | Ví dụ "Loop Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Loop_Function/002_Loop_Function_p283.png` | 283 | Loop Function | Ví dụ "Loop Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Loop_Function/003_Loop_Function_p283.png` | 283 | Loop Function | Ví dụ "Loop Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Script_Function/001_Script_Function_p284.png` | 284 | Script Function | Ví dụ "Script Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Script_Function/002_Script_Function_p285.png` | 285 | Script Function | Ví dụ "Script Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Script_Function/003_Script_Function_p286.png` | 286 | Script Function | Ví dụ "Script Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Script_Function/004_Script_Function_p286.png` | 286 | Script Function | Ví dụ "Script Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Script_Function/005_Script_Function_p287.png` | 287 | Script Function | Ví dụ "Script Function" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/001_Medicine_Bottle_Detection_p289.png` | 289 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/002_Medicine_Bottle_Detection_p290.png` | 290 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/003_Medicine_Bottle_Detection_p290.png` | 290 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/004_Medicine_Bottle_Detection_p291.png` | 291 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/005_Medicine_Bottle_Detection_p291.png` | 291 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/006_Medicine_Bottle_Detection_p292.png` | 292 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/007_Medicine_Bottle_Detection_p293.png` | 293 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/008_Medicine_Bottle_Detection_p293.png` | 293 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Medicine_Bottle_Detection/009_Medicine_Bottle_Detection_p294.png` | 294 | Medicine Bottle Detection | Ví dụ "Medicine Bottle Detection" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Multi_Flow_Communication/001_Multi_Flow_Communication_p296.png` | 296 | Multi-Flow Communication | Ví dụ "Multi-Flow Communication" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Multi_Flow_Communication/002_Multi_Flow_Communication_p296.png` | 296 | Multi-Flow Communication | Ví dụ "Multi-Flow Communication" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Multi_Flow_Communication/003_Multi_Flow_Communication_p297.png` | 297 | Multi-Flow Communication | Ví dụ "Multi-Flow Communication" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Multi_Flow_Communication/004_Multi_Flow_Communication_p298.png` | 298 | Multi-Flow Communication | Ví dụ "Multi-Flow Communication" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Multi_Flow_Communication/005_Multi_Flow_Communication_p298.png` | 298 | Multi-Flow Communication | Ví dụ "Multi-Flow Communication" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Communication_Trigger_Flow/001_Communication_Trigger_Flow_p299.png` | 299 | Communication Trigger Flow | Ví dụ "Communication Trigger Flow" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Communication_Trigger_Flow/002_Communication_Trigger_Flow_p300.png` | 300 | Communication Trigger Flow | Ví dụ "Communication Trigger Flow" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Communication_Trigger_Flow/003_Communication_Trigger_Flow_p301.png` | 301 | Communication Trigger Flow | Ví dụ "Communication Trigger Flow" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Communication_Trigger_Flow/004_Communication_Trigger_Flow_p301.png` | 301 | Communication Trigger Flow | Ví dụ "Communication Trigger Flow" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Communication_Trigger_Flow/005_Communication_Trigger_Flow_p302.png` | 302 | Communication Trigger Flow | Ví dụ "Communication Trigger Flow" (Cases): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Robot_Calibration/001_Robot_Calibration_p305.png` | 305 | Robot Calibration | Ví dụ "Robot Calibration" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Robot_Calibration/002_Robot_Calibration_p305.png` | 305 | Robot Calibration | Ví dụ "Robot Calibration" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Robot_Calibration/003_Robot_Calibration_p306.png` | 306 | Robot Calibration | Ví dụ "Robot Calibration" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Robot_Calibration/004_Robot_Calibration_p306.png` | 306 | Robot Calibration | Ví dụ "Robot Calibration" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |

## 4. Phần riêng của Dobot (có thể bỏ qua)  (1 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `04_Rieng_cua_Dobot/018_Robot_Calibration_p308.png` | 308 | Robot Calibration | Giao diện riêng của Dobot (Robot Calibration), không có trong VisionMaster gốc. |

## 3. Ví dụ dựng luồng hoàn chỉnh  (62 ảnh)

| File | Trang | Tên | Mô tả |
|---|---|---|---|
| `03_Vi_du_luong/Color_Sorting/001_Color_Sorting_p309.png` | 309 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/002_Color_Sorting_p309.png` | 309 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/003_Color_Sorting_p312.png` | 312 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/004_Color_Sorting_p313.png` | 313 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/005_Color_Sorting_p314.png` | 314 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/006_Color_Sorting_p315.png` | 315 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/007_Color_Sorting_p316.png` | 316 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/008_Color_Sorting_p316.png` | 316 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/009_Color_Sorting_p317.png` | 317 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/010_Color_Sorting_p318.png` | 318 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/011_Color_Sorting_p318.png` | 318 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Color_Sorting/012_Color_Sorting_p319.png` | 319 | Color Sorting | Ví dụ "Color Sorting" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/001_Character_Defect_Detection_p320.png` | 320 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/002_Character_Defect_Detection_p321.png` | 321 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/003_Character_Defect_Detection_p323.png` | 323 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/004_Character_Defect_Detection_p324.png` | 324 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/005_Character_Defect_Detection_p324.png` | 324 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/006_Character_Defect_Detection_p325.png` | 325 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/007_Character_Defect_Detection_p325.png` | 325 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/008_Character_Defect_Detection_p326.png` | 326 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/009_Character_Defect_Detection_p327.png` | 327 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/010_Character_Defect_Detection_p327.png` | 327 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/011_Character_Defect_Detection_p328.png` | 328 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/012_Character_Defect_Detection_p328.png` | 328 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/013_Character_Defect_Detection_p329.png` | 329 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/014_Character_Defect_Detection_p329.png` | 329 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/015_Character_Defect_Detection_p330.png` | 330 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/016_Character_Defect_Detection_p330.png` | 330 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/017_Character_Defect_Detection_p331.png` | 331 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/018_Character_Defect_Detection_p332.png` | 332 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Character_Defect_Detection/019_Character_Defect_Detection_p332.png` | 332 | Character Defect Detection | Ví dụ "Character Defect Detection" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/001_Diameter_Measurement_p336.png` | 336 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/002_Diameter_Measurement_p338.png` | 338 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/003_Diameter_Measurement_p339.png` | 339 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/004_Diameter_Measurement_p339.png` | 339 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/005_Diameter_Measurement_p340.png` | 340 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/006_Diameter_Measurement_p340.png` | 340 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/007_Diameter_Measurement_p341.png` | 341 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/008_Diameter_Measurement_p342.png` | 342 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Diameter_Measurement/009_Diameter_Measurement_p342.png` | 342 | Diameter Measurement | Ví dụ "Diameter Measurement" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/001_Rectangle_Template_Match_p347.png` | 347 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/002_Rectangle_Template_Match_p349.png` | 349 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/003_Rectangle_Template_Match_p350.png` | 350 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/004_Rectangle_Template_Match_p351.png` | 351 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/005_Rectangle_Template_Match_p352.png` | 352 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/006_Rectangle_Template_Match_p352.png` | 352 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/007_Rectangle_Template_Match_p353.png` | 353 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/008_Rectangle_Template_Match_p353.png` | 353 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/009_Rectangle_Template_Match_p354.png` | 354 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/010_Rectangle_Template_Match_p354.png` | 354 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/011_Rectangle_Template_Match_p355.png` | 355 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/012_Rectangle_Template_Match_p355.png` | 355 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/013_Rectangle_Template_Match_p356.png` | 356 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/014_Rectangle_Template_Match_p356.png` | 356 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/015_Rectangle_Template_Match_p357.png` | 357 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Rectangle_Template_Match/016_Rectangle_Template_Match_p357.png` | 357 | Rectangle Template Match | Ví dụ "Rectangle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/001_Circle_Template_Match_p358.png` | 358 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/002_Circle_Template_Match_p358.png` | 358 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/003_Circle_Template_Match_p362.png` | 362 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/004_Circle_Template_Match_p363.png` | 363 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/005_Circle_Template_Match_p364.png` | 364 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
| `03_Vi_du_luong/Circle_Template_Match/006_Circle_Template_Match_p366.png` | 366 | Circle Template Match | Ví dụ "Circle Template Match" (Dobot Magician Demo): các bước dựng luồng, hộp thoại tham số, kết quả. |
