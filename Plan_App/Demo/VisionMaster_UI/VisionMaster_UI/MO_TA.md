# Mô tả giao diện VisionMaster (bản chữ, không cần ảnh)

Nguồn: DobotVisionStudio User Guide V4.1.2 (2022-06-08). DobotVisionStudio là VisionMaster 4.1 của Hikrobot đổi nhãn, nên bố cục, hộp thoại và cách thao tác giống hệt VisionMaster. Tài liệu này tả lại bằng chữ toàn bộ các màn hình trước đây chỉ có trong bộ ảnh: bố cục, vị trí từng nút, tên trường, giá trị mặc định thấy được, màu sắc và hành vi. Số trang ghi trong ngoặc là trang của tài liệu gốc.

Quy ước chung về giao diện:

- Cửa sổ chính và phần lớn cửa sổ con dùng **nền tối** (xám than, khoảng #2B2B2B–#333333), chữ trắng / xám nhạt, **màu nhấn cam** (nút đang chọn, công tắc đang bật, viền thẻ được chọn, số bước trong wizard).
- Một số hộp thoại cấu hình hệ thống (Settings, Permission, Create One-click Calibration Guide) dùng **nền sáng** (xám rất nhạt), thanh tiêu đề đen, nút **Confirm** xám ở góc dưới phải.
- Công tắc bật / tắt (toggle) là dạng viên thuốc: tắt = xám, bật = cam, núm tròn trắng.
- Mọi hộp thoại có nút **×** đóng ở góc trên phải thanh tiêu đề.

---

## 1. Giao diện chính

### 1.1 Trang chào – Welcome Page (tr. 7)

Cửa sổ không viền, nền tối có vân chéo mờ.

- **Góc trên trái:** logo hãng và số phiên bản nhỏ bên dưới ("v4.1.0").
- **Góc trên phải:** ô tích **"Do not ask again"** (tích vào thì lần sau mở thẳng màn hình chính) và nút **×** đóng.
- **Nửa trái:** lưới 2 × 2 thẻ chọn kiểu giải pháp. Mỗi thẻ là hình chữ nhật xám đậm, có hình minh họa nét cam mờ ở góc phải trên, tên in đậm trắng ở giữa dưới và một dòng mô tả nhỏ màu xám:
  - **General Solution** – "New Solution" (giải pháp trống, gồm cả ba loại bên dưới).
  - **Location Measure** – "Design by Measure Tools".
  - **Defect Detection** – "Detect Defects".
  - **Recognition** – "Design by Recognition Tools".
  - Thẻ đang được trỏ / chọn có **viền cam** và nền sáng hơn một chút.
- **Nửa phải:** tiêu đề **"Open Recent"** (có vạch cam đứng bên trái chữ) và biểu tượng thư mục để mở giải pháp khác. Bên dưới là danh sách giải pháp gần đây, mỗi dòng gồm tên file bên trái (ví dụ "TemplateMatchi…", "DefectDetection…") và thời gian bên phải ("Just Now", "2Days").
- Dải dưới cùng để trống, màu tối hơn.

### 1.2 Màn hình chính – 9 vùng (tr. 8)

Cửa sổ phóng to, nền tối. Bố cục từ trên xuống, từ trái sang:

1. **Thanh menu (vùng 1):** dòng trên cùng, cạnh logo nhỏ của hãng: **File, Settings, Tools, System, Help**. Góc phải có các nút cửa sổ (thu nhỏ, phóng to, đóng) và biểu tượng tài khoản.
2. **Thanh công cụ điều khiển (vùng 2):** dòng ngay dưới menu, một hàng biểu tượng trắng nhỏ không chữ: Lưu, Mở, Hoàn tác, Làm lại, Khóa, Camera, Bộ điều khiển, Biến toàn cục, Giao tiếp, Trigger toàn cục, Script toàn cục, Chạy 1 lần, Chạy liên tục, Dừng, Giao diện vận hành. Bên phải là đường dẫn / tên giải pháp đang mở.
3. **Hộp công cụ (vùng 3):** cột biểu tượng dọc rất hẹp sát mép trái, mỗi biểu tượng là một nhóm công cụ (Thu nhận ảnh, Định vị, Đo lường, Tạo hình học, Nhận dạng, Học sâu, Hiệu chuẩn, Tính toán, Xử lý ảnh, Xử lý màu, Phát hiện lỗi, Logic, Giao tiếp). Rê chuột / bấm vào một nhóm thì bung ra **bảng nổi** cạnh cột: tiêu đề nhóm (ví dụ "Locating") và lưới 3 cột các công cụ, mỗi công cụ là biểu tượng nhỏ màu cam kèm tên rút gọn bên dưới ("High Pre…", "Fast Match", "Gray Mat…", "Mark Loc…", "Circle Fi…", "Line Find…", "Blob Anal…", "Caliper", "Edge Fin…", "Position F…", "Rectangle…", "Peak Find…", "Edge Inte…", "Parallel Li…", "Quadrilat…", "Line Grou…", "Multi Line…", "Blob Labe…", "Path Extra…", "Circle Fit…", "Find Angl…", "Find Midl…", "Calculate…", "Find Vert…"). Trỏ vào công cụ thì hiện chú thích tên đầy đủ.
4. **Vùng luồng (vùng 4):** khoảng giữa trái, nền tối có chấm lưới. Phía trên có dải tab luồng: biểu tượng sơ đồ, tên tab **"Flow1"** và các nút nhỏ ⊕ ⊖ / chạy cạnh tên. Các module là **khối chữ nhật ngang nhỏ**: ô màu bên trái chứa biểu tượng (xanh lá khi chạy OK), tên module bên phải trên nền trắng / xám ("Image S…", "Circle Fi…"). Module nối với nhau bằng **dây từ cạnh dưới khối trên xuống cạnh trên khối dưới**.
5. **Vùng ảnh (vùng 5):** nửa phải, phía trên. Có hai tab **Image / Result**. Dưới tab là ô chọn nguồn hiển thị (ví dụ "Image Source1.1…") và hàng nút công cụ ảnh nhỏ ở bên phải (con trỏ, kéo, vẽ ROI chữ nhật, vẽ ROI tròn, phóng to, thu nhỏ, vừa khung, 1:1, ẩn / hiện kết quả). Ảnh hiển thị ở giữa, kết quả vẽ chồng màu xanh lá / xanh dương. Góc trên phải ghi kích thước ảnh ("2592 * 1944"), góc trên trái có dòng chữ xanh lá ghi kết quả (ví dụ "Radius 29.8…"). Hai mũi tên ‹ › mờ ở mép trái / phải để xem ảnh trước / sau. Dưới khung ảnh là dải ghi tọa độ con trỏ X, Y và giá trị R, G, B.
6. **Vùng kết quả (vùng 6):** nửa phải phía dưới, các tab **Current Result / History / Help**. Tab Current Result là bảng có cột Number, CenterX, CenterY, Radius, Fit Error…
7. **Thanh trạng thái (vùng 7):** dòng dưới cùng, chấm xanh và chữ "Component Config Completed", tiếp theo là thời gian luồng ("Flow: …ms"), thời gian công cụ ("Tool: …ms"), thời gian thuật toán ("Algorithm: …ms").
8. **Thanh công cụ luồng (vùng 8):** ở mép trên vùng luồng, cùng hàng với tab luồng (sắp xếp, phóng to, thu nhỏ, toàn màn hình).
9. **Bản đồ thu nhỏ (vùng 9, Overview):** ô vuông nhỏ góc dưới phải vùng luồng, hiển thị toàn bộ luồng thu nhỏ, có khung chữ nhật cam đánh dấu phần đang nhìn.

### 1.3 Menu File (tr. 9)

Menu thả xuống nền tối, chữ trắng, các nhóm cách nhau bằng vạch mảnh:

- **New** – tạo giải pháp mới (hỏi có lưu giải pháp hiện tại không).
- **Open** – mở giải pháp đã lưu.
- **Open Recent ›** – menu con các giải pháp mở gần đây.
- *(vạch ngăn)*
- **Open Example** – mở giải pháp mẫu có sẵn.
- *(vạch ngăn)*
- **Save** – lưu giải pháp, đuôi **.sol**, có thể đặt mật khẩu khi lưu.
- **Save As** – lưu ra đường dẫn khác, cũng có thể đặt mật khẩu.
- *(vạch ngăn)*
- **Import Process** – nhập một luồng dạng file **.prc** vào giải pháp.
- *(vạch ngăn)*
- **Exit** – thoát chương trình.

### 1.4 Settings – Authority (tr. 10)

Hộp thoại **Settings** nền sáng, thanh tiêu đề đen chữ trắng. Cột tab dọc bên trái (nền xám hơn): **Authority**, **Software Set**, **Solution Set**, **Run Strategy**. Tab đang chọn in đậm, nền trắng. Nội dung tab Authority, từ trên xuống:

- **Enable Encryption** – công tắc (đang bật, màu cam). Bật mã hóa thì có quyền quản trị viên, và nút điều khiển quản trị xuất hiện ở góc trên phải cửa sổ chính.
- **Edit Password** – nút "Edit" để đổi mật khẩu quản trị viên.
- **Tech** – công tắc bật tài khoản kỹ thuật viên. Bên dưới là ô **Password** (gợi ý "3-15 digit password", có biểu tượng con mắt để hiện mật khẩu).
- Đoạn chú thích xám: kỹ thuật viên được cấu hình tham số các module do quản trị viên chỉ định và sửa giao diện vận hành; mặc định mọi module mở cho kỹ thuật viên; quản trị viên chỉnh quyền ở "Authority Assignment".
- **Permission** – nút "Config" mở hộp thoại phân quyền module (mục 1.5).
- **Operator** – công tắc bật tài khoản vận hành, kèm ô **Password** như trên. Chú thích: người vận hành chỉ được bấm các nút trên giao diện vận hành.
- Thanh cuộn dọc ở mép phải; nút **Confirm** ở góc dưới phải.

### 1.5 Hộp thoại Permission – quyền module (tr. 10)

Hộp thoại nhỏ nền sáng, tiêu đề **"Permission"**.

- Dòng đầu: "Choose Tool Modules Open to Technician:".
- Ô tích **"Open All Tools"** ở bên phải (tích = mở mọi module).
- Danh sách dạng cây có ô tích:
  - **Global Too(ls)** – con: "0 Global V(ariable)", "0 Commu(nication)".
  - **Flow0** – con: "0 Match", "1 2D BcR", "2 CalibBo(ard)", "3 Image S(ource)", "4 Image Fi(lter)", "5 Image S…". Mỗi module là một ô tích, xếp 3 cột.
- Nút **Confirm** ở góc dưới phải.

### 1.6 Settings – Software Set (tr. 11)

Tab Software Set của hộp thoại Settings. Hai nhóm:

- **Start-up Settings:**
  - **Auto Start** – công tắc: tự chạy phần mềm khi bật máy.
  - **Run Interface** – công tắc: mở thẳng giao diện vận hành.
  - **Maximized when running interface starts separately.** – công tắc: giao diện vận hành mở ở chế độ phóng to.
  - **File Auto Load** – công tắc (đang bật): tự nạp giải pháp. Khi bật thì có thêm:
    - **File Path** – ô đường dẫn kèm biểu tượng thư mục cam để chọn file.
    - **Password** – ô "Input Password" (mật khẩu của giải pháp nếu có).
    - **Start State** – ô chọn, mặc định **"Discontinuous Run"** (lựa chọn còn lại: "Continuous Run").
  - Ngoài ảnh, tài liệu còn nêu **Start Time Delay** (trễ khởi động) và **Select Identity** (vai trò dùng khi mở giao diện vận hành).
- **Exit Settings:**
  - **Close Set** – hai nút chọn: **Background Running** (đóng cửa sổ nhưng vẫn chạy ngầm) và **Exit and Stop** (đang chọn: thoát và dừng chạy).
- Nút **Confirm** góc dưới phải.

### 1.7 Settings – Solution Set (tr. 12)

- **Solution Manager** – chú thích "Enable communication init can set the solution auto change" (bật để chuyển giải pháp bằng chuỗi giao tiếp). Bảng cột **No. / Path / Password / String / Enable**, bên dưới có nút **+** để thêm dòng. Mỗi dòng: đường dẫn giải pháp, mật khẩu, chuỗi giao tiếp dùng để chuyển sang giải pháp này, công tắc bật.
- **CallBack Set** – chú thích "Only can open the callback. If you want to stop it please set it up using the SDK"; nhãn "CallBack Set" và nút **All Open**.
- **Auto Save Set** – chú thích: mỗi 5 phút kiểm tra tham số chạy của module, nếu có thay đổi thì lưu dữ liệu vào cùng thư mục với file giải pháp; có công tắc bật / tắt.
- Nút **Confirm** góc dưới phải.

### 1.8 Đặt mật khẩu khi lưu giải pháp (tr. 13)

Hộp thoại lưu file chuẩn của Windows (thanh đường dẫn "This PC › Desktop › …", ô tìm kiếm, Organize / New folder, ô **File name**, **Save as type: Solution (\*.sol)**). Dưới cùng có thêm nút **Encryption Option** cạnh **Save** / **Cancel**. Bấm Encryption Option thì hiện popup nhỏ nền tối **"Set Solution Password"** gồm hai ô **Set** và **Confirm** (gợi ý "Input Password", có biểu tượng con mắt), nút **Confirm** / **Cancel**.

### 1.9 Settings – Run Strategy (tr. 13)

- **Operating Mode** – ô chọn, mặc định **Normal Mode** (còn có Diagnostic Mode). Chú thích: ở Normal Mode, khi CPU / GPU / bộ nhớ / mạng quá tải thì không cảnh báo; ở Diagnostic Mode thì bật cảnh báo.
- **Strategy** – ô chọn **Default** / **Custom** (đang chọn Custom).
- Khi chọn Custom, bên dưới có khung hai cột:
  - Trái: **Process List** – danh sách luồng ("Flow1" đang chọn, gạch cam bên dưới).
  - Phải: **Thread Count** – ô số có nút tăng giảm (giá trị 4); **CPU Relate** – các ô tích **CPU0, CPU1, CPU2, CPU3** (đều được tích, màu cam) để gán nhân CPU cho luồng.
- Nút **Confirm** góc dưới phải.

### 1.10 Menu System (tr. 14)

Menu thả xuống nền tối dưới mục **System** (cạnh là mục **Help**): **Log** (nhật ký chạy), **Communication Management** (quản lý giao tiếp), **Controller Management** (quản lý bộ điều khiển đèn / IO), **Camera Set** (quản lý camera toàn cục).

### 1.11 Hướng dẫn hiệu chuẩn 1 phím – Create One-click Calibration Guide (tr. 15)

Mở từ menu **Tools**. Hộp thoại nền sáng, tiêu đề đen "Create One-click Calibration Guide".

- Tiêu đề lớn **"One-click calibration guide process"** và đoạn giới thiệu: hướng dẫn từng bước giúp làm nhanh quy trình hiệu chuẩn phức tạp; chọn kiểu hiệu chuẩn rồi bấm "Create" thì giao diện tạo sẵn hướng dẫn tương ứng.
- **Calibration type** – ba thẻ vuông nền xám đậm, mỗi thẻ có hình minh họa (hệ trục và bàn cờ / điểm) và tên chữ trắng đậm ở dưới:
  - **Static Calibration** (đang chọn: viền cam, chữ cam) – mô tả: dùng một camera đứng yên và bàn cờ hiệu chuẩn để xác định quan hệ giữa hệ tọa độ pixel và hệ tọa độ vật lý.
  - **Dynamic Calibration** – dùng chuyển động của điểm đặc trưng (robot / bàn trượt) để xác định quan hệ pixel ↔ vật lý (N điểm, N ảnh).
  - **Mapping Calibration** – dùng điểm đặc trưng để lập quan hệ giữa hệ tọa độ pixel của hai camera.
- Nút **Create** ở góc dưới phải.

### 1.12 Wizard hiệu chuẩn – bước 1 Giao tiếp (tr. 15)

Bấm Create thì vùng làm việc hiện một trang cấu hình nền tối, tiêu đề **"Static calibration boot configuration"**; góc trên phải có nút nhỏ **"⇄ Process…"** để chuyển về xem luồng.

- **Thanh bước** ngang: **① Communication ›››› ② Image source ›››› ③ Calibration ›››› ④ Results view**. Bước hiện tại có số trong vòng tròn cam, chữ cam; các bước khác vòng tròn viền xám.
- **Communication Configuration:**
  - **Equipment management** – nút **Config** mở Quản lý giao tiếp để thêm thiết bị.
  - **Device Selection** – ô chọn thiết bị giao tiếp.
- **Communication signal:**
  - **Trigger signal** – ô chữ (ví dụ "T"): chuỗi thiết bị gửi để chụp.
  - Ô tích **Use terminator** (dùng ký tự kết thúc).

### 1.13 Wizard hiệu chuẩn động – bảng tín hiệu (tr. 16)

Cùng thanh bước như trên. Phần **Communication signal** là bảng 4 cột **Type / Input / OKOutput / NGOutput**:

| Type | Input (ô nhập) | OKOutput | NGOutput |
|---|---|---|---|
| Start Signal | SC | SC,1 | SC,0 |
| Calibration signal | C + ",X ,Y ,R" | C,1 | C,0 |
| End signal | EC | EC,1 | EC,0 |
| Teach Signal | TE | TE,1 | TE,0 |

Dưới dòng Calibration signal có ví dụ xám "Eg:C,100.5,56.3,28.1" (X, Y là tọa độ vật lý, R là góc). Cuối có ô tích **Use terminator**. Sau đó bấm Next Step để sang bước Image source (thêm camera toàn cục, chọn nguồn ảnh: ảnh cục bộ / camera / SDK), rồi chọn cách hiệu chuẩn (N điểm hoặc N ảnh) và xem kết quả.

### 1.14 Wizard hiệu chuẩn ánh xạ – nhiều camera (tr. 17)

Tiêu đề **"Reflect calibration boot configuration"**, cùng thanh bước 1–4, cùng phần Communication Configuration (Equipment management / Config, Device Selection). Phần **Communication signal** gồm ba ô:

- **Main camera trigger signal** – "T1".
- **Secondary camera trigger signal** – "T2".
- **Teach Signal** – "T4".

Cuối có ô tích **Use terminator**. Mặc định cách hiệu chuẩn là Mapping Calibration.

### 1.15 Menu Help (tr. 20)

Menu thả xuống nền tối dưới mục **Help**: **Language ›** (đổi tiếng Trung / tiếng Anh), **Help** (mở hướng dẫn sử dụng), **Version** (thông tin phiên bản), **More**, **Welcome Page** (hiện lại trang chào).

### 1.16 Kéo thả công cụ vào luồng (tr. 21)

Ảnh màn hình chính giống mục 1.2, có mũi tên đỏ chú thích:

- Bảng nổi nhóm **Locating** đang mở cạnh cột hộp công cụ; công cụ **"Circle Find"** đang được trỏ (có chú thích tên).
- Mũi tên đỏ thứ nhất: kéo công cụ từ bảng nổi thả vào vùng luồng.
- Mũi tên đỏ thứ hai: trong vùng luồng có hai khối **"Image S(ource)"** ở trên và **"Circle Fi(nd)"** ở dưới; kéo dây từ cạnh dưới khối trên xuống khối dưới để nối theo logic, rồi **bấm đúp** vào khối để mở hộp thoại tham số.
- Vùng ảnh bên phải hiển thị tấm mẫu có các lỗ tròn, đường tròn tìm được vẽ chồng; vùng kết quả bên dưới có bảng Number / CenterX / CenterY / Radius / Fit Error.

### 1.17 Hộp thoại tham số module – tab Basic Params (tr. 22)

Mọi công cụ dùng chung một mẫu hộp thoại, mở bằng cách bấm đúp vào module. Hộp thoại nền sáng, rộng khoảng 460 px:

- **Thanh tiêu đề đen:** số thứ tự và tên module (ví dụ "1 Circle Search"), nút × bên phải.
- **Dải tab:** **Basic Params / Run Params / Result Show**. Tab đang chọn in đậm, có khung viền cam mảnh bao quanh.
- **Nội dung tab Basic Params:**
  - Nhóm **Image Input** – dòng **Input Source**: ô chọn nguồn ảnh từ module phía trước, ví dụ "0 Image Source1.ImageData".
  - Nhóm **ROI Area** (ngăn với nhóm trên bằng vạch mảnh):
    - **ROI Creation** – hai nút chọn **Draw** (đang chọn, chấm cam) / **Inherit** (kế thừa ROI từ module trước).
    - **Shape** – ba biểu tượng hình dạng ROI: toàn ảnh (khung có góc, đang chọn màu cam), chữ nhật, hình tròn / đa giác (biểu tượng có điểm điều khiển).
    - **Blind Region** – biểu tượng vùng gạch chéo: vẽ vùng loại trừ (đa giác tối đa 32 đỉnh, phần ảnh trong vùng không được xử lý).
    - **Position Fixture** – công tắc: bật để ROI bám theo kết quả định vị (dùng với module Hiệu chỉnh vị trí).
- **Chân hộp thoại (nền xám):** ba nút ở góc dưới phải: **Continue** (chạy tiếp sang ảnh kế), **Execute** (chạy module trên ảnh hiện tại), **Confirm** (lưu và đóng).

ROI chữ nhật có thể đặt tâm, rộng, cao, góc. ROI tròn / vành khuyên có tâm, bán kính, góc bắt đầu, góc quét, số caliper và cỡ caliper. Khi dùng ROI, mọi hướng tìm kiếm tính theo hệ trục của ROI: mũi tên ROI là chiều dương trục X.

### 1.18 Hộp thoại tham số module – tab Result Show (tr. 25)

Cùng khung hộp thoại, tab **Result Show** đang chọn. Có thanh cuộn dọc bên phải.

- Nhóm **Check Result** – mỗi dòng một công tắc kiểm tra, bật thì hiện thêm ô khoảng min–max (mặc định 0 đến 99999); ngoài khoảng thì module NG. Ví dụ với Circle Search: **Radius Check, Center X Check, Center Y Check, Fit Error Check, Fit Points Check**.
- Nhóm **Image Display** – mỗi kết quả vẽ lên ảnh có một dòng (**Circle Result, Center Point, …**) với biểu tượng **con mắt** (bật / tắt hiển thị) và **cây bút** (chọn màu OK / NG, nét).
- Phía dưới (cần cuộn) còn nhóm **Text Display**: nội dung chữ hiển thị, màu OK, màu NG, cỡ chữ, độ trong suốt, tọa độ đặt chữ.
- Chân hộp thoại có ba nút **Continue / Execute / Confirm**.

### 1.19 Bảng kết quả module – Module Result (tr. 26)

Trong vùng ảnh, chọn tab **Result** (cạnh tab Image). Nền tối, bảng ba cột **Param Name / Current Result / Global Variable**:

- Cột Param Name là cây thu gọn được: gốc là tên module ("Find Circle1"), con là các nhóm và giá trị: **ModuStatus** (1), nhóm **OutputCircle** → **Radius** (54.94104), nhóm **Center Point** → **CenterX** (393.0541), **CenterY** (301.5633); **Fit Error** (1.963065); nhóm **CircleCoutourPoint** → **EdgePointX** / **EdgePointY** (chuỗi nhiều giá trị cách nhau dấu chấm phẩy); **EdgePointStatus** (dãy 0 / 1); **EdgePointNum** (25); nhóm **ROI** → **DetectCenterPoint**…
- Cột Global Variable: mỗi dòng giá trị có biểu tượng **mắt xích** xám. Bấm vào để gán kết quả đó cho một biến toàn cục.

### 1.20 Chọn biến toàn cục – Select Global Variable (tr. 26)

Hộp thoại nền sáng, tiêu đề "Select Global Variable".

- Ô **Search** (biểu tượng kính lúp) ở góc trên phải.
- Bảng hai cột **Number / Global Variable**. Dòng đang chọn tô nền cam nhạt (ví dụ "2 | var1").
- Chân bảng: "Total Count 1", số trang hiện tại (cam), ô **Jump … Page** và nút **Go**.
- Nút **Confirm** góc dưới phải.

### 1.21 Vùng kết quả – Current Result (tr. 27)

Nền tối, thanh tab **Current Result** (đang chọn, gạch cam dưới chữ) / **History** / **Help**. Bảng của module đang chọn, hàng tiêu đề xám nhạt: **Number | CenterX | CenterY | Radius | Fit Error**, ví dụ dòng "0 | 368.426 | 218.327 | 11.901 | 1.613".

### 1.22 Vùng kết quả – History (tr. 27)

Tab **History**: bảng ba cột **Execute Number | Time | Module Data**. Mỗi dòng là một lần chạy: số lần chạy, thời điểm ("2021-07-06 09:04:18:811") và chuỗi dữ liệu module nối liền ("Module State:1 Circle Point X:368.4261 Circle Point Y:218.3265 Radius:11.90074 FittingErr:1.613009").

### 1.23 Vùng kết quả – Help (tr. 27)

Tab **Help**: đoạn chữ trắng mô tả công cụ đang chọn. Ví dụ Circle Search: "Function: it is used to find the circle that meets condition in specific area, and locate, measure, count and verify. Operation: 1. Connect and set the input image; 2. Draw circle setting to search circle radius range; 3. Set other algorithm parameters; 4. Operate."

### 1.24 Menu chuột phải của tab luồng (tr. 28)

Trên dải tab luồng: biểu tượng sơ đồ, tên **"Flow1"** in đậm, cạnh đó là nút **chạy 1 lần** (tam giác trong vòng tròn), nút **chạy liên tục** (vòng tròn có mũi tên quay) và dấu **+** (thêm luồng). Chuột phải vào tab hiện menu nền trắng:

- **Flow Export** – xuất luồng ra file .prc.
- **Flow Copy** – nhân bản luồng thành luồng mới.
- **Delete** – xóa luồng.
- **Run Interval** – khoảng nghỉ (ms) giữa hai lần chạy liên tục.
- **Stop Process Executed NG** – có công tắc ngay trên dòng: bật thì khi chạy liên tục gặp NG sẽ dừng.
- **Rename** – đổi tên luồng.

### 1.25 Nhiều luồng – thẻ luồng ở trang luồng chính (tr. 29)

Bấm biểu tượng sơ đồ (góc trên trái vùng luồng) để xem tất cả luồng dưới dạng thẻ trên nền chấm lưới. Mỗi thẻ:

- **Đầu thẻ đen:** tên luồng ("Flow1", "Flow2") và biểu tượng cửa sổ nhỏ (mở luồng) bên phải.
- **Thân thẻ trắng:** hàng nút **chạy 1 lần**, **chạy liên tục**, vạch đứng, biểu tượng **cài đặt** (màn hình có bánh răng: thiết lập tham số đầu ra và hiển thị của luồng).
- **Đáy thẻ:** số lần đã chạy ("1Times") và thời gian lần chạy gần nhất ("36.82ms") bên trái; **công tắc cam** bật / tắt luồng bên phải.
- Thẻ đang chọn có **viền cam**.

Có thể chọn một hay nhiều luồng để chạy. Chuột phải một thẻ để xóa, đặt thời gian chạy liên tục, đổi tên.

### 1.26 Tham số đầu ra của luồng – Output Params (tr. 29)

Hộp thoại nền sáng tiêu đề **"10001 Process"**, hai tab **Output Params** (đang chọn) / **Display Settings**.

- Bảng ba cột **Param / Type / Subscribe**. Mỗi dòng: ô tên ("out", "out0"), ô kiểu ("int"), ô nguồn đăng ký là module và giá trị ("1 Image Source…", "3 Fast Match1.M…") kèm biểu tượng mắt xích, và nút ⊗ xóa ở cuối dòng.
- Dưới bảng: ô chọn kiểu ("int") và nút **+** để thêm dòng.
- Nút **Confirm** góc dưới phải.

### 1.27 Hiển thị của luồng – Display Settings (tr. 30)

Tab **Display Settings**, nhóm **Image Display**: bảng **Param / Type / Association Relation**. Ví dụ dòng "OutputIm(age) | image | Image Source1.(ImageData)" kèm mắt xích và nút ⊗. Dưới bảng là ô chọn ("Outpu…") và nút **+**. Nút **Confirm**.

### 1.28 Quản lý bộ điều khiển – Controller Management (tr. 32)

Hộp thoại nền sáng, hai cột:

- **Trái – Device List** có nút **+** để thêm thiết bị. Mỗi dòng: số thứ tự, tên ("0 Light-0", "1 Light-1") và công tắc bật / tắt. Dòng đang chọn nền trắng. Chuột phải để đổi tên hoặc xóa.
- **Phải – tham số thiết bị:**
  - **Basic Params:** **Brand** – ô chọn hãng / loại (ví dụ "VC3000(IO)"; danh sách: DPS2, MV-AP1024-2T, MV-LEVD, VB2200, VC3000(Light), VC3000(IO), VC4000, GPIO); **Protocol Type** – "COM" (chỉ hỗ trợ COM).
  - **Com Param:** **Port Number** ("Please Enter"), **Baudrate** (19200), **Data Bit** (8), **Parity Bit** (None), **Stop Bit** (1).
  - Tùy hãng còn có **IO Params** (Output Type: xuất khi NG / khi OK; Output Polarity PNP / NPN; Send Interval 0–100 ms; IO Port; Polling Enable; Delay Time) và **Light Params** (Channel Enabled, Channel Brightness: 0 = tắt, càng lớn càng sáng; Light State on / off; Edge Type sườn lên / xuống; Duration ms).
- Thanh cuộn dọc bên phải, nút **Confirm** góc dưới phải.

### 1.29 Biến toàn cục – Global Variable (tr. 36)

Hộp thoại lớn nền sáng, tiêu đề "Global Variable".

- **Hàng nút trên:** **+ Add**, **Import**, **Export**, ô tìm "Enter Variable Name" (kính lúp). Bên phải là ba nút mũi tên **lên đầu / lên / xuống** để đổi thứ tự và nút **Save**.
- **Bảng cột:** **Index | Name | Remark | Type | Current Value | Input Source ⓘ | Target Output ⓘ | Initial ⓘ | Operate**. Ví dụ hai dòng "1 | var0 | (trống) | int | 0 | ------ | (mắt xích) | (công tắc) | ⊗" và "2 | var1 | … ". Name, Remark, Current Value là ô nhập; Type là ô chọn (int / float / string); Input Source hiện module nào ghi vào biến ("------" nếu chưa có); Target Output là mắt xích để chọn tham số module mà biến đẩy giá trị vào; Initial là công tắc cho phép đặt giá trị ban đầu qua giao tiếp; Operate là nút ⊗ xóa.
- **Chân:** "Total Count 2", ô chọn "12 Item/Page", số trang, **Jump … Page Go**.

Đặt giá trị ban đầu qua giao tiếp bằng chuỗi "SetGlobalValue: var0=0" (được nhiều biến một lần). Biến được ghi đè khi có dữ liệu mới.

### 1.30 Gán kết quả module cho biến toàn cục (tr. 36)

Tab **Result** của vùng ảnh (như mục 1.19). Ở dòng **ModuStatus** của "Find Circle1", ô Global Variable đã gán hiển thị tên **"var1"** (khung đỏ chú thích) với nút ⊗ để gỡ. Các dòng chưa gán (Radius = 11.90074…) vẫn là biểu tượng mắt xích.

### 1.31 Chọn tham số đích – Target Parameters (tr. 37)

Mở từ biểu tượng mắt xích cột Target Output của biến toàn cục. Hộp thoại nền sáng, không tiêu đề, nút × trên phải, hai cột:

- **Trái – Select List:** ô lọc **"All Type"**; cây có ô tích: **Flow1** → **Find Circle1** → các tham số chạy: Radius Lower Limit, Radius Upper Limit, Edge Type, Edge Polarity, Contrast Threshold, Filter Size, Caliper Number, Reject Number, Init Locating… (tích = chọn).
- **Phải – Target Parameters:** danh sách tham số đã chọn, mỗi dòng ghi đường dẫn đầy đủ "Flow1.Find Circle1.Radius Lower Limit" và nút ⊗ để bỏ. Một biến có thể đẩy giá trị vào nhiều tham số cùng lúc.
- Nút **Confirm** góc dưới phải.

### 1.32 Quản lý giao tiếp – màn hình trống (tr. 38)

Cửa sổ lớn nền sáng, tiêu đề đen **"Communication Management"**.

- **Cột biểu tượng dọc bên trái** (nền xám), mỗi mục là biểu tượng trên chữ: **Devices** (đang chọn: biểu tượng và chữ màu cam), **Receive**, **Send**, **Heart**, vạch ngăn, **(Respon)se Config**.
- **Cột giữa – Device List:** tiêu đề và nút **+** để thêm thiết bị (đang trống).
- **Cột phải – Parameter Settings:** vùng tham số của thiết bị đang chọn (đang trống). Phía dưới là khung dữ liệu với hai tab **Receive Data** (đang chọn, gạch cam) / **Send Data**, ô nội dung lớn, góc dưới có ô tích **Shown as Hex** và nút **Clear**.

### 1.33 Quản lý giao tiếp – TCP Client (tr. 38)

Bấm **+** ở Device List, chọn loại thiết bị. Ví dụ đã thêm **"1 TCP Client"**: dòng trong Device List gồm tên và công tắc bật / tắt (đang tắt). Phần **Parameter Settings** xếp hai cột:

- **Target IP** – bốn ô số cách nhau dấu chấm: 127 . 0 . 0 . 1.
- **Target Port** – ô số có nút tăng giảm: 7920.
- **Data upload** – công tắc (đang bật, cam): dữ liệu nhận được tự đưa lên phần mềm.
- **AutoReconnect** – công tắc (đang bật): tự kết nối lại khi mất kết nối.
- **Receive end char(acter)** – công tắc (đang bật). Bật thì hiện một ô nhập ký tự kết thúc và ba nút nhanh **\r**, **\n**, **\r\n**. Khi bật, phần mềm đọc tiếp bộ đệm cho đến khi gặp ký tự kết thúc mới coi là một gói.

Phía dưới là khung **Receive Data / Send Data** (xem / thử gửi chuỗi), ô tích **Shown as Hex**, nút **Clear**.

**TCP Server** giống TCP Client nhưng thay Target IP / Port bằng **Local IP / Local Port** (cổng cục bộ để nghe).

### 1.34 Quản lý giao tiếp – UDP (tr. 39)

Thiết bị **"1 UDP"**. Tham số:

- **Local IP** 127.0.0.1 – **Local Port** 7930.
- **Target IP** 127.0.0.1 – **Target Port** 7920.
- **Data upload** (bật), **AutoReconnect** (tắt), **Receive end char** (tắt).
- Khung Receive Data / Send Data như trên.

### 1.35 Quản lý giao tiếp – Serial (tr. 40)

Thiết bị **"1 Serial"**. Tham số:

- **Port Number** – ô chọn cổng COM ("Please Enter").
- **Baudrate** – 9600 (thường dùng 4800, 9600, 115200…).
- **Data Bit** – 8 (6 / 7 / 8).
- **Parity Bit** – "NO PARITY" (Odd / Even / None).
- **Stop Bit** – 1.
- **ReadInterval** – 10 (chu kỳ đọc, ms).
- **Data upload** (bật), **AutoReconnect** (tắt), **Receive end char** (tắt).

### 1.36 Quản lý giao tiếp – PLC Keyence (tr. 41)

Thiết bị **"1 Keyence KV"**. Phần Parameter Settings phía sau có IP (127.0.0.1), **interval(ms)** 10, **(Regist)er Num** 50, và một **lưới thanh ghi** đánh số cột 0–9 và hàng 0, 10, 20, 30… để xem / sửa giá trị từng thanh ghi. Trên lưới có nút **Maximize**, **Hide Blank L(ines)**, **Clear**. Dưới lưới là dòng trạng thái "Total Number of Creations: 0", chú giải màu **Polling** (ô xanh lá) và **Read/Write** (ô vàng), cùng nút **Data Synchr(onize)** và **Send Test**.

Khi thêm thiết bị, popup **"Devices"** nền sáng hiện ra:

- **Device Name** – ô tên ("Address").
- **Parameter Settings:**
  - **Int Data Type** – 16bit (16 / 32 bit).
  - **Soft Element Type** – D (Keyence chỉ có D; Mitsubishi có X / Y / M / D).
  - **SoftElementAddress** – 100 (địa chỉ thanh ghi).
  - **Soft Component Size** – 2 (1–128).
  - **Timeout(ms)** – 200.
  - **Polling** – công tắc (tắt): đọc theo chu kỳ.
  - **Data upload** – công tắc (bật).
- Nút **Confirm**.

Các PLC khác có thêm trường riêng: Mitsubishi có **Frame Format** (3E, 3C-3, 4C-5) và **Data Code** (ASCII / binary); Panasonic, Inovance có **Station No.**; Ethernet/IP CIP có **Slot No.** (0–256) và **Communication Address**. Danh sách hãng hỗ trợ: Mitsubishi, Keyence, Panasonic (Mewtocol), Omron, Inovance, Ethernet/IP CIP.

### 1.37 Quản lý giao tiếp – Modbus (tr. 43)

Thiết bị **"1 Modbus"**, cùng lưới thanh ghi như PLC (Polling / Read/Write, Data Synchronize, Send Test). Popup **"Devices"**:

- **Device Name** – "Address".
- **SlaveMode** – MasterMode (phần mềm chỉ làm master).
- **ProtocolType** – RTU (RTU / ASCII; Modbus chạy trên TCP hoặc cổng nối tiếp).
- **IntType** – 16bit (16 / 32 bit).
- **SendSequence** – ABCD (thứ tự byte: ABCD, BADC, DCBA, CDAB).
- **DeviceAddress** – 1 (địa chỉ slave).
- **RegisterAddress** – 0.
- **RegisterNum** – 20.
- Tài liệu còn nêu **Function Code** (đọc thanh ghi giữ, đọc thanh ghi vào, ghi nhiều thanh ghi), **Polling**, **Data upload**.
- Nút **Confirm**.

### 1.38 Sự kiện nhận – Receive Event (tr. 44)

Mục **Receive** đang chọn ở cột trái (biểu tượng cam). Bố cục:

- **Cột giữa – Receive Event List** (nút **+**): "0 Text-Protocol Parse" (đang chọn, nền xám), "1 Text-Protocol Asse(mbly)", "2 Byte Match-Protoc(ol Assembly)", "3 Script".
- **Cột phải – cấu hình sự kiện đang chọn:**
  - **Bind Device** – ô chọn thiết bị ("1 Keyence KV").
  - **Basic Configuration** – **Delimiter** (";"), **Length Comp(are)** – công tắc so độ dài (tắt). Bật thì có ô **Character Length**: gói không đúng độ dài bị bỏ và không kích hoạt sự kiện.
  - **Output List** – bảng **No / Name / Type / Result**: dòng "1 | out1 | int", "2 | out2 | int"; mỗi dòng có nút ⊗ xóa; nút **+** thêm dòng. Cột Result hiện giá trị tách được từ gói vừa nhận.

Các kiểu sự kiện nhận:

- **Text – Protocol Parse:** tách chuỗi theo dấu phân cách thành các trường đầu ra.
- **Text – Protocol Assembly:** so chuỗi nhận với danh sách (Parse List), có tùy chọn **Reply to Device** (gửi trả thiết bị một chuỗi ghép theo **Assembly List** và dấu phân cách riêng).
- **Byte Match – Protocol Assembly:** so theo byte: **ASCII to Hexadecimal**, **Rule List** (byte bắt đầu / kết thúc, kiểu, thứ tự, giá trị so sánh), **Reply to Device** với **Reply List**.
- **Script:** chọn file script (File Path), có Reply to Device và Assembly List.

### 1.39 Tạo sự kiện nhận – Event Configuration (tr. 44)

Popup nhỏ nền sáng, tiêu đề **"Event Configuration"**:

- **Process Method** → **Process Method:** ô chọn "Text" (Text / Byte Match / Script).
- **Process Type** → **Event Type:** ô chọn "Protocol Parse" (Protocol Parse / Protocol Assembly).
- Dòng mô tả xám ở dưới: "Description: Analyze the received data according to the configured rules".
- Nút **Create** góc dưới phải.

### 1.40 Sự kiện gửi – Send Event (tr. 47)

Mục **Send** đang chọn (cam).

- **Send Event List** (nút **+**): "0 Text-Direct Output" (đang chọn), "1 Text-Assembly Out(put)", "2 Script".
- **Bind Device** – "1 TCP Client".
- **Basic Configuration** – **Delimiter** (";").
- **Params List** – bảng **No / Name / Type**: "1 | in1 | int", "2 | in2 | int", nút ⊗ mỗi dòng, nút **+**.

Kiểu sự kiện gửi: **Text – Direct Output** (gửi thẳng danh sách tham số ghép bằng dấu phân cách), **Text – Assembly Output** (thêm **Assembly List** để ghép theo mẫu), **Script** (đường dẫn file script và Assembly List). Module **Send Data** trong luồng đăng ký sự kiện gửi và đổ giá trị vào các tham số.

### 1.41 Tạo sự kiện gửi – Event Configuration (tr. 47)

Popup như mục 1.39: Process Method "Text" (Text / Script), Event Type **"Direct Output"** (Direct Output / Assembly Output), mô tả "Description: output the received data directly to the external device", nút **Create**.

### 1.42 Heartbeat (tr. 48)

Mục **Heart** đang chọn (cam). Bảng cột **No / Device / Heart Type / Send Content / Time Interval / On/Off / Operate**:

- Dòng "1 | 1 TCP Client | Single Da(ta) | HeartBeat0 | 1000 | (công tắc tắt) | ⊗".
- Device là ô chọn thiết bị; Heart Type là ô chọn **Single Data** (gửi một giá trị lặp lại) / **Multiple Data** (luân phiên hai giá trị); Send Content là ô chữ (PLC / Modbus chỉ gửi số nguyên); Time Interval là ô số (ms) có nút tăng giảm.
- Nút **+** dưới bảng để thêm dòng.

### 1.43 Phản hồi – Response Settings (tr. 49)

Mục **Response** đang chọn (cam). Ba nhóm, mỗi nhóm bắt đầu bằng một công tắc:

- **Load Solution** (bật): **Communication Device** (ô chọn), **Trigger Character** (chuỗi gửi khi nạp giải pháp thành công).
- **Flow Control** (bật): **Communication Device**, **Split Symbol** (","), **Trigger when free**, **Trigger when busy**. Chú thích: ví dụ dấu tách ",", chuỗi "busy" khi bận thì gửi "busy,1" (luồng 1 đang bận). Nội dung gửi là {chuỗi}{dấu tách}{mã luồng}.
- **Camera Response Configure** (bật): **Communication Device**, **Split Symbol** (","), **Trigger when connected**, **Trigger when disconnected**. Chú thích: ví dụ gửi "busy,1" khi camera 1 mất kết nối. Nội dung gửi là {chuỗi}{dấu tách}{mã camera}.

### 1.44 Trigger toàn cục – Event Trigger (tr. 50)

Hộp thoại nền sáng **"Global Trigger"**, hai tab **Event Trigger** (đang chọn, gạch cam) / **String Trigger**. Bảng cột **Index / Trigger Event / Type / Trigger Configuration / Operate**:

- Dòng 1: ô chọn sự kiện nhận (Trigger Event) kèm nút kính lúp **xem nội dung** (mở bảng tham số, mục 1.45); **Type** = "Switch Solutio(n)"; **Trigger Configuration** = ô **Path** (biểu tượng thư mục cam để chọn file giải pháp) và ô **Password**; nút ⊗.
- Dòng 2: Type = "Execute Modu(le)"; Trigger Configuration = ô chọn module.
- Nút **+** thêm dòng.

**Type** (Trigger Command Type) có bốn giá trị: **Switch Solution** (chuyển giải pháp), **Execute Process** (chạy một luồng – chọn mã luồng), **Execute Module** (chạy riêng một module), **Execute Module Action** (hành động của module; hiện chỉ có xóa điểm đã hiệu chuẩn của Hiệu chuẩn N điểm, cần chọn thêm **Trigger Action**).

### 1.45 Trigger toàn cục – xem nội dung tham số (tr. 51)

Popup **"View Content"**, nhóm **Parameters List**, bảng **Index / Name / Type / Target Output ⓘ / Enter Settings ⓘ**:

- "1 | out1 | string", "2 | out2 | int", "3 | out3 | int"; hai cột cuối mỗi dòng là biểu tượng mắt xích.
- **Target Output** gắn trường của sự kiện vào **tham số chạy** của module được trigger; **Enter Settings** gắn vào **tham số đầu vào** của module đó.

### 1.46 Trigger toàn cục – String Trigger (tr. 52)

Tab **String Trigger** đang chọn. Bảng cột **Index / String / Mode ⓘ / Type / Trigger Configuration / Operate**:

- "1 | 999 | Exact Match | Execute Proce(ss) | (ô chọn luồng) | ⊗".
- "2 | 8 | Partial Match | Execute Modu(le) | (ô chọn module) | ⊗".
- Nút **+**.

**Mode** có ba giá trị: **Exact Match** (chuỗi nhận đúng bằng chuỗi trigger), **Partial Match** (chuỗi nhận chứa chuỗi trigger), **Mismatch** (mọi chuỗi đều kích hoạt). Type giống trigger sự kiện.

### 1.47 Script toàn cục – GlobalScript (tr. 53)

Cửa sổ nền trắng, tiêu đề đen **"GlobalScript"** có nút phóng to và ×.

- **Thanh công cụ** (biểu tượng xám, từ trái): **Nhập** file .cs (mũi tên xuống), **Xuất** file .cs (mũi tên lên), **Mở ví dụ** (biểu tượng ‹/›), **danh sách** (mở thư mục script), **Thêm assembly tham chiếu** (biểu tượng ‹/› trong khung), vạch ngăn, **Lưu** (đĩa mềm). Góc phải là biểu tượng **người có khóa**: đặt mật khẩu cho script.
- **Vùng soạn mã C#** có đánh số dòng, tô màu cú pháp (từ khóa xanh dương, chú thích xanh lá). Mã mẫu mở đầu bằng `using System; using Hik.VM.GlobalScript.Methods; using System.Windows.Forms; using iMVS_6000PlatformSDKCS; using System.Runtime.InteropServices;`, một khối chú thích "Example explanation: Example of multi process control operation – Logic Control: Single run, each flow execute once; Continuous run: continuous run, each flow execute continuous", rồi lớp `public class UserGlobalScript : UserGlobalMethods, IScriptMethods` với hàm `public int Init()` (gọi `InitSDK()`, trả 0 khi thành công) và hàm `Process()` (chạy mỗi lần bấm chạy).
- Thanh cuộn ngang dưới vùng mã; khung trống bên dưới hiển thị kết quả biên dịch.
- **Chân:** nút **Precompile**, **Execute**, **Confirm**.

API dùng trong script: GetGlobalVariableInt / Float / StringValue, SetGlobalVariable…Value (trả 0 khi thành công); Get / SetScriptContinusExecuteInterval (chu kỳ chạy liên tục); StartGlobalCommunicate, (Un)RegesiterReceiveCommunicateDataEvent, sự kiện nhận dữ liệu giao tiếp (CommunicateType, DeviceIndex, DeviceAddressIndex, DeviceDat); ConsoleWrite (in ra DebugView). Có thể gỡ lỗi bằng Visual Studio: mở GlobalUserScript.sln trong thư mục script, đặt điểm dừng, Attach vào tiến trình rồi bấm Once.

### 1.48 Thêm assembly – Reference Assembly (tr. 56)

Hộp thoại nền sáng **"Reference Assembly"**, nhóm **Assembly List** với nút **+ Add** bên phải. Danh sách DLL, mỗi dòng có nút ⊗ để xóa: mscorlib.dll, System.dll, System.Core.dll, System.Windows.Forms.dll, VM.GlobalScript.Methods.dll, iMVS-6000PlatformSDKCS.dll, Newtonsoft.Json.dll. Nút xác nhận ở góc dưới phải (ghi bằng chữ Trung "确定"). Chỉ thêm được assembly C#.

### 1.49 Giao diện vận hành – chế độ thiết kế (tr. 59)

Cửa sổ **"Run-time Interface Design"** nền tối, góc trên phải có các nút khóa, ghim lên trên cùng, thu nhỏ, phóng to, đóng. Bốn vùng:

1. **Tool Bar** (hàng biểu tượng ngang trên cùng): mở giao diện đã lưu, lưu, bốn nút xếp lớp (lên trên cùng, lên một lớp, xuống một lớp, xuống dưới cùng), căn thẳng hàng nhiều điều khiển (giữ Ctrl để chọn nhiều), hoàn tác, làm lại, xóa. Bên phải có nút **Preview** và **Exit Edit**.
2. **Function** (cột trái, nền sáng) – thư viện điều khiển, chia nhóm:
   - **Foundation:** Image (khung ảnh), Multiple Images, Run Control (nút chạy toàn bộ / từng luồng), Run Status, OK/NG, Textbox, Table, Button, Switch Control, Params Settings, Variable Settings, Character Settings, Traffic Light.
   - **Others:** Image (ảnh tĩnh / logo), Group (khung nhóm), Child (giao diện con); còn có Tab (giữ Alt để kéo điều khiển khác vào tab).
3. **Edit Area** (giữa): tab **"Main Window"**, bên trong là bản xem giao diện: khung ảnh nền ô bàn cờ có thanh phóng to / thu nhỏ / 1:1 / toàn màn hình, góc trên phải ghi kích thước ("0 * 0"), góc dưới phải ghi tọa độ và RGB; phía dưới là hai nút vuông tối **chạy 1 lần** và **chạy liên tục**, và ô **NG** đỏ lớn bên phải. Dưới cùng có thanh trượt phóng vùng soạn ("85%").
4. **Parameter Area** (cột phải): bảng thuộc tính của điều khiển đang chọn. Ví dụ cửa sổ chính: nhóm **Special** – Frontend Top(most), Frontend Move, Title Bar Color, **Size** (722,534), **Title** ("Interface"); nhóm **Other** – Background (ô màu xám đen).

Thuộc tính tùy điều khiển: khung ảnh có Layout (kích thước, lề), Data Linking (nguồn ảnh), Auxiliary Line (hiển thị kết quả); Textbox có Format String, Data Type (string / int / float), Data Source, Display Text, Font; Table có số hàng / cột, tên cột, độ rộng cột, kiểu dữ liệu; Params Settings liên kết tham số module, biến toàn cục, camera, đèn, giao tiếp; Switch Control liên kết bộ điều khiển; Variable Settings liên kết biến của Tính toán biến; Character Settings liên kết tham số kiểu chuỗi; Traffic Light liên kết trạng thái module.

### 1.50 Giao diện vận hành – khi chạy (tr. 62)

Cửa sổ **"Interface"** nền tối, góc trên phải có ghim, menu (≡), thu nhỏ, phóng to, đóng; dưới thanh tiêu đề có hai nút **Export** (xuất chương trình) và **Edit** (vào chế độ thiết kế). Nội dung giống bản xem ở mục 1.49: khung ảnh lớn ở trên, hai nút chạy 1 lần / chạy liên tục bên dưới bên trái, ô **NG** đỏ bên phải.

### 1.51 Xuất chương trình – Export (tr. 63)

Hộp thoại nhỏ nền sáng **"Export"**:

- **Name** – ô tên chương trình.
- **Icon** – biểu tượng (lục giác xanh) và nút **Change**.
- **Choose Type** – ô chọn "exe" (exe, vmCodeProject, exe + vmCodeProject).
- **Storage Path** – ô đường dẫn với biểu tượng thư mục cam.
- Nút **Export** góc dưới phải.

Thư mục xuất có thư mục Public_Release chứa chương trình chính; bản vmCodeProject dùng cho phát triển thêm.

### 1.52 Hàng đợi dữ liệu – Data Queue (tr. 64)

Mở từ trang nhiều luồng (kéo biểu tượng hàng đợi vào). Hộp thoại nền sáng **"2 Data Queue"**:

- **Queue Column number** – bảng **No. / Data Type / Queue Name**: "1 | string | queue0" (ô tên đang chọn, viền cam) và "2 | string | queue1"; Data Type là ô chọn (int / float / string); nút ⊗ mỗi dòng và nút **+** để thêm.
- **Queue Row Number** – **Queue Cache Row Number**: ô số 256 (số dòng tối đa của hàng đợi).
- Nút **Confirm** và **Clear** ở dưới.

Hàng đợi vào trước ra trước. Module Gửi dữ liệu đưa dữ liệu vào; nhiều luồng cùng đẩy vào thì dữ liệu chỉ được lấy ra khi mọi hàng đợi đều có dữ liệu, để giữ đúng thứ tự ghép.

### 1.53 Thời gian chạy (tr. 65)

Ở màn hình chính, bấm vùng thời gian trên thanh trạng thái để mở **Time Consuming View**: thời gian công cụ và thời gian thuật toán của từng module và của cả luồng.

---

## 2. Hộp thoại tham số của từng công cụ

Mọi công cụ dùng khung hộp thoại chung (mục 1.17–1.18): tiêu đề "số thứ tự + tên module", các tab **Basic Params / Run Params / Result Show** (một số công cụ có thêm tab **Feature Model / Feature Template / Model Settings**), ba nút **Continue / Execute / Confirm** ở chân. Phần dưới đây chỉ tả những gì riêng của từng công cụ. Khi tài liệu có ảnh "cảnh chạy", ảnh đó gồm vùng luồng bên trái (khối module nối dây cam) và vùng ảnh bên phải với kết quả vẽ chồng.

Quy ước màu kết quả vẽ trên ảnh: **khung ROI xanh dương**, **kết quả OK xanh lá** (đường, điểm, khung khớp), **NG đỏ**, điểm biên là dấu **+** nhỏ xanh lá, chữ kết quả màu xanh lá ở góc trên trái khung ảnh.

### 2.1 Thu nhận ảnh (Acquisition)

#### Image Source – Nguồn ảnh (tr. 69)

Hộp thoại "0 Image Source", không chia tab:

- **Basic Params:**
  - **Image Source** – ô chọn: **Local Image** (ảnh cục bộ), **Camera**, **SDK** (ảnh do chương trình ngoài đưa vào qua SDK).
  - **Relate Camera** – ô chọn camera toàn cục ("Please Enter"), cạnh đó là biểu tượng máy ảnh xám để mở Quản lý camera.
  - **Controlled Exposure** – ô liên kết (mắt xích): lấy giá trị phơi sáng từ module khác / script (chỉ kiểu float).
  - **Controlled Gain** – ô liên kết độ lợi, như trên.
  - **Output Mono8** – công tắc: xuất thêm ảnh xám khi camera là camera màu.
- **Trigger Settings:**
  - **Character Trigger Filter** – công tắc: cho phép giao tiếp ngoài điều khiển module. Khi bật có **Input character** (nguồn chuỗi) và **Trigger character** (để trống = chuỗi nào cũng kích hoạt; đặt chuỗi thì chỉ chuỗi khớp mới kích hoạt).
- Khi chọn **Local Image**: vùng kết quả đổi thành "General Parameter"; góc trên phải vùng ảnh có ba nút: **nạp một ảnh**, **nạp thư mục ảnh**, **xóa hết ảnh**. Tham số: **Pixel Format** (Mono8 / RGB24), **Fetch Interval** (ms giữa hai lần lấy ảnh), **Solution-saved Image** (lưu kèm ảnh cục bộ khi lưu giải pháp), **Auto Switch** (tự sang ảnh kế).
- Khi chọn **Camera**: phải tạo camera toàn cục trước (Camera Set trên thanh công cụ). Nên chỉnh tham số camera trên phần mềm MVS rồi đồng bộ.

#### Multi-image Acquisition – Thu nhiều ảnh (tr. 71)

Hộp thoại "7 Multi-image Acquisition", có thanh cuộn:

- **Input Config:** **Image Source** (Camera / ảnh cục bộ), **Relate Camera** (biểu tượng máy ảnh cạnh ô), **Acquisition Rate** – 1000 (ms giữa hai lần chụp). Với ảnh cục bộ có **Fetch Quantity** (3–8 ảnh) và **Image Path**.
- **Image Config 1** (mỗi ảnh một nhóm, biểu tượng thùng rác bên phải để xóa nhóm): **Camera Exposure** 0.00, **Camera Gain** 0.00, **Light Device** (ô chọn bộ điều khiển đèn, cạnh đó là biểu tượng thanh trượt để mở cấu hình đèn), **Trigger Time(ms)** 500, **Light Channel** 1, **Light Brightness** 0, **Distribution Angle** 0.00 (góc phân bố các camera), **Irradiation Angle** 0.00 (góc chiếu sáng). Dùng để chụp nhiều ảnh với độ sáng / góc chiếu khác nhau.

#### Image Output – Xuất ảnh (tr. 73)

Hộp thoại "6 Image Output", hai tab **Basic Params / Render Settings**, có thanh cuộn. Nhóm **Image Saving Settings**:

- **Save Image Enable** (bật) – mặc định tắt: chỉ xuất ảnh, không lưu.
- **Save Trigger** – công tắc: lưu theo điều kiện (liên kết với kết quả Kiểm tra điều kiện).
- **Debug Save** – lưu dữ liệu nhị phân.
- **Generate Directory** – tạo thư mục theo tháng / ngày.
- **Synchronous Storage** – lưu đồng bộ (tức thời).
- **Save Render Image** (bật) → **Render Image Path** "C:\Users\Public\Pictures\V…" (biểu tượng thư mục cam), **Render Image Naming** (ô liên kết + ô chọn hậu tố "Num"), **Render Image Cache**.
- Tương tự cho ảnh gốc: **Save Original Image**, **Original Image Path**, **Original Image Naming**, **Original Image Cache**.
- **Number of Images Buffer** (hàng đợi khi lưu bất đồng bộ), **Save Mode** (đầy thì ghi đè ảnh cũ hay dừng lưu), **Disk Freespace** + **Storage Unit** (MB / GB), **Max. Storage Days** (tự xóa ảnh cũ), **Save Format** (BMP / JPEG), **File Naming** (tiền tố tự đặt hoặc dữ liệu module, hậu tố số thứ tự / ngày; lưu theo trigger thì tên có OK / NG, ví dụ IMG-OK-1), **Pixel Format** (Mono8 / RGB24), **Image Magnification Type** (kích thước ảnh gốc / theo kích thước giao diện / tự đặt hệ số nét và chữ).
- Tab **Render Settings:** **Text Setting** – nội dung chữ vẽ lên ảnh lưu, màu, cỡ chữ, vị trí X / Y; **Previous Storage Settings** – lưu kèm kết quả của module phía trước (ví dụ ảnh có đường tròn tìm được).

#### Image Buffer – Bộ đệm ảnh (tr. 74)

Hộp thoại "4 ImageBufferModule", tab **Basic Params / Result Show**:

- **Image Input** → **Input Source** "5 ImageSource.ImageDat(a)".
- **Cache Set** → **Cache Enable** (ô liên kết, ví dụ "5 ImageSource.width[]"; 0 = tắt, 1 = bật, mặc định 1 khi không liên kết), **Cache Quantity** 5.
- Mỗi lần chạy lưu một ảnh, tối đa **15 ảnh**, ảnh mới đè ảnh cũ nhất. Module phía sau có thể lấy bất kỳ ảnh nào trong 15 ảnh, giúp truy lại ảnh bị phán sai khi gỡ lỗi.

#### Light Source – Nguồn sáng (tr. 75)

Không có ảnh hộp thoại riêng; ảnh minh họa là một luồng dọc bốn module: **"0 Format…" → "1 LightM(odule)…" → "2 Image…" → "3 LightM…"** (khối xanh lá, nối dây cam).

- Đèn phải tạo trước ở Quản lý bộ điều khiển.
- **Đèn sáng liên tục:** bật đèn, chỉnh độ sáng, đặt module Nguồn sáng trước module Nguồn ảnh.
- **Đèn chớp (strobe):** đặt một module Nguồn sáng trước và một sau Nguồn ảnh. Module Định dạng xuất OK / NG; module trước bật đèn, module sau tắt đèn.
- **Channel Parameters:** **Output Type** (xuất khi OK / khi NG), **Trigger Character** (trạng thái module đăng ký có kích hoạt đèn không; gõ OK hoặc NG theo Output Type), **Trigger Time** (thời gian sáng sau khi kích hoạt). Không kích hoạt lần hai trong thời gian sáng, nếu không đèn tắt sớm.

### 2.2 Định vị (Location)

#### Bảng công cụ nhóm Locating (tr. 76)

Bảng nổi nền tối, tiêu đề "| Locating", lưới 3 cột biểu tượng cam kèm tên rút gọn: **High Prec(ision Match), Fast Match, Gray Mod(el Match)** / **Mark Loc(ation), Circle Sea(rch), Line Search** / **Blob Anal(ysis), Caliper, Edge Sear(ch)** / **Position F(ixture), Rectangle (Search), Peak Sear(ch)** / **Edge Inte(rsection), Parallel Li(nes), Quadrilat(eral)** / **Line Searc(h Group), Multi-line, Blob Labe(l)** / **Path Extra(ction), Find Angl(e Bisector), Find Medi(an Line)** / **Calculate (Parallel Lines), Find Verti(cal Line)**.

#### Feature Match – Khớp đặc trưng: Fast Match / High-Precision Match (tr. 77–84)

Dùng cạnh của ảnh làm mẫu, tìm vật giống mẫu trong vùng tìm. **Fast Match** nhanh; **High-Precision Match** chính xác hơn, chậm hơn.

**Tạo mẫu (ảnh tr. 79, có chú thích đỏ theo bước):**

1. Bấm đúp module "1 Fast Mat(ch)" trong luồng.
2. Hộp thoại "1 Fast Match" có bốn tab **Basic Params / Feature Model / Run Params / Result Show**. Ở tab **Feature Model**: thanh nút **Create** (+) và **Load** (tải mẫu); danh sách mẫu ("0 New Temp" kèm mũi tên lên / xuống và ⊗); ô xem trước mẫu (hình vật được tô viền xanh lá) và hai nút **Edit Model**, **Delete All**. Bấm **Create**.
3. Cửa sổ **"ModelSettings"** mở ra (nút phóng to, ×). Hàng trên chọn ảnh: **Current Image / Other Images**, công tắc **Template Image Saving** (lưu ảnh mẫu kèm mẫu), nút tải lên.
4. Hàng công cụ vẽ (từ trái): di chuyển ảnh, mặt nạ quạt / tròn, mặt nạ chữ nhật, mặt nạ đa giác, chọn tâm khớp (match point), tạo mô hình, tẩy điểm đường viền, xóa toàn bộ vùng, hoàn tác, làm lại; bên phải là phóng to / thu nhỏ / 1:1 / vừa khung. Vùng ảnh ở giữa (ảnh có nhiều vật; vùng mẫu tô xanh dương). Góc trên phải ảnh ghi kích thước "715 * 546", dưới ảnh ghi "(x,y): (--,--) Gray: 0".
5. Cột phải: danh sách hình vẽ ("Rect", mắt, nút xóa) và **Settings**: **Scale Mode** (Auto), **Feature Scale** 5.0 (độ thô 1–20, 1 = mịn nhất; càng lớn càng thưa điểm, càng nhanh), **Thresh Mode** (Auto), **Contrast Threshold** 12 (1–255, càng lớn càng bỏ nhiều điểm đặc trưng). Nút **Confirm**.

**Run Params – cơ bản:** **All Search Mode** (khớp mọi mẫu, xuất kết quả tốt nhất), **Min. Match Score** (0–1, mặc định 0.5), **Max. Match Number** (1–200, mặc định 1), **Match Polarity** (Considered / Ignored), **Angle Range** (mặc định −180° đến 180°), **Scale Range** (mặc định 1.0–1.0; bản chính xác cao có thêm Scale X / Y).

**Run Params – nâng cao:** **Max. Overlap Rate** (0–100, mặc định 50), **Sort** (theo điểm giảm dần / theo góc / theo X tăng dần / theo X rồi Y tăng dần), **Threshold Type** (tự động / theo mẫu / thủ công), **Clutter Considered** (tính cả đặc trưng nhiễu, có ba-via thì điểm giảm), **Extension Threshold** (cho phép vật lẹm ra mép ảnh, > 30 bảo đảm tìm được), **Timeout Control** (0–10000 ms, 0 = tắt), **Contour Enabled** (hiện điểm đường viền; tắt thì chỉ vẽ khung khớp, chạy nhanh hơn).

**Kết quả (ảnh tr. 82):** ảnh 1920 × 1080 có nhiều nắp tròn; mỗi vật tìm được có **khung chữ nhật xoay xanh lá**, đường viền mẫu xanh lá và chữ "MatchPoint:(869.868,200.949) ,Angle:0.200". Bảng kết quả: **Number | MatchBoxCenterX | MatchBoxCenterY | MatchPointX | MatchPointY | (MatchBoxAngle, MatchScale, Score…)**, mỗi vật một dòng. Góc là góc xoay so với mẫu, xoay chiều kim đồng hồ là dương.

#### Greyscale Match – Khớp ảnh xám (tr. 85)

Mẫu dựa trên mức xám từng pixel; hợp khi nhiều vật giống nhau nhưng mức xám khác, hoặc ảnh mờ, đường viền không rõ. Cách tạo mẫu giống Feature Match. Tham số riêng: **Numb Level** (số tầng kim tự tháp, 1–8, mặc định 5, không nên dưới 3), **Angle Step** (bước góc khi tìm, mặc định 8; lớn thì nhanh nhưng dễ sót), cùng Min. Match Score, Max. Match Number, Angle Range, Max. Overlap Ratio, Sort Type, Match Polarity, Overtime Control.

#### Mark Location – Định vị Mark (tr. 86–89)

Định vị dấu hình chữ thập hoặc chữ nhật. Hộp thoại "1 Mark Find", tab **Basic Params / Feature Template / Run Params / Result Show**. Ở tab Feature Template (ảnh có đánh số đỏ):

1. Nút **+ New Model** (vùng 1).
2. Ba nút tải mẫu / xuất / xóa (vùng 2). Khung trống có hình núi và chữ xanh "Create Model First".

Cửa sổ **ModelSettings**:

3. Hàng chọn: ô hình mặt nạ **Cross Mark** (chữ thập rỗng / đặc, hoặc chữ nhật), **Current Image / Other Images**.
4. Hàng công cụ: di chuyển ảnh, tạo mô hình, tẩy điểm viền, xóa mặt nạ tẩy, hoàn tác, làm lại.
- Ảnh hiển thị mặt nạ chữ thập xanh dương trùm lên dấu cần tìm (cạnh dấu phải nằm trong vùng xanh). Bên phải: "Cruciform" + mắt, và **Settings**: **FeatureMatchType** (Match), **Scale Mode** (Auto), **Speed Scale** 3.0, **Accuracy Scale** 3, **Thresh Mode** (Auto), **Contrast Threshold** 20, nút **Advance Param**, nút **Confirm**.

Tham số mẫu: **Location Mode** (nhanh / chính xác cao), **Scale Mode**, **Roughness scale** (1–20), **Fine Scale** (chỉ chế độ chính xác cao, ≤ độ thô), **Threshold Mode**, **Contrast Threshold**, **Rotation Angle**, **Rotation Step** (0.1–1°), **Projection Interval** (1–10), **Mark Type** (chữ thập rỗng / đặc). Run Params như Feature Match (Angle Range mặc định −90° đến 90°), thêm **Location Type** (ánh xạ trực tiếp: nhanh, kém chính xác / hiệu chỉnh lần hai: chậm, chính xác). Result Show có các kiểm tra: số lượng, góc, tỉ lệ X / Y, điểm, tọa độ điểm khớp / tâm.

#### Circle Search – Tìm vòng tròn (tr. 90)

Cảnh chạy: luồng "0 Image…" → "1 Find Ci(rcle)…" (khối đang chọn viền cam). Trên ảnh chi tiết xám, ROI là **khung vuông xanh dương** bao quanh lỗ tròn đen, bên trong là vành **nhiều caliper nhỏ xanh dương** xếp quanh vòng tròn, điểm biên **+ xanh lá** trên mép lỗ, dấu **+ xanh lá** ở tâm.

Run Params: **Sector Radius** (bán kính trong / ngoài của vành ROI), **Edge Type** (Strongest / Last / First – mạnh nhất, xa tâm nhất, gần tâm nhất), **Edge Polarity** (Dark to light / Light to dark / Any), **Edge Threshold** (0–255), **Filter Size** (≥ 1), **Calipers Number**, **Reject Number** (số điểm sai lệch lớn bị loại khi khớp), **Initial Locating** (định vị thô tâm ban đầu; thường tắt nếu đã có Hiệu chỉnh vị trí), **Subsampling Coefficient**, **Circle Locating Sensitivity**, **Distance to Remove** (khoảng cách tối đa của điểm tới đường tròn khớp), **Projection Width** (độ rộng caliper), **Initial Fit** (Partial / Global), **Fit Mode** (Least squares / Huber / Tukey). Mỗi lần chỉ tìm một vòng tròn; nhiều vòng thì dùng vòng lặp.

#### Line Search – Tìm đường thẳng (tr. 92)

Cảnh chạy: ROI là **dải chữ nhật xanh dương** chia thành nhiều caliper dọc theo mép trên chi tiết; đường tìm được là **vạch xanh lá** nằm trên mép, có các dấu **+** xanh lá.

Run Params như Circle Search, thêm **Revert Find Orient** (đảo điểm đầu / cuối), **Angle Normalization** (góc ra −90°…90° thay vì −180°…180°). Kết quả: **Starting Point X/Y, End Point X/Y, Line Angle, Fit Error** (RMS).

#### Blob Analysis – Phân tích Blob (tr. 94)

Cảnh chạy: luồng "0 Image…" → "1 Blob1"; ảnh nền sáng có bốn vết đen dài, mỗi vết có **khung chữ nhật xoay xanh lá** bao quanh.

Run Params:

- **Threshold Mode:** không nhị phân (ảnh đã nhị phân) / **Single** / **Double** / **Auto** / **Soft (fixed)** / **Soft (relative)**, với **Low Threshold**, **High Threshold**.
- **Polarity:** Dark blobs on light background / Light blobs on dark background.
- **Number of Found Blobs**, **Min. Hole Area**, **Contour Output Enable**, **Blob Image Output**.
- Lọc theo đặc trưng (mỗi đặc trưng có công tắc Enable và khoảng min–max): **Area, Contour (chu vi), Major / Minor axis, Circularity, Rectangularity, Barycenter offset, Axis ratio**.
- **Sort feature** (diện tích, chu vi, độ tròn, độ chữ nhật, tâm X / Y, góc hộp, rộng / cao hộp, đỉnh trên trái, mô men bậc hai, góc trục chính, tỉ lệ trục) + **Sort mode** (tăng / giảm / không).
- **Connectivity** (4 / 8 liên thông), **Min. Overlap Rate** (lọc blob cắt mép ROI, ví dụ 50 = bỏ blob có dưới 50 % diện tích trong ROI).

Kết quả: Total Area, Area, Perimeter, Barycenter X/Y, Angle, Major/Minor Axis, Roundness, Rectangularity. Nhiều ROI dính nhau được coi là một ROI.

#### Caliper (tr. 97)

Cảnh chạy: luồng "0 Image…" → "1 Caliper1"; ROI là **dải chữ nhật đứng xanh dương** cắt ngang chi tiết, vạch **xanh lá** dọc theo cạnh tìm được.

Run Params: **Edge Mode** (Single edge / Edge pair), **Filter Size**, **Edge Threshold**, **Edge Polarity**, **Edge Pair Width** (chỉ có tác dụng khi bật một kiểu chấm điểm), **Max. Result Number**, **Sort Method** (điểm tăng / giảm, theo chiều thuận / ngược), **Projection Direction** (trên xuống dưới / trái sang phải theo hệ trục ROI), **Blurred Edge** (tăng khả năng bắt cạnh mờ, chậm hơn), **Score Enable** – một cạnh: contrast, position, relative position, gray score; cặp cạnh: normalized position, normalized relative position, spacing, spacing difference, relative spacing difference. Mỗi kiểu chấm điểm có 6 tham số: kiểu đường cong (tăng / giảm), điểm bắt đầu, giữa, kết thúc, điểm cao nhất, thấp nhất.

Kết quả: tọa độ đầu / cuối cạnh, Edge Polarity (1 tối → sáng, 2 sáng → tối), Measured Width, Score (căn bậc n của tích các điểm), Edge Status (1 tìm thấy, 2 không).

#### Edge Search – Tìm cạnh (tr. 100)

Cảnh chạy: ROI **chữ nhật xanh dương** vắt qua ranh giới đen / xám; cạnh tìm được là **vạch xanh lá** nằm ngang. Tham số: Filter Size, Edge Threshold, Edge Polarity, **Edge Type** (Strongest / Last / First / All), **Find Direction** (trên xuống / trái sang), **Min. Edge Score**, **Max. Result Number**, **Sort Method**.

#### Position Correction / Position Fixture – Hiệu chỉnh vị trí (tr. 101–103)

Hộp thoại **"2 Position Fixture"**, tab **Basic Params / Result Show**. Luồng cạnh đó: "0 Image S…" → "1 Fast Mat(ch)" → "2 Position…".

- **Position Correction:**
  - **Choose Mode** – **By Point** (đang chọn) / **By Coordinate** (dùng X, Y rời).
  - **Origin** – ô liên kết "1 Fast Match1.Match Poi(nt)".
  - **Angle** – "1 Fast Match1.MatchBox(Angle)".
  - **ScaleX**, **ScaleY** – ô liên kết (trống; Khớp chính xác cao tự đăng ký tỉ lệ).
  - **Create Reference** – nút (khung đỏ chú thích): lấy vị trí khớp hiện tại làm điểm / khung chuẩn.
- Nguyên lý: lấy điểm khớp + góc khung khớp lúc tạo chuẩn làm gốc; khi chạy, độ lệch giữa điểm chạy và điểm chuẩn dùng để dịch / xoay ROI của các module phía sau (module phía sau bật **Position Fixture** ở Basic Params).

#### Rect Search – Tìm hình chữ nhật (tr. 104)

Tìm hình chữ nhật trong ảnh. Detection Parameter: **Edge Pair Type**, Edge Polarity, Edge Threshold, **Caliper Number**, Filter Size, Projection Width, Reject Number, Distance to Remove, Initial Fit, Fit Mode.

#### Peak Search – Tìm đỉnh (tr. 105)

Tìm điểm nhô cao nhất của vật trong vùng. Tham số: Filter Size, Edge Threshold, Edge Polarity, **Scan Width**. Kết quả: **Peak X/Y**, **Peak Score**, **Peak Polarity**, **Peak Distance** (khoảng cách từ đỉnh tới cạnh ROI theo hướng tìm), **Edge Number**.

#### Edge Intersection – Giao điểm cạnh (tr. 106)

Tìm giao điểm của hai cạnh (hoặc phần kéo dài). **ROI Area**: một ROI (tìm cả hai đường trong một vùng) hoặc hai ROI (mỗi đường một vùng); **Search Mode** riêng cho cạnh 1 / cạnh 2; mỗi cạnh có Edge Type, Edge Polarity, Edge Threshold, Calipers Number, Filter Size, Projection Width, Reject Number, Distance to Remove, Initial Fit, Fit Mode. Kết quả: **Edge Intersection X/Y**, điểm đầu / cuối hai đường, **Line 0/1 Angle**.

#### Parallel Lines Search – Tìm cặp đường song song (tr. 107)

Tìm hai đường gần song song trong dung sai góc và vẽ thêm đường giữa. Tham số: Edge Pair Type, Edge Polarity, Edge Threshold, Calipers Number, **Max. Angle Tolerance**, Reject Number, Distance to Remove, Filter Size, Projection Width, Initial Fit, Fit Mode.

#### Quadrilateral Search – Tìm tứ giác (tr. 108–109)

Tìm bốn cạnh thẳng trong vùng tứ giác; xuất điểm đầu / cuối từng cạnh và tâm tứ giác. **Select Edge** chọn cạnh 0 / 1 / 2 / 3 rồi đặt tham số riêng cho cạnh đó: Edge Type, Edge Polarity, Edge Threshold, Filter Size, Calipers Number, Projection Width, Reject Number, Distance to Remove, Initial Fit, Fit Mode.

#### Line Group Search – Tìm nhóm đường (tr. 110)

Tìm nhiều đoạn, gom điểm biên của chúng để khớp thành một đường; hỗ trợ nhiều ROI và nhiều bộ tham số.

#### Multi-line Search – Tìm nhiều đường (tr. 110)

Tìm nhiều đường trong một ảnh. Tham số: **Filter Kernel Half Width**, **Projection Length**, **Absolute / Relative Edge Threshold**, **Edge Polarity** (trắng → đen, đen → trắng, "&" cả hai trong cùng đoạn, "/" một trong hai), **Edge Angle Tolerance**, **Edge Distance Tolerance**, **Max. Line**, **Coverage Rate**, **Linear Rotation Tolerance**, **Fit Mode** (Huber / Tukey).

#### Blob Label Analysis – Phân tích nhãn Blob (tr. 111)

Như Blob, thêm hai kết quả **nhãn loại** và **giá trị nhãn**; thường dùng sau Phân vùng ảnh học sâu. Basic Params: **Category Name** và **Gray Value** (đăng ký từ phân vùng học sâu hoặc nhập tay). Run Params như Blob.

#### Path Extraction – Trích đường đi (tr. 113–115)

Lấy điểm cách đều hoặc tìm điểm biên dọc theo đường vẽ sẵn (gồm nhiều đoạn thẳng và cung); dùng với Khớp đặc trưng + Hiệu chỉnh vị trí (ví dụ đường bôi keo). Trong ModelSettings → Edit Model: vẽ polyline và cung bằng hai công cụ vẽ, bấm tạo mô hình, OK. Training Parameter: **Number of Path Points** (2–300), **Position Offset** (−1000…1000), Edge Polarity, Edge Threshold, **Caliper Height**, **Caliper Width**, Filter Size. Run Params: **Extraction Method** – lấy điểm cách đều / tìm điểm biên; **Output Arc Params** (xuất tâm và góc cung).

#### Ảnh minh họa các công cụ định vị theo cạnh (tr. 104–112)

Mỗi ảnh gồm vùng luồng hai khối ("0 Image…" xanh lá → khối công cụ đang chọn, viền cam, nối bằng dây cam có mũi tên) và vùng ảnh:

- **Rect Search** (khối "1 Rectangl(e Search)"): ảnh nền đen có miếng chữ nhật sáng nằm xiên. ROI là **khung chữ nhật xoay xanh dương** bao ngoài; bốn cạnh tìm được vẽ **viền xanh lá** dày đặc dấu **+** xanh lá (điểm biên dùng để khớp), vài dấu **+ đỏ** ở góc là điểm bị loại; dấu + xanh lá ở tâm.
- **Peak Search** ("1 Peak Sea(rch)"): ROI **vuông xanh dương** đặt ở góc trên trái của một khối đen trên nền xám; đỉnh tìm được là dấu **+ xanh lá** ở mép trên, kèm vài điểm biên nhỏ.
- **Edge Intersection** (khối "1 Caliper…"): hai ROI **chữ nhật xanh lá** đặt vuông góc (một ngang theo mép trên, một dọc theo mép trái của chi tiết). Mỗi ROI có hàng điểm biên **+**, điểm bị loại màu đỏ; giao điểm ở góc chi tiết đánh dấu nhỏ.
- **Quadrilateral Search** (khối "1 Find Pa(rallel)…"): ROI **vuông lớn xanh dương** bao cả chi tiết; ba đường **ngang xanh lá** (mép trên, đường giữa, mép dưới), dấu **+** xanh lá là điểm dùng, **+ đỏ** là điểm loại.
- **Quadrilateral Search (tr. 109)** ("1 Find Q(uadrilateral)…"): miếng chữ nhật sáng nằm xiên; bốn ROI **chữ nhật xanh lá** dọc bốn cạnh, các đường tìm được xanh lá cắt nhau, tâm tứ giác ở giữa.
- **Line Group Search** – hộp thoại **"1 Find Line Group"**, tab Basic Params / Run Params / Result Show. Nhóm **Image Input** (Input Source "0 Image Source1.ImageData"); nhóm **Line Find List** – bảng **Number | Type | Param Settings**: dòng "1 | Line | [Basic Params] [Run Params]" (hai nút mở tham số riêng của đường đó) và nút ⊗; nút **+** để thêm đường. Vùng ảnh cạnh bên: một ROI dải ngang xanh dương chia nhiều caliper ở mép trên chi tiết.
- **Multi-line Search** ("1 Find M(ulti-line)…"): ROI **chữ nhật đứng xanh dương** vắt qua chi tiết; hai đoạn **xanh lá ngắn** ở mép trên và mép dưới, mỗi đoạn có dấu +.
- **Blob Label Analysis** (tr. 112): màn hình chính với luồng "0Image S…" → "1DL Imag(e Segmentation)" → "2Blob Lab(el)". Vùng ảnh (chọn nguồn "Blob Label Analy(sis)", kích thước 1292 × 390): ảnh đen có ba vệt nhỏ viền xanh lá; góc trên trái ghi chữ xanh lá "Blob Label:2 ,Area:1314 / Blob Label:2 ,Area:182 / Blob Label:1 ,Area:87". Bảng kết quả: **Number | ClassLabel | Tag | Area | Perimeter | CentroidX | CentroidY | Angle**, ví dụ "0 | 2 | 2 | 1314.000 | 203.498 | 58.127 | 243.425 | 4.764".
- **Path Extraction** (tr. 114–115): luồng dọc "0 Image…" → "1 Fast M(atch)…" → "2 Positio(n Fixture)…" → "3 Path Ex(traction)…" (khối cuối đang chọn). Cửa sổ **ModelSettings**: nút **Current Image / Other Images**; hàng công cụ: con trỏ, **vẽ đường gấp khúc**, **vẽ cung**, tạo mô hình (dấu tích), xóa, hoàn tác, làm lại; phóng to / thu nhỏ / 1:1 / vừa khung. Ảnh 715 × 546 có hai đường vẽ **xanh dương** bao quanh hai vật chữ nhật (đỉnh là các chấm xanh). Cột phải là danh sách **Path1**, **Path2**, mỗi dòng có mũi tên lên / xuống (cam) để đổi thứ tự. Dưới cùng "x: -- y: -- Gray: 0" và nút **OK**.

#### Find Angle Bisector – Tìm phân giác (tr. 117)

Hộp thoại (ảnh ghi nhầm tiêu đề "3 Find Median Line", cùng mẫu), tab **Basic Params / Result Show**:

- **Image Input** → **Input Source** "0 Image Source1.ImageData".
- **Line 1 Input** → **Input Mode**: ba nút chọn **Line** (đang chọn) / **By Point** / **By Coordinate**; **Select Line**: ô liên kết "1 Line Search1.OutputLin(e)".
  - **Line:** đăng ký thẳng một đường từ module trước.
  - **By Point:** đăng ký hai điểm (đầu, cuối).
  - **By Coordinate:** đăng ký bốn tọa độ X, Y của điểm đầu và điểm cuối.
  - Chọn một kiểu rồi chuyển sang kiểu khác thì module tự lấy nguồn tương ứng.
- **Line 2 Input** – giống Line 1.
- Tab Result Show: bật hiển thị, màu, độ trong suốt.

Cảnh chạy (tr. 118): luồng "0Image S…" tách hai nhánh xuống "1Line Sear(ch)" và "2Line Sear(ch)", hai nhánh hợp lại vào "3Find Ang(le Bisector)". Ảnh 768 × 576 (bo mạch) có hai đường xanh lá và đường phân giác xiên; bảng kết quả **Number | AngleBisectorStartPointX | AngleBisectorStartPointY | AngleBisectorEndPointX…** ("0 | −410.416 | 0.000 | 170.935").

#### Find Median Line – Tìm đường giữa (tr. 118)

Tìm trung điểm của điểm đầu hai đường và trung điểm của điểm cuối hai đường, rồi nối hai trung điểm thành đường giữa. Hộp thoại giống Tìm phân giác (Input Source; Line 1 / Line 2 Input với ba kiểu Line / By Point / By Coordinate).

Cảnh chạy (tr. 119): luồng "0Image S…" tách hai nhánh "1Line Sear(ch)" / "2Line Sear(ch)", hợp vào "3Find Me(dian Line)". Ảnh 2592 × 2048: thanh kim loại sáng nằm xiên có một lỗ tròn nhỏ, một khe dài và một lỗ tròn lớn; đường giữa **xanh lá mảnh** chạy dọc thân thanh. Bảng kết quả **Number | LineMidStartPointX | LineMidStartPointY | LineMidEndPointX | LineMidEndP(ointY)** ("0 | 2.764 | 798.333 | 2579.768 | 1474.589"). Thanh trạng thái: "Component Config Completed  Flow 23.29ms | Tools 0.08ms | Algorithm 0.00ms".

#### Calculate Parallel Lines – Tính đường song song (tr. 120–121)

Hộp thoại **"3 Calculate Parallel Lines"**, tab **Basic Params / Result Show**:

- **Image Input** → Input Source "0 Image Source1.ImageData".
- **Calculation Method** → **Method Select** (ô thả xuống):
  - **A distance from the line** – từ một đường và khoảng cách (pixel) sinh hai đường song song phía trên và phía dưới. Khi chọn kiểu này chỉ hiện nhóm **Line Input** (Input Mode Line / By Point / By Coordinate; Select Line "1 Line Search1.OutputLin(e)") và ô khoảng cách.
  - **A point outside the line** – đường song song đi qua một điểm cho trước. Khi chọn kiểu này hiện thêm nhóm **Point Input**: Input Mode **By Point** / **By Coordinate**, ô **Point** liên kết "1 Line Search1.Linear Cor(…)"; bên dưới là nhóm **Line Input**.
- Đáy hộp thoại: **Continue / Execute / Confirm**.

#### Find Vertical Line – Tìm đường vuông góc (tr. 122–123)

Hộp thoại **"3 Find Vertical Line"**, tab **Basic Params / Result Show**:

- **Image Input** → Input Source.
- **VerticalLine Type** → **Type Select**: hai nút chọn xếp dọc
  - **Point Perpendicular** – đường vuông góc với đường đã chọn và đi qua điểm đã chọn; hiện thêm nhóm **Point Input** (By Point / By Coordinate, ô Point "1 Line Search1.Linear Cor…") và nhóm Line Input.
  - **Perpendicular Bisector** – trung trực của đoạn thẳng; chỉ cần nhóm **Line Input** (Line / By Point / By Coordinate, Select Line "1 Line Search1.OutputLin(e)").
- Cách đăng ký điểm / đường giống Tìm phân giác.

Trang 122 còn có ảnh hộp thoại **"3 Parallel Line Search"** đặt trên luồng (0Image S… → 1Line Sear… / 2Line Sear… → 3Parallel L…), tab **Run Params**: Edge Pair Type **Strongest Edge**, Edge 0 Polarity **Both**, Edge 1 Polarity **Both**, Contrast Threshold **5**, Caliper Number **6**, Max. Angle Difference **1**, Reject Number **0**, dòng "Advance Param ⌄" thu gọn; góc trái dưới có biểu tượng khôi phục mặc định. Thanh trạng thái "Flow 114.29ms | Tools 4.10ms | Algorithm 3.75ms", thanh trượt thu phóng 100%.

### 2.3 Đo lường (Measurement)

#### L2C Measure – Đo đường – tròn (tr. 124–127)

Trả về khoảng cách vuông góc và tọa độ giao điểm giữa một đường và một đường tròn.

Hai cách dựng giải pháp:

1. **Đăng ký (subscription):** luồng "0 Image…" tách hai nhánh "1 Find Ci(rcle)…" và "2 Find Li(ne)…", hợp lại vào "3 L2C Me(asure)…". Ảnh kết quả: thanh kim loại sáng, mép trên có đường **xanh lá** nằm ngang, lỗ tròn đen viền **xanh lá** có dấu + ở tâm, và một **đoạn thẳng đứng xanh lá** nối tâm tròn lên đường (khoảng cách vuông góc).
   - Kiểu nhập đường / tròn: **By line or circle** (lấy thẳng kết quả Tìm đường / Tìm tròn); **By point** (điểm đầu, điểm cuối, góc của đường – tự nhập hoặc liên kết); **By coordinate** (X/Y điểm đầu và điểm cuối); **By parameter** (tâm và bán kính tròn).
   - Ở cách này **Run Params không có hiệu lực**, không cần chỉnh.
2. **Vẽ (Draw):** luồng chỉ hai khối "0 Image…" → "3 L2C Me…". Trong hộp thoại chọn kiểu nhập **Draw** rồi vẽ ROI trực tiếp: ảnh có một dãy **sáu ô chữ nhật đứng xanh dương** (các caliper tìm đường) dọc mép trên thanh và một **ROI vành khuyên xanh dương** dạng bánh răng nhỏ quanh lỗ tròn; đường và tâm tìm được màu xanh lá.

**Kết quả xuất:** góc giữa đường nối (đường – tâm) với phương ngang; khoảng cách vuông góc từ tâm đến đường; tọa độ giao điểm của đường và tròn; tọa độ hình chiếu của tâm lên đường.

**Run Params** (chỉ dùng ở cách Vẽ) – ô **Select Type** chọn đối tượng để chỉnh: **Line** hoặc **Circle**.

- Khi Type = **Line**:
  - **Edge Type:** Strongest Edge (chỉ lấy tập điểm có gradient lớn nhất) / First Edge / Last Edge.
  - **Edge Polarity:** Dark to light / Light to dark / Any.
  - **Edge Threshold:** mặc định 5, khoảng 0–255; càng lớn càng chống nhiễu, càng ít điểm.
  - **Filter Size:** tối thiểu 1; tăng khi biên mờ hoặc nhiễu, nhưng nếu hai biên gần hơn kích thước lọc sẽ mất biên.
  - **Reject Number:** số điểm sai lệch lớn bị loại khỏi phép khớp; nên dùng kèm Distance to Remove.
  - **Distance to Remove:** khoảng cách pixel tối đa từ điểm đến đường; càng nhỏ càng loại nhiều.
  - **Initial Fit:** **Partial** (khớp theo đặc trưng cục bộ) / **Global** (khớp theo toàn bộ điểm).
  - **Fit Mode:** **Least squares / Huber / Tukey** – dùng lần lượt khi số điểm ngoại lai và độ lệch tăng dần.
- Khi Type = **Circle**:
  - **Edge Type:** Strongest Edge / Last Edge (tập điểm xa tâm nhất) / First Edge (gần tâm nhất).
  - **Edge Polarity, Edge Threshold, Filter Size, Reject Number:** như trên.
  - **Initial Locating:** bật thì dựa vào độ nhạy định vị và hệ số lấy mẫu để ước lượng tâm ban đầu; tắt thì lấy tâm ROI. Nếu trước đó đã có Định vị (Position Fixture) thì nên tắt.
  - **Subsampling Coefficient:** hệ số giảm mẫu K (lấy 1 điểm mỗi K điểm); càng lớn đường bao càng thưa, không nên đặt quá lớn.
  - **Circle Locating Sensitivity:** càng lớn càng loại nhiễu mạnh nhưng dễ làm định vị ban đầu thất bại.

#### L2L Measure / C2C Measure – Đo đường – đường, tròn – tròn (tr. 128)

Ảnh luồng: "0 Image…" tách hai nhánh "1 Find Li(ne)…" và "2 Find Li(ne)…", hợp vào "3 L2L Me(asure)…". Ảnh kết quả: thanh kim loại có khe dài và lỗ tròn; hai đường **xanh lá** nằm ngang ở mép trên và mép dưới.

#### Intensity Measure – Đo cường độ (tr. 129)

Luồng hai khối "0 Image…" → "1 Intensit(y Measure)…" (biểu tượng ô kẻ ngang xanh lá).

#### Pixel Count – Đếm điểm ảnh (tr. 130)

Màn hình chính "Flow0" (thanh luồng có nút chạy một lần, chạy liên tục, dừng; dấu +; mũi tên thu gọn). Luồng "0 Image…" → "1 Pixel C(ount)…". Ảnh 768 × 700: con chip SOP-8 chụp từ trên (chữ "6IBOAT9 / 9108V76", tám chân sáng), ROI **khung xanh lá** bao gần cả ảnh; dòng chữ xanh lá nhỏ ở mép trên "ModuleStatus:1 PixelNum:537600 Rate:1.000". Bảng kết quả **Number | Count | Ratio** ("0 | 537600 | 1.000"). Góc dưới ảnh: "X,0037 Y,0256 | R:007 G:007 B:007".

#### Edge Distance / Find Edge – Đo khoảng cách cạnh (tr. 131)

Luồng "0 Image…" → "1 Find Ed(ge)…". Ảnh: chi tiết xám có góc bo trên nền đen; ROI **chữ nhật đứng xanh dương** vắt qua chi tiết; hai cạnh tìm được là hai **đoạn ngang xanh lá** (mép trên và mép dưới) nối bằng **đường dọc xanh lá** ở giữa ROI (khoảng cách đo).

#### Histogram – Biểu đồ mức xám (tr. 132)

Màn hình chính "Flow1": luồng "0Image S…" → "1Histogra(m)…". Ảnh 715 × 546: khay nhiều vật nhỏ (đồng xu, đầu cos, khối nhựa), ROI **khung xanh dương** bao cả ảnh, chữ xanh lá nhỏ ở mép trên liệt kê ModuleStatus, MinValue, MaxValue, AvgValue, StdValue, PixelNum, Contrast. Ở vùng kết quả bên trái là ô biểu đồ **LumHistogram** (ô chọn ◢): lưới tối, đường cột xám, trục ngang 0–255, hai thanh trượt đầu–cuối. Bên phải là bảng **Number | ModuStatus | LumMin | LumMax | Lum(Avg)…** ("0 | 1 | 1 | 254"). Thanh trạng thái "Flow 91.59ms | Tools 0.65ms | Algorithm 0.53ms".

### 2.4 Tạo hình học (Geometry Creation)

#### Circle Fit / Line Fit – Khớp tròn, khớp đường (tr. 133)

Luồng dọc "0 Image…" → "1 Match2" → **"21000 Gro(up)…"** (khối nhóm có biểu tượng kính lúp, hai cổng vào / ra cam hai bên) → "4 Circle F(it)…". Ảnh: bánh răng sáng 10 răng trên nền tối, vòng tròn **xanh lá** khớp đi qua các đỉnh răng; các điểm dùng để khớp là dấu + xanh lá trên vòng, vài dấu **+ đỏ** là điểm bị loại; tâm có dấu + nhỏ.

#### Geometry Generation – Tạo hình (Line Fit) (tr. 134)

Luồng "0 Image…" → "1 Fast M(atch)…" → "2 Line Fit1" (đang chọn). Hộp thoại **"2 Line Fit"**, tab **Basic Param(s) / Run Params / Result Show**:

- **Image Input** → Input Source "0 Local.ImageData".
- **Fit Point** → **Input Mode** By Point (đang chọn) / By Coordinat(e); **Point** "1 Fast Match.Match Po(int)" (biểu tượng liên kết).
- Đáy: **Execute / Confirm**.

Ảnh 1624 × 1234: tấm kim loại có hai hàng năm lỗ tròn; hàng trên mỗi tâm lỗ đánh dấu + xanh lá, đường **xanh lá** đi qua năm tâm. Bảng **Number | LinePointStartX | LinePointStartY | LinePointEndX | LinePointEndY | L…** ("0 | 486.022 | 363.632 | 1178.628 | 363.743"). Thanh trạng thái "Flow: 15.99ms | Tool: 0.35ms | Algorithm: 0.04ms".

### 2.5 Đo tròn – tròn (C2C Measure, tr. 135)

Luồng "0 Image…" tách hai nhánh "1 Find Ci(rcle)…" và "2 Geome(try Creation)…", hợp vào "3 C2C M(easure)…". Ảnh: ổ bi / vòng đệm nhìn từ trên, nhiều vòng đồng tâm; một vòng **xanh lá** lớn ở mép ngoài và một vòng **xanh lá** nhỏ ở vành trong; tâm dấu + xanh lá.

### 2.6 Nhận dạng (Recognition)

#### Bảng công cụ Recognition (tr. 136)

Khung tối có tiêu đề "| Recognition", lưới ba cột biểu tượng cam:

- Hàng 1: **2D BcR** (mã 2D), **BcR** (mã vạch 1D), **OcR** (ký tự).
- Hàng 2: **DL Charac(ter Locating)…**, **DL Charac(ter Recognition)…**, **DL Code…** (biểu tượng nơ-ron có chữ nhỏ).
- Hàng 3: **DL Code…**, **DL Charac…**, **DL Charac…** (các biến thể đọc mã / ký tự bằng học sâu, chạy CPU hoặc GPU).

#### 2D BcR – Đọc mã 2D (tr. 136)

Luồng "0 Image…" → "1 2D BcR1". Ảnh: nhãn kim loại xám, số "02" lớn bên trái, mã **DataMatrix** ở giữa. ROI **khung xanh dương** bao mã; mã đọc được viền **xanh lá**, nội dung giải mã in chữ xanh lá ngay bên phải ("GA25…1C30T0502").

#### BcR – Đọc mã vạch (tr. 138)

Luồng "0 Image…" → "1 BcR1". Ảnh: nhãn linh kiện "2012 A 22uF / CL21A226MQQNNNE / ADCSIE6/0219 2,000pcs 1.25T" có mã QR góc phải. Mã vạch ở dưới được bao **khung xanh dương**, vạch tìm được tô **xanh lá**, chuỗi giải mã in chữ xanh lá chồng lên ("ADCSIE60219…002000").

#### OcR – Nhận dạng ký tự (tr. 140–142)

**Cửa sổ Character Models Training** (huấn luyện thư viện ký tự):

- Trên cùng: nút **Select Current Image / Select Other Images**.
- Hàng công cụ ảnh: con trỏ, vẽ khung chữ nhật; phóng to, thu nhỏ, 1:1, vừa khung.
- Ảnh 1280 × 1024: bảng mạch đen có chữ trắng "05-18" và dãy số "16111450"; ROI **khung xanh dương** bao dãy số, dưới mỗi ký tự có dấu **? đỏ** (chưa biết ký tự).
- Hai nút tab dưới ảnh: **Draw Character** (vẽ ký tự) / **Train Character** (huấn luyện); chữ "Advance Param(s)" bên phải.
- Tham số: **Char Pola(rity)** "Dark On Light"; **Char Width** 4 — 128; **Char Heig(ht)** 8 — 128; **Distance…** 0; **Gap Merg(e)** "No"; **Min Gap** 2.
- Cột phải **Character Library** với bốn nút: nhập (mũi tên xuống), xuất (mũi tên lên), xóa ký tự (×), xóa hết (thùng rác).
- Dưới cùng: "(x, y): (--, --) Gray: 0", nút **Confirm / Cancel**.

**Hộp nổi Train Character:** ảnh cắt dãy "16111450" với mỗi ký tự trong **khung xanh lá**, chữ xanh lá dưới mỗi khung là kết quả tách. Dòng "**Please enter corresponding characters**" và ô đánh dấu **All**. Lưới các ô nhập ký tự (1, 6, 1, 1, 1, 1, 1 / 4, 5, 5, 0), dưới mỗi ô có ô đánh dấu cam (chọn ký tự để đưa vào thư viện). Nút **Add to char lib**.

**Hộp Character Filtration** (lọc ký tự):

- Công tắc **Character Filtration Enable** (cam khi bật).
- **Identify Character Quantity** – ô số (ví dụ 3): số ký tự cần lọc.
- **Set Character Type**: hàng nút **All / number / capital / lower / special / Space / Custom**; khung bên dưới hiện các ô cho từng vị trí ký tự (ví dụ "Low", "All", "All" – vị trí đang chọn viền cam).
- Khi tắt công tắc, toàn bộ phần dưới mờ đi.
- Nút **Confirm / Cancel**.

**Cảnh chạy (tr. 142):** luồng "0 Image…" → "1 OcR1"; dãy số được bao **khung xanh lá**, chữ nhỏ xanh lá trên đầu ảnh "ModuleStatus:1 CharInfo:16111450". Bảng **Number | CharNum | Text** ("0 | 8 | 16111450"). Thanh trạng thái "Flow: 26.14ms | Tool: 14.48ms | Algorithm: 14.01ms".

#### DL Character Recognition – Nhận dạng ký tự học sâu (tr. 143)

Luồng "0 Image…" → "1 DL Cha(racter Locating)…" → "2 DL Cha(racter Recognition)…". Ảnh: hộp các-tông, nhãn trắng in "1R20181017AU06Nb 合格"; dòng chữ được bao **khung xanh lá**, chuỗi đọc được in xanh lá chồng lên.

Hộp thoại **"2 DL Character Recognition CPU"**, tab **Run Params**:

- **Model File Path** ".\lpr_ocr.bin" + nút thư mục.
- **Save Model Data** – công tắc.
- **Character Filtration** – nút mở hộp Character Filtration (như trên).
- **Min Confidence** 0.50.
- Đáy: biểu tượng khôi phục, **Continue / Execute / Confirm**.

#### DL Code Reading – Đọc mã học sâu (tr. 144)

Luồng "0 Image…" → "1 DL Cod(e)…". Ảnh: cuộn linh kiện, nhãn "A 22uF / A226MQQNNNE"; mã QR viền **xanh lá**, chuỗi giải mã in xanh lá bên phải ("…IE6/CL21A226MQQNN…").

#### DL Character Location – Định vị ký tự học sâu (tr. 146)

Luồng "0 Image…" → "1 DL Cha…". Ảnh: hộp các-tông tối, nhãn được tìm thấy viền **xanh lá** với chuỗi đọc được.

Hộp thoại **"0 DL Character Locating CPU"**, tab **Run Params**: **Model File Path** ".\textdetect.bin"; **Save Model Data** (công tắc); **Max Number to Find** 1; **Min Confidence** 0.30; **Min Box Score** 0.30; **Overlap Threshold** 0.30; **Sort Object** "Sort by Confidence"; nút "Fold >" để thu gọn.

#### DL Single Character Recognition (tr. 147–148)

Luồng "0 Image…" → "1 DL Sin(gle Character)…". Ảnh: nhãn "1R20181017AU06Nb 合格"; một ký tự đầu được bao **khung xanh dương nhỏ** với ký tự đọc được màu xanh lá.

### 2.7 Học sâu (Deep Learning)

- **DL Image Segmentation** (tr. 149): hộp thoại **"1 DL Image Segmentation CPU"**, tab Run Params: **Model File Path** (ô trống + nút thư mục), **Save Model Data** (công tắc đang bật – cam). Luồng "0 Image…" → "1 DL Ima(ge Segmentation)…"; ảnh nền đen có một đốm sáng trắng nhỏ (vùng khuyết tật được tách).
- **DL Classification / Object Detection** (tr. 151): luồng "0 Image…" → "1 DL Clas(sification)…"; ảnh màu một chú chó lông nâu xoăn ngồi trong cốc sứ trắng in hoa (ví dụ phân loại ảnh màu); góc dưới phải có tọa độ con trỏ.

- **DL Object Detection** (tr. 151): luồng "0 Image…" → "1 DL Obj(ect Detection)…". Ảnh xám: hộp các-tông xoay nghiêng; nhãn mã vạch được bao **khung xanh lá xoay**, chữ xanh lá bên cạnh ghi tên lớp và độ tin cậy ("…置信度:0.93526").
- **DL Image Retrieval** (tr. 152–154): luồng "0 Image…" → "1 DL Ima(ge Retrieval)…"; ảnh nền đen có tấm thẻ vàng nằm xiên, góc trên trái chữ xanh lá nhỏ ghi tên lớp và độ tương đồng.
  - Hộp thoại **"1 DL Image Retrieval CPU"**, tab Run Params: **Model File Path** (nút thư mục); **Gallery Path** (thư viện ảnh mẫu, nút thư mục); **Save Model Data** (công tắc); **First K Categories** 1; **Min Similarity** 0.50. Nhóm **Gallery Manager**: nút **Query Category**, ghi chú "Support category query, delete…".
  - Hộp **Register Image** (đăng ký ảnh mẫu): **Register Method** hai nút chọn **Register by Image / Register by Folder**.
    - By Image: ô **Category Name** (gợi ý "please enter an existing or new category name"); **Add Image** với nút **Register**, nút **+** thêm ảnh, nút thùng rác; ghi chú "You can add more than one image at a time".
    - By Folder: **Select Folder** với nút **Select Folder**, **Register**, thùng rác; ghi chú "Multiple folders can be registered at one time, and the folder name is the category name by default."
    - Đáy: **Save / Save as / Confirm**.
- **DL Anomaly Detection** (tr. 155): luồng "0 Image…" → "1 DL Abn(ormal Detection)…"; ảnh dải ngang 592 × 72 hiển thị bản đồ bất thường (vùng đen đậm là chỗ khác mẫu trên nền trắng). Hộp thoại **"1 DL Abnormal Detection CPU"**, tab Run Params: **Model File Path**, **Save Model Data**.
- **DL Instance Segmentation** (tr. 156): màn hình chính có hai tab luồng **Flow1 / Flow2** (Flow2 đang mở); luồng "6Image S…" → "1DL Insta(nce Segmentation)…". Vùng ảnh (nguồn "DL Instance Segr…", 704 × 512) nền đen có bốn khối màu tô đặc (xanh ngọc, tím, hồng, tím đậm) – mỗi khối là một đối tượng, bên cạnh chữ xanh lá "CategoryName:one,Confidence:0.90…". Bảng **Number | ClassName | ObjConf | ObjCenterX | ObjCenterY | ObjBoxWidth | ObjBoxHeight | ObjBoxAngle** (ví dụ "0 | one | 0.950 | 445.514 | 423.656 | 126.283 | 95.640 | 0.938"). Thanh trạng thái "Flow 828.36ms".

### 2.8 Hiệu chuẩn (Calibration)

#### Camera Mapping – Ánh xạ hai camera (tr. 157–158)

Luồng hai cụm: "0 Image…" tách "2 Find Ci(rcle)…" / "3 Find Li(ne)…"; "1 Image…" tách "4 Find Ci…" / "5 Find Li…"; cả bốn nhánh dồn vào "6 Camera(Mapping)…".

Hộp thoại **"6 Camera Mapping"**, tab Basic Params / Run Params / Result Show:

- **Input Mode** – By Point / By Coordinate.
- **Demonstrate Point–Run Point** (cặp điểm mẫu – điểm chạy):
  - **Demonstrate Point1—Run Point1**: hai ô Point liên kết "2 Find Circle1.(…)" — "2 Find Circle1.(…)".
  - **Demonstrate Point2—Run Point2**: "3 Find Line1.Li(…)" — "3 Find Line1.Li(…)".
  - Nút **+** thêm cặp điểm.
- Đáy: **Create Calibration File / Continue / Execute / Confirm**.

#### CalibBoard Calibration – Hiệu chuẩn bằng bảng (tr. 160)

Luồng "0 Image…" → "1 CalibB(oard Calibration)…". Ảnh: bảng bàn cờ đen trắng trong khung vuông; mỗi góc ô có dấu **+ xanh lá** (điểm góc tìm được), góc trên trái có trục tọa độ nhỏ (gốc).

#### N-point Calibration – Hiệu chuẩn N điểm (tr. 163)

Luồng ví dụ: "0 Image…" → "1 Fast M(atch)…" → "2 Positio(n Fixture)…" → "3 Branch1"; nhánh trái "4 Format…" → "6 Format…"; nhánh phải "5 N point(Calibration)…" → "7 Format…" → nối sang "6 Format…" → "8 Send D(ata)…".

Hộp thoại **"5 N-point Calibration"**, tab Basic Params / Run Params / Result Show; nhóm **Calib Params**:

- **Calibration Points Acquisi(tion)**: "Trigger Acquisition" (thả xuống).
- **Calibration Points Input**: By Point / By Coordinate.
- **Image Point**, **Physical Point**, **Image Rotate Angle**, **World Rotate Angle** – ô liên kết.
- **Translation Number** 9; **Rotation Number** 3 (kèm nút bút chì để sửa bảng điểm).
- Đáy: **Clear Calibration Point / Create Calibration File / Execute**.

#### Distortion Calib – Hiệu chuẩn méo (tr. 168)

Màn hình chính: luồng "0 Image…" → "1 Distorti(on Calib)…"; vùng ảnh 715 × 546 (khay vật), chữ xanh lá nhỏ "ModuleStatus:1 CalibrationError:…"; bảng **Number | Calibration Error** ("0 | 0.000"). Hộp thoại **"1 Distortion Calib"**, tab Run Params:

- **Calib Params**: **Correct Center Input** By Point / By Coordinate (đang chọn); **Correct Center X** 330; **Correct Center Y** 240; **Distortion Type** "Perspective Distortion"; **Calibration Board Type** "Checkboard Calibration Boa(rd)".
- **Run Params**: **Grayscale Contrast** 15; **Median Filtering State** "Execution Filtering"…
- Đáy: **Create Calibration File / Continue / Execute / Confirm**. Thanh trạng thái "Flow 471.83ms | Tools 445.85ms".

#### Mapping Calibration – Hiệu chuẩn ánh xạ (tr. 169)

Luồng "0Image S…" và "1Image S…" cùng nối vào khối hiệu chuẩn. Hộp thoại **"2 Mapping Calibration"**, nhóm **Input Config**:

- **Input Mode**: Image Input / File Input.
- **Input Source 1** "0 Image Source1.ImageData" + **Shape** (ba nút: khung góc, tròn, chữ nhật – hình bảng hiệu chuẩn).
- **Input Source 2** "0 Image Source1.Mono8 Im(age)" + **Shape**.
- **Calibration Points Input** By Point / By Coordinate; **Physical Point**, **World Rotate Angle** (ô liên kết).
- Đáy: **Create Calibration File / Continue / Execute / Confirm**.

#### N Image Calibration (tr. 172)

Luồng "0 Image…" → "1 N Imag(e Calibration)…".

#### Load Calibration – Nạp hiệu chuẩn (tr. 174)

Hộp thoại **"0 Load Calibration"** (không có tab):

- **Align File**: **Set Calibration File Path** (nút thư mục); **Refresh Signal** (ô liên kết – khi có tín hiệu thì nạp lại tệp).
- **Calibration Information**: vùng hiển thị thông tin tệp đã nạp (trống khi chưa nạp).
- Đáy: **Continue / Execute / Confirm**.

### 2.9 Tính toán (Operation)

#### Single Point Alignment – Căn chỉnh một điểm (tr. 175–176)

Luồng hai cột song song: "0 Image…" → "2 Fast M(atch)…" → "4 Find Ci(rcle)…" → "6 Calib T(ransformation)…" và "1 Image…" → "3 Fast M…" → "5 Find Ci…" → "7 Calib T…"; hai cột hợp vào "8 One Po(int Counterpoint)…".

Hộp thoại **"8 One Point Counterpoint"**, tab Basic Params / Result Show:

- **Input Mode**: By Point / By Coordinate.
- **Demonstrate Point–Run Point** → **Demonstrate Point0—Run Point0**:
  - **Point**: "6 Calib Transf(ormation)…" — "4 Find Circle1.(…)".
  - **Angle**: "4 Find Circle1.(…)" — "4 Find Circle1.(…)".
- Đáy: **Continue / Execute / Confirm**.

#### Rotate Calculate – Tính xoay (tr. 177)

Hộp thoại **"4 Rotate Calculate"**:

- **Basic Params**: **Image Input** (Input Source); **Input Type** → **Data Type** By Point / Line; **Point Input** → Input Mode By Point / By Coordinate, **Point** "2 Line Search2.Linear Cor(…)"; nhóm **Rotate CenterPoint** (tâm xoay) bên dưới.
- **Result Show** (ảnh trang 178, hộp nổi trên luồng "0Image S…" → "1Line Sear…" / "2Line Sear…" → "3Find Ang(le)…" → "4Rotate C…"):
  - **Image Display**: các dòng **Input Point, Input Line, Rotate Point, OutputPoint, Output Line**, mỗi dòng có biểu tượng **con mắt** (bật/tắt hiển thị) và **bút chì** (đổi màu, độ dày).
  - **Text Show**: **Content** "ModuleStatus:{ModuStatus}" (mẫu chữ có biến trong ngoặc nhọn); **OK Color** ô màu xanh lá "102 255 0"; tiếp theo là NG Color, vị trí, cỡ chữ…

#### Calibration Transformation – Chuyển đổi hiệu chuẩn (tr. 179–180)

Luồng bốn nhánh từ hai ảnh ("0 Image…", "1 Image…") qua "2/4 Find Ci…", "3/5 Find Li…", rồi "6/7/8/9 Calib T…", hợp vào "10 Count(erpoint)…". Ví dụ đơn: "0 Image…" → "1 Fast M…" → "2 Calib T…"; ảnh khối nhựa xám (cầu đấu) với dấu **+ xanh lá** ở tâm khớp mẫu – tọa độ ảnh được đổi sang tọa độ thật bằng tệp hiệu chuẩn.

#### Scale Transformation – Đổi tỷ lệ (tr. 181)

Hộp thoại **"2 Scale Transformation"** (không tab):

- **Image Input** → Input Source.
- **Scale Transformation** → **Pixel Interval** "1 Fast Match1.MatchScal(e)…" (liên kết).
- **Align File** → **Load Calibration File** (nút thư mục), **Refresh Signal** (liên kết).

Cảnh chạy: luồng "0 Image…" → "1 Fast M…" → "2 Scale T…"; ảnh 2592 × … một chi tiết đen dạng tấm có tai tròn trên nền trắng; chữ xanh lá trên đầu "ModuleStatus:1 ConverResult:0.025 PixelAccuracy:0.026 PixelDist:0.941". Bảng **Number | ModuStatus | PhyDist | PixelScale** ("0 | 1 | 0.025 | 0.026").

#### Line Alignment – Căn chỉnh theo đường (tr. 182–183)

Luồng giống Calibration Transformation (hai ảnh, bốn nhánh tìm tròn / tìm đường, bốn khối Calib T…) hợp vào "10 Line Ali(gnment)…".

#### Variable Calculation – Tính biến (tr. 184)

Hộp thoại **"0 Variable Calculation"**, tab Basic Params / Result Show.

- Dòng ghi chú xám: kết quả lần tính trước của biến có thể dùng lại trong công thức (ví dụ biến "var0", công thức "<var0>+1" thì mỗi lần chạy tăng 1 khi tắt khởi tạo); từ bản 3.4.0 đối số hàm lượng giác tính theo **độ**.
- Bảng cột **Name | Expression | Init | Output Type | Initial**:
  - "var0 | var0+1 | 0 | float | (công tắc tắt) | thùng rác".
  - "var1 | 0 | 0 | float | (công tắc tắt) | thùng rác".
  - Mỗi ô Expression có nút **máy tính** mở trình soạn biểu thức.
  - Nút **+** thêm biến.
- Đáy: **Reset / Execute / Confirm**.

### 2.10 Xử lý ảnh (Image Processing)

#### Bảng công cụ Image Processing (tr. 186)

Khung "| Image Processing", lưới ba cột biểu tượng cam:

- **Image Pr(ocessing)…**, **Image M(orphology)…**, **Image Bin(aryzation)…**
- **Image Filt(er)…**, **Image En(hancement)…**, **Image Co(mputing)…**
- **Distortion (Correction)…**, **Image Cla(rity)…**, **Image Fix(ture)…**
- **Shading (Correction)…**, **Affine Tra(nsformation)…**, **Ring Expa(nsion)…**
- **Copy Fill**, **Frame Me(an)…**, **Normaliz(ation)…**
- **Image Co(rrection)…**, **Geometri(c Transformation)…**, **Image Sti(tching)…**
- **Multi-ima(ge Fusion)…**

#### Image Combination – Xử lý ảnh tổ hợp (tr. 187)

Luồng "0 Image…" → "1 Image…". Hộp thoại **"1 Image Combination"**, tab **Run Params** – **Handle List** (chuỗi bước xử lý chạy lần lượt):

- Cột **No. | Enable | Type | Operation**.
- Các dòng: 1 Image Binaryzation, 2 Morphology, 3 Image Filter, 4 Image Enhancement, 5 Shadow Correction. Mỗi dòng có ô đánh dấu Enable và bốn nút: **bút chì** (sửa tham số bước), **mũi tên lên**, **mũi tên xuống** (đổi thứ tự; mũi tên mờ khi không đi được), **⊗** (xóa).
- Nút **+** thêm bước.

#### Image Binaryzation – Nhị phân (tr. 190)

Hộp thoại **"3 Image Binaryzation"**, tab Run Params:

- **Binarization Type** (thả xuống): **Hard Threshold Binarization** / **Mean Binarization** / **Gaussian Binarization** / **Auto**.
- **Low Threshold**, **High Threshold** (với Hard Threshold).

#### Image Filter – Lọc ảnh (tr. 191)

Hộp thoại **"4 Image Filter"**, tab Run Params:

- **Filter Type**: **Gaussian Filter** / **Median Filter** / **Mean Filter** / **Inverse Filter** / **Edge Extraction**.
- **Gaussian Filter Kernel** (kích thước nhân, khi chọn Gaussian).

#### Image Enhancement – Tăng cường (tr. 193)

Hộp thoại **"5 Image Enhancement"**, tab Run Params:

- **Image Enhancement Type**: **Sharpness** / **Contrast** / **Gamma** / **Brightness**.
- **Contrast Coefficient** (hệ số khi chọn Contrast).

#### Image Computing – Phép tính ảnh (tr. 194)

Luồng hai nguồn "0 Image…" và "1 Image…" cùng nối vào "2 Image(Computing)…" (cộng, trừ, nhân, AND, OR… giữa hai ảnh).

#### Image Clarity – Độ nét ảnh (tr. 195)

Luồng "0 Image…" → "1 Image(Clarity)…". Ảnh khay vật (715 × 546), chữ xanh lá trên đầu "ModuleStatus:1 Clarity:11.71235". Bảng **Number | Sharpness** ("0 | 11.712").

#### Shade Correction – Hiệu chỉnh bóng (tr. 197)

Luồng "1 Image…" → "0 Shade(Correction)…". Ảnh kết quả xám đều, chỉ còn nổi đường viền chi tiết (đã khử chênh sáng nền).

#### Affine Transformation / Ring Expansion (tr. 198)

Luồng "1 Image…" → "0 Affine…". Ảnh gốc bên trái: cầu đấu xám nằm trên nền tối; ảnh kết quả bên phải: cùng chi tiết được cắt / xoay thẳng theo ROI.

#### Copy Fill – Sao chép tô (tr. 200)

Luồng "0 Image…" → "1 Copy Fi(ll)…".

#### Frame Mean – Trung bình khung (tr. 201)

Màn hình "Flow0": luồng "0 Image…" → "1 Frame…"; vùng ảnh nguồn "3 Frame Mean.O(utputImage)", 2592 × 2048: thanh kim loại có ba lỗ, viền khung xanh lá. Hộp thoại **"3 Frame Mean"**, tab Run Param(s):

- Hai nút lớn: **Current Image Count(ed)** (dấu tích xanh – đưa ảnh hiện tại vào trung bình) và **Current Image Ignore(d)** (dấu × đỏ – bỏ qua ảnh hiện tại).
- Bên dưới là danh sách ảnh đã gom (số thứ tự "1" và thùng rác).
- Đáy: **Execute / Confirm**.

Bảng lịch sử **Time | Module Data** ("2019-03-07 20:33:55 | ModuleStatus:1,Image Num:1").

#### Image Stitch – Ghép ảnh (tr. 205–206)

Hộp thoại **"1 Image Stitch"**, bốn tab **Basic Params / Stitch Model / Run Params / Result Show**:

- **Basic Config**: **Input Mode** Single / Multiple; **Stitch Number** 9; **Stitch Method** 3 X 3 (hai ô số hàng × cột).
- **Image Input**: khi Single – một ô **Input Source**; khi Multiple – các ô **InputImage0, InputImage1, InputImage2…** (có thanh cuộn).
- Đáy: **Clear Image / Execute / Confirm**.

Cửa sổ **ModelSettings** (tạo mô hình ghép):

- Trên cùng: nút **Current Image / Other Images**, thùng rác; dòng gợi ý "Tip: When creating a model, the number and order of images used must be consistent with the actu(al)…".
- Dòng thông tin "**Image Layout: 3 X 3**", "**Feature Extraction Succeeded 0 / 9**", nút thu/phóng/1:1.
- Lưới **3 × 3 ô đánh số tròn 1–9**: các ô 1–4 đã có ảnh bàn cờ (ô 4 đang chọn, viền cam; ô có biểu tượng nhỏ góc phải để thay ảnh), các ô 5–9 trống chỉ có dấu **+** lớn để thêm ảnh.
- Cột phải **Param Config**: **Calibration Board Type** "Hikvisio(n)…"; **Grayscale Contrast** 15; **Median Filtering Enable** (công tắc cam); **Sub-pixel window** "Self-ada(ptive)"; nút **One key replacement parameter**.
- Đáy: "ModelError: --" kèm biểu tượng ⓘ; nút **Feature Extraction / Stitch Preview** (mờ khi chưa trích) / **Create Model**.

#### Multiple Images Fusion – Hợp nhất nhiều ảnh (tr. 208)

Hộp thoại **"2 Multiple Images Fusion"**, tab Run Params: **Output Image Type** "All"; **Filter Size** 2; **Enhancement Enable** (công tắc bật); **Background Brightness** 128; **Contrast Coefficient** 100; dòng "Fold >"; **Direction Enhancement T(ype)** "None"; **Direction Enhancement G(ain)** 1.

### 2.11 Xử lý màu (Color Processing)

#### Color Extraction – Trích màu (tr. 209–212)

Màn hình chính "Flow0" (thanh công cụ dọc bên trái có các biểu tượng nhóm công cụ: thu ảnh, định vị, đo, nhận dạng, hiệu chuẩn, tính toán, xử lý ảnh, màu, logic, IF…). Luồng "0 Image…" → "1 Color E(xtraction)…". Ảnh mẫu 443 × 312: bảng **4 × 6 ô màu** (đen, vàng, tím nhạt, xanh xám, xám, xanh lá, bạc, vàng cam, đỏ đậm, xanh trời, xanh nõn chuối, nâu, đỏ, xanh lam, xanh nhạt, hồng, cam, tím, kem…). Dưới ảnh là tab **Common Params / History / Help**; nhóm **ImageSource (1/1)** với ảnh thu nhỏ, công tắc **Auto Switch**, nút thêm ảnh / thêm thư mục / xóa.

Hộp thoại **"1 Color Extraction"**, tab Run Params:

- **ExtractList**: các ô tròn màu đã lấy (ví dụ nâu đỏ, xanh lam), mỗi ô có ô đánh dấu ở góc để bật/tắt; ô **+** để thêm màu (bấm rồi khoanh vùng trên ảnh – trên ảnh hiện **khung xanh dương** ở ô màu đỏ đậm).
- **Params Settings**: **Color Space** "RGB"; **ColorAreaSelection** (ô đánh dấu); **ChannelOne / ChannelTwo / ChannelThree** – mỗi kênh có ô xem trước dải màu và hai ô số **dưới–trên** (ví dụ 0–255, 133–139, 60–66).
- Đáy: **Continue / Execute / Confirm**.

Ảnh kết quả: vùng màu trùng khớp hiện **trắng** trên nền đen / lưới ô (ví dụ hai ô trên trái sáng lên). Bảng History: **Execute Number | Time | Module Data** ("3 | 2020-07-06 11:16:50:447 | Module Status:1"…).

#### Color Measurement – Đo màu (tr. 213)

Tab **Result Show** của **"1 Color Extraction"**:

- **Check Result**: **Color Total Area Check** (công tắc cam); **Area Range** 1.00 — 999999.
- **Image Display**: **ROI** (con mắt, bút chì).
- **Text Show**: **Content** "Result:{ModuStatus}"; **OK Color** ô xanh lá "102,255, 0"; NG Color đỏ…

Cảnh chạy: luồng "0 Image…" → "1 Color…"; ảnh quả cam vàng trên nền tối, ROI **chữ nhật xanh dương** có mũi tên hướng ở hai cạnh bên.

#### Color Transformation – Chuyển đổi màu (tr. 214)

Vùng kết quả: ô biểu đồ **C1Hist** (ô chọn ◢ để đổi kênh) – lưới tối, biểu đồ cột xám, trục 0–255, nhãn "0,76" ở thanh trượt. Bảng **Number | C1Min | C1Max | C1Mean | C1Std | C2Min | C2Max | C2Mean | C2Std | C3Min…** ("0 | 0 | 255 | 106.486 | 34.056 | 0 | 255 | 103.684 | 35.078 | 0").

#### Color Recognition – Nhận dạng màu (tr. 215–216)

Cửa sổ **ModelSettings** (ảnh có chú thích đỏ đánh số các bước):

- Trên cùng: nút **ImportModel / SaveModel**.
- Hàng công cụ ảnh (**bước 3 – Select Mask**): con trỏ, vẽ tròn, vẽ chữ nhật, vẽ đa giác, xóa hình, thùng rác; bên phải phóng to / thu nhỏ / 1:1 / vừa khung và nút **AddToLabel** (**bước 4 – Add to Label**: gán vùng vừa khoanh vào nhãn).
- Ảnh 715 × 546: khay vật màu (nhựa tím, vàng chanh, vàng, cam, xanh lam; đầu cos đỏ; đồng xu).
- Dưới ảnh: hai tab **Image List / Color Analysis**; "1/1" và hàng nút (**bước 1 – Load Images**): ảnh hiện tại, thêm ảnh, thêm thư mục, xóa; dải ảnh thu nhỏ.
- Cột phải **Label List** với nút **+** (**bước 2 – Add Label**); dòng "Label1 | 0 | bút chì | ⊗". Bên dưới: "Label1" + ô thả xuống "Sample move to…".
- **Params Settings**: **Sensitivity Mode** "High Sensitivity"; **Feature Type** "Feature Spectru(m)"; **Intensity** "Disable".
- Đáy: **Confirm**.

Cảnh chạy: luồng "0 Image…" → "1 Color R(ecognition)…"; chữ xanh lá trên ảnh "Module State:1 Best CategoryName: Label1 Score: 0.7703949 confidence: 1".

### 2.12 Phát hiện lỗi (Defect Detection)

#### OCV – Kiểm tra ký tự in (tr. 217–220)

Cửa sổ **Character Training Model** – trình hướng dẫn **5 bước** hiển thị thành hàng số tròn ở đầu (bước đang làm tô cam, bước khác xám):

1. **Design… / establish po(sition)** – tạo mẫu định vị.
2. **Setting Detection** – "split box for selecting th(e characters)" (chia khung chọn ký tự).
3. **Setting Fine** – "fine positioning c(haracters)".
4. **Setting Detection** – "add mask to the detection".
5. **Statistical Training** – "batch image of template tra(ining)".

- **Bước 1:** nút **Create Directly** (thả xuống), **Current Image / Other Images**; hàng công cụ (con trỏ, vẽ tròn, chữ nhật, đa giác, chọn tâm, kiểm tra, tẩy, thùng rác, hoàn tác, làm lại; phóng/thu/1:1/vừa khung). Ảnh 614 × 382: thẻ có chữ chấm "Ab / 12 34", dấu **+ xanh lá** là tâm mẫu. Cột phải **List**; **Model Parameter** (Scale Mode Auto, Speed Scale 3.5, Accuracy Scale 1, Thresh Mode Auto, Contrast Threshold 19); **Search Parameter** (thu gọn). Đáy: "x: 220 y: 91 Gray: 99", nút **Next Step**.
- **Bước 2:** (chú thích đỏ "1 Draw detection target") vẽ các khung **xanh dương** quanh từng ký tự "1", "2"; (chú thích "2 Set parameters and click Draw Character") nhóm **Character Segmentation** với nút **Draw Char**: Min Char Area 10, Min Char Width 10, Binarize Scale 0.40, Binarize Win Size 15, Binarize Threshold 128, **Binary Picture** (công tắc), **Char Polarity** "Light On Dark", **Segment Mode** "Segment By Char". Đáy: **Previous Step / Next Step**.
- **Bước 5:** nhóm **Image Training** với hai nút lớn **Current Ima(ge)** ✓ (đưa vào huấn luyện) và **Current Ima(ge)** ✗ (bỏ qua); **Training Image Count 3** + thùng rác; **Statistical Training Result** – ảnh nhỏ ký tự "12" và số 0. Dưới ảnh: "Calibrated4/6", nút **+** và thùng rác; dải ảnh thu nhỏ, mỗi ảnh có dấu **✓ xanh** hoặc **✗ đỏ**. Đáy: **Previous Step / OK**.

Hộp thoại **"2 OCV"**, bốn tab **Basic Params / Character Model / Run Params / Result Show**; tab Run Params – nhóm **Char Detect**: **Defect Type** "Bright and Dark Defect"; Bright Threshold 20; Dark Threshold 20; Bright Scale 0.10; Dark Scale 0.10; Edge Tolerance 0; Area Threshold 12; "Fold >".

#### Phát hiện lỗi cạnh (tr. 222–229)

Các khối phát hiện lỗi có **biểu tượng đỏ** (ô vuông đỏ với hình tròn gạch chéo):

- **Arc Edge Defect Detection** (tr. 222): luồng "0 Image…" → "1 Arc Ed(ge)…"; vòng đệm trắng trên nền vải đen, ROI **khung vuông đỏ**; mép ngoài được bám bằng chuỗi điểm **xanh lá**, các đoạn lỗi đánh dấu **ô đỏ nhỏ** dọc vòng.
- **Linear Edge Defect Detection** (tr. 223): luồng "0 Image…" → "2 Find Li(ne)…" → "1 Linear…"; ROI **khung đỏ dài** dọc mép thanh; đường biên **chấm vàng–xanh**, chỗ lỗi được **khung đỏ nhỏ**.
- **Arc Pair Defect Detection** (tr. 224): "0 Image…" → "1 Arc-pai(r)…"; vòng đệm có các **nan đỏ** (caliper đo độ rộng vành) xếp quanh vòng, viền trong và ngoài xanh lá.
- **Line Pair Defect Detection** (tr. 225): "0 Image…" tách "1 Find Li…" / "2 Find Li…" hợp vào "3 Line-pa(ir)…"; chi tiết xám có lỗ tròn, các **đường đỏ ngang** song song và chuỗi chấm đỏ đánh dấu biên cặp đường.
- **Edge Group Defect Detection** (tr. 226): màn hình có tab luồng **Flow0–Flow4**; luồng "0 Image…" → "1 Edge G(roup)…". Hộp thoại **"1 Edge Group Defect Detection"**, tab Run Params – **Defect List**: bảng **Number | Type** ("1 | Line", "2 | Arc"), mỗi dòng hai nút **Basic Params / Run Params** và ⊗; nút **+**. Ảnh 2592 × 2048: thanh kim loại, mép trên có ô lỗi **đỏ**, lỗ tròn viền xanh lá có điểm đỏ; chữ đỏ góc trên ghi tâm, rộng, cao, góc từng lỗi. Bảng **Number | FlawCenterX | FlawCenterY | FlawWidth | FlawHeight | FlawAngle | DefectSize | DefectArea | DefectType**.
- **Edge Pair Group Defect Detection** (tr. 227): như trên với Type **L-Pair / A-Pair**.
- **Edge Model Defect Detection** (tr. 227–228): cửa sổ **ModelSettings** – nút Current Image / Other Image / tải lên; công cụ con trỏ, **vẽ đường gấp khúc**, tạo mô hình, xóa, hoàn tác, làm lại. Ảnh 1024 × 768: khung kính ô tô có viền sáng. **Train Params**: Edge Type "Strongest Edge"; Edge Polarity "Both"; Edge Intensity 25; Caliper Height 50; Caliper Length 5; Caliper Spacing 3; "Advance Param ⌄". Nút **Confirm**. Cảnh chạy: luồng "0 Image…" → "1 Edge M(odel)…"; viền kính phủ dãy **caliper xanh dương** dày đặc.
- **Edge Pair Model Defect Detection** (tr. 229): hộp thoại **"1 Edge Pair Model Defect Detection"**, tab **Basic Params / Edge Model / Run Params / Result Show**; Basic Params: Input Source "0 Local.ImageData"; **Model Position Correction** → công tắc **Position Correction**. Ảnh: viền kính tô **xanh lá**, hai chỗ lỗi **đỏ**; chữ đỏ "Defect Amount: 3". Bảng **Number | DefectCenterX | DefectCenterY | DefectWidth | DefectHeight | DefectAngle | FlawLen | DefectType**.

- **Edge Pair Model – ModelSettings** (tr. 229): nút Current Image / Other Images / tải lên; công cụ con trỏ, vẽ đường gấp khúc, tạo mô hình, tẩy, thùng rác, hoàn tác, làm lại. Viền kính phủ dãy ô **xanh dương** liền nhau, điểm đầu đánh dấu **vòng tròn xanh lá**. Cột phải:
  - **Auto Create Trace** (ⓘ): nút **Generate Trace**; **Starting Range** (nút tròn); "ROI Param ⌄"; **Automatic Parame(ter)** (công tắc bật); **Maximum Deviati(on)** 50; **Smoothing Factor** 0.
  - **Train Params**: **Edge Search Type** "Nearest Edge"; **Caliper Spacing** 3; **Caliper Height** 50.
  - Đáy: "(x, y): (000) Gray: 000", nút **Confirm**.

#### Defect Contrast – So sánh lỗi với mẫu (tr. 230–232)

Cửa sổ **Defect Contrast** – trình hướng dẫn **3 bước** nối bằng dấu "››››":

1. **Design Datum** – "establish positioning model".
2. **Set Contrast Area** – "draw ROI to ensure defect contras(t)".
3. **Batch Training** – "batch defect contrast of images".

- **Bước 1:** nút **Select Curre(nt)… / Select Other…**; hàng công cụ vẽ (con trỏ, tròn, chữ nhật, đa giác, tâm, kiểm tra, tẩy, thùng rác, hoàn tác, làm lại). Ảnh 443 × 360: cầu đấu được phủ **vùng xanh dương mờ** (ROI), đường bao đặc trưng **xanh lá**, dấu **+** xanh lá ở tâm. Cột phải **List** – dòng "Rect" với con mắt, ⊕, ⊗. **Model Parameter**: Scale Mode Auto, Speed Scale 6.8, Accuracy Scale 2, Thresh Mode Auto, Contrast Thre(shold) 9. Đáy: **Next Step**.
- **Bước 3:** ảnh xám có **khung cam** quanh chi tiết; dưới ảnh: ô lọc "All", "Current :1/1", "Calibrated1/1", nút ⊕, nút đánh dấu, thùng rác; ảnh thu nhỏ có nhãn **OK** xanh lá ở góc. Cột phải **Register Model**: hai ô lớn **OK** (chữ xanh lá, "OK : 1/20") và **NG** (chữ đỏ, "NG : 0/20") – bấm để gán ảnh hiện tại là mẫu tốt / xấu; **Size Mode** "Mannual"; **Size Width** 3; **Batch Trai(ning)** nút **Train**. **Verify Model** (thu gọn được): **OK Standard** thanh trượt NG ← 50 → OK (0–100, đỏ bên trái, xanh bên phải); **Verify Mo(del)** nút **Verify Model**; **Statistical…** "Number of Scores OK : 0 / Number of Scores NG : 0"; **Verify Parameters ⌄**. Đáy: **Previous… / OK**.

Hộp thoại **"1 Defect Contrast"**, tab **Basic Params / Defect Model / Run Params / Result Show**; Run Params chỉ có **Score Threshold** 0.50.

### 2.13 Công cụ logic (Logic Tools)

#### Condition Detection – Kiểm tra điều kiện (tr. 233–234)

Ví dụ: luồng "0 Image…" → "1 Defect…"; khi có lỗi (cầu đấu bị dán miếng trắng hình con bướm) khối **chuyển đỏ** và viền trái vùng ảnh đỏ; khi tốt khối **xanh lá**, viền xanh dương.

Hộp thoại **"2 Condition Detection"**, tab Basic Params / Result Show:

- **Judge Method**: ô "All" + chú thích "Condition Conforming, The Result is OK" (All = mọi điều kiện đúng; Any = một điều kiện đúng).
- Bảng **Name | Conditioned | Valid Value Range**: "int0 | 1 Circle Searc(h)… | 1.000 — 1000.000 | ⊗", "int1 | 1 Circle Searc… | 1.000 — 1000.000 | ⊗"; hàng cuối có ô chọn kiểu "int" và nút **+**.

Bảng History: **Execute Number | Time | Module Data** ("24 | 2021-09-06 18:36:57:225 | Module Status:1Result:OK", "… ModuStatus:0 Error code:E0000309 Error infor…").

#### Branch – Rẽ nhánh (tr. 234–235)

Luồng "0 Image…" → "1 Fast M…" → "2 Branch1" → "3 Find Ci…" / "4 Find Li…" (nhánh được chọn viền cam).

Hộp thoại **"2 Branch"**:

- **Input Params** → **Condition Input** "0 Image Source1.FrameN(umber)" (liên kết).
- **Branch Params**: **Index by Value** / **Index by Bit** (đang chọn).
- Bảng **Branch | Bit Order**: "Module ID:3 | Defaults ↑↓", "Module ID:4 | Defaults ↑↓".
- Đáy: **Continue / Execute / Confirm**.

#### Branch String – Rẽ nhánh theo chuỗi (tr. 235)

Luồng "4 Image…" → "5 Format…" → "0 Branch(String)…1" → "1 Find Li…" / "2 Find Ci…" / "3 BLOB". Hộp thoại **"2 Branch String"**: **Input Text** "Format Module1.format(…)"; **Branch Params** bảng **Branch | Condition Input Val(ue) | Debug Mo(de)**; nút **Confirm**.

#### Save Text – Lưu văn bản (tr. 236)

Luồng "4 Image…" → "0 Find Li…" → "1 Format…" → "2 Save T(ext)…". Hộp thoại **"2 Save Text"**:

- **Text**: **Data Source** TXT / CSV; **Input Text** (liên kết).
- **Save Settings**: **Save Trigger** (công tắc); **Save Path** "D:\VisionMaster" (nút thư mục); **File Save Number** 100; **Document Size(K)** 1024; **Save Mode** "Overwrite"; **Timestamp Setting** "yyyy/MM/dd HH:mm:ss".
- Đáy: **Save Temp File / Execute / Confirm**.

#### Logic Module (tr. 237)

Luồng ngang "4 Image…" → "0 Fast M…" → "1 If Mod(ule)…1" → "2 Logic…". Hộp thoại **"3 Logic Module"**:

- **Calc Type**: nút **AND** (đang chọn, viền cam) / **OR** / **NOT** / **NAND** / **NOR**.
- **Calc Data**: **Data1** (liên kết); nút **+** thêm dữ liệu.
- Đáy: **Execute / Confirm**.

#### Format – Định dạng chuỗi (tr. 238)

Hộp thoại **"5 Format"**, tab Basic Params / Result Show:

- Hàng công cụ: **+ Add**; chèn văn bản (T), chèn liên kết, chèn bảng, ⓘ; mũi tên lên / xuống / trái / phải; thùng rác.
- Vùng soạn chuỗi lớn (trống).
- Dưới: **Input EndChar** ba nút **\r / \n / \r\n**; **Split Symbol** ";" (thả xuống); **Array Delimiter** "0".
- Đáy: **Cancel / Save**.

#### String Comparison – So sánh chuỗi (tr. 240)

Luồng ngang "4 Image…" → "0 BcR1" → "1 String…" → "2 Branch…" → "3 Format…" / "5 Format…". Hộp thoại **"0 String Comparison"**:

- **Input Text** "TRIGGER_STRING[]" (liên kết).
- **Text Table**: cột **Index | Text**; dòng "1 | TRIGGER_STR(ING)…", "2 | (trống)", mỗi dòng có mũi tên lên / xuống và ⊗; nút **+**.

#### Shell Module – Mô-đun script C# (tr. 241, 248)

Cửa sổ **"1 Shell Module"** (có nút phóng to □ và ×):

- Cột trái (chú thích đỏ "Input variable" / "Output variable"):
  - **Input Param** + bút chì: cây biến "› var0 (int)". Khi bấm bút chì: bảng **Param | (kiểu) | Orignal Value** ("var0 | int | (liên kết)"), nút **+**, nút **OK**.
  - **Output Param** + bút chì: "› var0 (int)", mở ra "Empty".
- Cột phải (chú thích "C# programme"): hai nút **Leading In / Lead Out** (nhập / xuất mã); trình soạn mã có số dòng, tô màu cú pháp – khung mẫu gồm `Init()` (khởi tạo biến toàn cục, `processCount = 0;`) và `bool Process()` ("You can add your codes here…", `return true;`).
- Đáy: **Precompile / Execute / Confirm**.

#### Group Module – Nhóm module (tr. 248–251)

Khối nhóm hiển thị trên luồng với biểu tượng **kính lúp tròn** và tên dạng "21000 Gro(up)…"; bấm vào thì mở luồng con (ví dụ "2 Find Pe(ak)…" → "3 Points…"). Hộp thoại **"21000 Group Module"**, năm tab:

- **Input Params**: bảng **Param | Type | Subscribe** – các dòng "Image Sou(rce) | IMAGE | 0 Image Source (liên kết) | ☑ | ⋯ | ⊗", "Image Sou… | int | 0 Image Source | ⊗"…; hàng cuối có ô chọn kiểu ("Multip(le)…") và nút **+**.
- **Output Params**: tương tự cho đầu ra.
- **Display Settings** → **Image Display**: bảng **Param | Type | Association Relation** ("OutputIm(age) | image | (Input) Image Source1"); ô chọn + nút **+**.
- **Loop Params**: **Loop Enable** (công tắc); **Cycle Start Value** "0 Image Source1.width[]"; **Cycle End Value** "0 Image Source1.FrameNum[]"; **Cycle Time(ms)** 0; **Break Loop** (công tắc); **Data Type** "int"; **Base Compare Value**; **Target Compare Value** (toán tử ">" + liên kết).
- **Result Show**.
- Đáy: **Confirm**.

Tab **Result** của màn hình chính khi chọn nhóm: bảng **Param Name | Current Result** dạng cây ("⌄ Group Module1 → ModuStatus | 1").

#### Points Assemble – Gom điểm (tr. 252)

Luồng "0 Image…" tách "1 Find Ci…" / "2 Find Ci…" hợp vào "3 Points…". Hộp thoại **"3 Points Assemble"**:

- **Point Input**: **Point1** "1 Find Circle1.Circle(Center)" ⊗; **Point2** "2 Find Circle2.Center" ⊗; hai nút **+ By Point** / **+ By Coordinate**.
- **Loop Enable** (công tắc) – gom điểm qua nhiều vòng lặp.

#### Time Consuming – Đo thời gian (tr. 253)

Luồng "0 Image…" → "1 Match1" → "2 Positio(n)…" → "3 Find Ci…", khối "4 Time C(onsuming)…" nằm bên cạnh nối dây vòng từ đầu đến cuối. Hộp thoại **"4 Time Consuming"** → **Input Config**: **Start** "0Image Source1"; **End** "3Find Circle1" (hai ô thả xuống chọn module đầu và cuối).

#### Data Set – Tập dữ liệu (tr. 254)

Luồng "0 Image…" → "1 Fast M…" → "2 Data S(et)…". Hộp thoại **"2 Data Set"**:

- **Clear Signal** (liên kết – có tín hiệu thì xóa tập).
- **Set Data**: bảng **Name | Type | Data Source** ("var0 | float | 1 Fast Match1.MatchBoxCenter… | ⊗"); nút **+**.

### 2.14 Giao tiếp (Communication)

#### Receive Data – Nhận dữ liệu (tr. 255)

Luồng "0 Receive…" → "1 Image…" → "2 Fast M…". Hộp thoại **"0 Receive Data"**:

- **Input Config** → **Data Source**: **Data Queue** / **Communication Device** / **Global Variable**.
- **Input Data**: bảng **Name | Data** ("out0 | (ô chọn)"); nút **+**.

#### Send Data – Gửi dữ liệu (tr. 256)

Luồng "0 Receive…" → "1 Image…" → "2 Fast M…" → "3 Send D(ata)…" (khối đang chọn viền nét đứt). Hộp thoại **"3 Send Data"**:

- **Output To**: **Data Queue** / **Communication Device** / **Global Variable** / **Vision Controller** / **Send Event**.
- **Output Data**: bảng **Param Select | Choose Data**; nút **+**.

#### Camera IO Communication (tr. 257)

Hộp thoại **"0 CameraIOModule"**:

- **Input Config**: **IO1 Output Condition**, **IO2 Output Condition** (liên kết); **Relate Camera** "Please Enter" + nút máy ảnh.
- **Run Params**: **Camera Type** "CommonCamera"; **Duration** 500; **Active Level** "Active Low"; **Output Type** "Output when NG".

#### Protocol Parsing – Phân tích giao thức (tr. 258)

Hộp thoại **"3 Protocol Parsing"**:

- **Analyze mode**: **Handler Mode** **Text** / **Script** / **Byte**; **Analyze Content** "TRIGGER_STRING[]"; **Split Symbol** ",".
- **Output List**: bảng **Index | Name | Type** ("1 | out0 | int", "2 | out1 | int", "3 | out2 | int", mỗi dòng ⊗); nút **+**.

Tab **Result**: bảng **Param Name | Current Result | Global Variable** (ModuStatus 1; out0 1; out1 123; out2 234; cột cuối là biểu tượng liên kết để gắn vào biến toàn cục).

#### Protocol Assembly – Ghép giao thức (tr. 259)

Tab Result tương tự: ModuStatus 1; outPut1 100; outPut2 5.

## 3. Các ví dụ ứng dụng (Application Examples)

Phần này mô tả các giải pháp mẫu trong tài liệu (tr. 320 trở đi), mỗi giải pháp là một luồng hoàn chỉnh kèm hộp thoại cấu hình từng bước. Ảnh hướng dẫn thường có **khung đỏ và số đỏ (1, 2, 3…)** chỉ thứ tự thao tác.

### 3.1 Phát hiện lỗi ký tự (Character Defect Detection, tr. 320–330)

**Luồng** (dọc, khối màu nhạt): "1Image S(ource)" → "2Fast Mat(ch)" → "3Position (Fixture)" → tách hai nhánh: nhánh phải "4OCV1" → "5Image M(orphology)" → "6Blob Ana(lysis)"; nhánh trái "7OCV2"; hai nhánh hợp vào "8Calibrati(on Transformation)" → "9Move Po(int)" → "10Suction…" → "11Conditi(on Detection)" → "12Branch1" → hai nhánh "13Move P…" → "14Speed…" và "15Move P…" → "16Speed…" (điều khiển tay robot hút vật tốt / xấu).

**Các bước:**

1. **Move Point** (hộp thoại "8 Move Point", tab Basic / Run Params / Result Show): nhóm **Custom Params** – X 125, Y −192, Z 35, R 0 (mỗi ô có nút liên kết). Đặt vị trí robot về điểm chụp.
2. **Fast Match** (hộp thoại "2 Fast Match", bốn tab **Basic Params / Feature Model / Run Params / Result Show**):
   - Basic Params: Input Source "1 Image Source1.ImageData"; **ROI Area** – ROI Creation **Draw / Inherit**, **Shape** (ba nút: khung góc, chữ nhật, đa giác), **Blind Region** (biểu tượng vùng mù), **Position Fixture** (công tắc).
   - Feature Model: (1) bấm **+ Create** (cạnh đó là **Load**); danh sách mẫu "0 | New Temp(late) | ↑ ↓ ⊗", ảnh thu nhỏ mẫu bên phải, nút **Edit Model / Delete All**.
   - Cửa sổ ModelSettings: nút Current Image / Other Images, công tắc **Template Image Saving**, nút tải lên; (2) chọn công cụ **chữ nhật**, khoanh chữ "Detection" (vùng **xanh dương**, viền đặc trưng **xanh lá**, ROI ngoài **đỏ**); (3) nhóm **Settings**: Scale Mode "Mannual", Feature Scale 3.0, Thresh Mode Auto, Contrast Threshold 18; (4) bấm nút **tạo mô hình** (dấu tích). Cột phải danh sách "Rect" (con mắt, +, thùng rác). Ảnh 2496 × 1900. Đáy "(x, y): (1515, 1083) Gray: 183", **Confirm**.
3. **Position Fixture** (hộp thoại "3 Position Fixture" trên màn hình chính DobotVisionStudio – thanh tiêu đề có logo, menu **File / Settings / Tools / System / Help**, hàng biểu tượng công cụ; nút chạy được khung đỏ): **Position Correction** – Choose Mode By Point / By Coordinate; **Origin** "2 Fast Match1.Match Poi(nt)"; **Angle** "2 Fast Match1.MatchBox(Angle)"; ScaleX, ScaleY; nút **Create Reference** (khung đỏ) → hộp **Tips** "Fiducial point created!" có dấu tích xanh và nút **Apply**.
4. **OCV** (hộp thoại "4 OCV", tab **Character Model** có nút **+ Train Model**, nhập / xuất / xóa) mở cửa sổ **Character Training Model** năm bước:
   - Bước 1 Design: (1) chọn công cụ chữ nhật, (2) bấm nút tạo; vùng chữ "Detection" phủ xanh dương; Model Parameter: Scale Mode Mannual, Speed Scale 3.0, Accuracy Scale 3, Thresh Mode Auto, Contrast Threshold 33. Đáy "x: 1622 y: 769 Gray: 64", **Next Step**.
   - Bước 3 Setting Fine: (1) vẽ khung, (2) bấm **Model Training**; mỗi ký tự có khung **xanh dương** riêng, chữ viền **xanh lá**, khung ngoài **đỏ**. **Training Parameter**: Scale Mode Auto, Precision Pyrami(d) 1.00, Speed Pyramid 3.00, Thresh Mode Auto, Model Low Thre(shold) 20. **Exact Location Parameter**: Min Match Score 0.50; Angle Range −180 — 180; Threshold Type "Auto Threshold"; **Correct Flag** (công tắc bật); Width Tolerance 1.20; Height Tolerance 1.20. (3) **Next Step**.
   - Bước 4 Setting Detection: (1) bấm công cụ thêm mặt nạ; (2) hộp **"Set Successfully!"** có dấu tích xanh, nút **Apply**; (3) **Next Step**.
   - Bước 5 Statistical Training: (1) nút **+** cam cạnh "Calibrated1/1" mở menu (2) **Current Image / Cache Image / Local Image / Import Folder**; (3) bấm ô **Current Image ✓**; "Training Image Count 1"; **Statistical Training Result** hiện chín ký tự "D e t e c t i o n" đánh số 0–8. Nút **OK**.
   - Tab Character Model sau khi huấn luyện: lưới ký tự xám "D e t e c t i o" (0–7) và "n" (8).
5. **Image Morphology** ("4 Image Morphology"): Basic Params – Input Source "3 OCV1.FlawImage", ROI Area như Fast Match; Run Params – **Morphology Type** "Opening", **Structuring Element** "Ellipse", Element Width 5, Element Height 5.
6. **Blob Analysis** ("5 Blob Analysis"): Input Source "4 Image Morphology1.Outp(utImage)"; Run Params – Threshold Mode "Single Threshold"; Polarity "Brighter Than Bachground"; Low Threshold 100; Number to Find 100; Minimum Pore Area 0; **Area Enable** (bật); Area Range 10 — 999999; Enable Contour Output (tắt).
7. **Calibration Transformation** ("7 Calibration Transformation"): Input Source "0 Image Source1.ImageData" (khung đỏ); **Coord Input** – Input Mode By Point / By Coordinate, **Coord Point** "1 Fast Match1.Match Poi(nt)", **Angle**, **Coord Type** "Image Coord"; **Align File** – Calib Matrix, **Load Calibration File** "C:\Users\…\Desktop\…" (khung đỏ); bấm **Confirm** (khung đỏ).
8. **Move Point** ("8 Move Point"): X và Y liên kết "7 Calibration Transforma(tion)…", Z −60, R 0 (di chuyển robot đến vật).
9. **Condition Detection** ("10 Condition Detection"): Judge Method "All – Condition Conforming, The Result is OK"; "int0 | 3 OCV1.Flaw(Num) | 0.000 — 0.000"; "int1 | 5 Blob Analys(is)… | 1.000 — 1000.000".
10. **Branch** ("11 Branch"): Condition Input "10 Condition Detection1.(…)"; **Index by Value**; bảng **Branch | Condition Input Value**: "Module ID:12 | 1", "Module ID:14 | 0" (mũi tên đổi thứ tự).

### 3.2 Khớp mẫu tròn (Circle Template Match, tr. 358–366)

- **Move Point** ("13 Move Point"): X, Y liên kết "12 Calibration Transform(ation)…", Z −40, R "7 Variable Calculation1.v(ar)…".
- **SuctionCup** ("14 SuctionCup", tab Run Params): công tắc **ON/CLOSE** bật / tắt giác hút.
- **Circle Search** ("1 Circle Search"): Basic Params – Input Source "0 Image Source1.ImageData" (khung đỏ), ROI Creation **Draw** (khung đỏ), Shape (khung góc, chữ nhật, hình tròn bốn chốt), Blind Region, Position Fixture. Run Params – **Sector Radius** 230 — 250; Edge Type "Strongest Edge"; Edge Polarity "Both"; Contrast Threshold 15; Filter Size 1; Caliper Number 30; Reject Number 0; **Init Locating** (bật).
- **Calibration Transformation** ("3 …" và "6 Calibration Transformation"): Coord Point "1 Circle Search1.Center P(oint)" / "2 Circle Search2.Center P…"; Coord Type "Image Coord"; Load Calibration File "C:\Users\…\Desktop\…".

### 3.3 Phân loại màu (Color Sorting, tr. 309–316)

1. **N-point Calibration** trên màn hình chính DobotVisionStudio (thanh bên trái là cột biểu tượng nhóm công cụ dọc). Hộp thoại **"2 N-point Calibration"** – Calib Params: Calibration Points Acquisi(tion) "Trigger Acquisition"; Calibration Points Input By Point; **Image Point** "1 CalibBoard Calib1.Calib(Points)"; **Translation Number** 9 + nút **bút chì** (1, khung đỏ); **Update File** (công tắc); **Set Calibration File Path**. **Phys Coord Params**: **Use Relative Coordinates** (bật); **Calibration Origin** 4. Đáy: **Clear Calibration Point / Create Calibration File** (khung đỏ) / **Execute**.
2. Bấm bút chì mở **Edit Calibration Points**: bảng **ID | ImagePosX | ImagePosY | PhyPosX | PhyPosY | Angle** chín dòng 0–8 (ví dụ "0 | 1208.670 | 563.758 | 0.000 | 0.000 | 0", "1 | 1530.617 | 556.559 | 176.160629 | −124.660805 | 0"); cuối mỗi dòng có nút **lấy tọa độ robot** (tròn xám, bước 2) và ⊗. Bấm nút đó hiện hộp "ok" dấu tích xanh, nút **Apply**. Đáy: **Refresh / Export / Import / Clear Calibrat(ion) / Confirm** (bước 3).
3. **Camera Set** (bấm biểu tượng **máy ảnh** trên thanh công cụ – bước 1): cột trái **Device List** với nút **+** (bước 2) và dòng "3 Global Camera1"; tab **Common Param(s) / Trigger Settings**. **Camera Connect**: GenTL Camera (công tắc); **Choose Camera** – ô thả xuống "Close" + nút làm mới, danh sách "Close / U3V MV-CE050-30UC (00G36429969)" (bước 3, khung đỏ); Real-time streaming; Reconnect Time. **Image Params**: Image Width 0, Image Height 0, **Pixel Format** (khung đỏ). Nút **Confirm**. Luồng: "0Image S…" → "1CalibBoa(rd)…" → "2N-point…".
4. **Color Extraction** ("1 Color Extraction", Run Params): ExtractList một ô màu hồng tím đã chọn; Color Space "RGB"; **ChannelOne (R)** 149–189; **ChannelTwo (G)** 83–135; **ChannelThree (B)** 107–133 (mỗi kênh khung đỏ, chữ đỏ R/G/B); **ColorInversion** (công tắc).
5. **Image Morphology** ("2 Image Morphology"): Input Source "1 Color Extraction1.OutputIm(age)" (khung đỏ), ROI Creation **Draw** (khung đỏ), **Confirm** (khung đỏ). Run Params: Morphology Type "Dilation"; Structuring Element "Rect"; **Iteration Times** 3; Element Width 3; Element Height 3.
6. **Blob Analysis** ("4 Blob Analysis"): Input Source "2 Image Morphology1.Outp(utImage)" (khung đỏ), ROI **Draw** (khung đỏ), **Confirm** (khung đỏ). Run Params: Threshold Mode "No Binarization"; Polarity "Brighter Than Bachground"; Number to Find 1; Minimum Pore Area 0; Area Enable (bật); Area Range 10 — 999999; Enable Contour Output (tắt); **Blob Image Output** (bật).
7. **Calibration Transformation** ("5 …"): Coord Point "4 Blob Analysis1.Centroid…"; Coord Type "Image Coord"; Load Calibration File "D:\Hik\DobotVisionStudio…"; **Refresh Signal**.
8. **Move Point** ("6 Move Point"): X, Y liên kết "5 Calibration Transforma(tion)…", Z −35, R 0; Run Params – **Move Mode** "JUMP".

### 3.4 Luồng kích hoạt bằng giao tiếp (Communication Trigger Flow, tr. 299–302)

**Luồng:** "0 Image…" → "1 Fast M…" → "2 Positio(n)…" → "3 Find Ci…" → "4 Send D(ata)…".

**Cửa sổ Communication Management** – cột trái năm mục dọc có biểu tượng: **Devices / Receive / Send / Heart(beat) / (Respon)se Config** (mục đang chọn chữ cam, nền sáng).

- **Devices:** **Device List** với nút **+**, dòng "1 TCP Client" + công tắc bật/tắt. **Parameter Settings**: **Target IP** bốn ô "127 . 0 . 0 . 1"; **Target Port** 7920; **Data upload** (bật); **AutoReconn(ect)** (bật); **Recive end c(har)** (tắt). Bên dưới: hai tab **Receive Data / Send Data**, khung văn bản lớn, ô đánh dấu **Shown as Hex**, nút **Clear**.
- **Receive:** **Receive Event List** + **+**: "0 Byte Match-Protoc(ol)", "1 Byte Match-Protoc…". Hai tab **Parse Config / Assembly Config**.
  - Parse Config: **Bind Device** "1 TCP Client"; **Basic Configuration** – **Byte Compar(e)** (công tắc), **ASCII to Hex** (công tắc); **Rule List** – cột **No | Name | Byte Start and End | Type | Sequence | Compare Rule**: "1 | in1 | 0 — 1 | byte | ABCD | = | 0100 | ⊗"; nút **+**.
  - Assembly Config: **Reply Device** (bật); **Delimiter** ";"; **Assembly List** – **No | Type | Content | Result**: "1 | int | in1 (liên kết) | ⊗"; nút **+**.
- **Send:** **Send Event List** + **+**: "0 Text-Direct Output". **Bind Device** "1 TCP Client"; **Delimiter** ";"; **Params List** – **No | Name | Type**: "1 | in1 | float | ⊗"; nút **+**.

### 3.5 Kiểm tra chi tiết kim loại (Detection for Defective Metal, tr. 274–277)

**Luồng** (ngang–dọc): "0 Image…" → "1 Fast M…" → "2 Positio(n)…" → "3 Intensit(y)…"; từ "2 Positio…" xuống "4 Find Ci…" → "5 P2P M(easure)…" (cũng nhận từ "3 Intensit…") → "6 If Mod(ule)…".

- **L2L Measure** ("13 L2L Measure", tr. 274): Input Source "0 Image Source1.ImageData"; **DataSource** → Source_selection **Subscribe / Draw**; **Line 1 Input** – Input Mode Line / By Point / By Coordinate, Select Line "3 Find Line1.OutputLine[]". Ảnh: khối kim loại có khe chữ nhật bo góc, mép khe viền xanh lá; chữ xanh lá góc trên ghi góc và khoảng cách.
- **Fast Match** – ModelSettings: ảnh 915 × 732 (chi tiết dập kim loại lớn hình vòm), vùng mẫu **xanh dương** ở góc dưới trái bao một cạnh vát và lỗ nhỏ, đường đặc trưng **xanh lá**, dấu + ở tâm; danh sách "Rect" (con mắt, +, thùng rác); **Settings**: Scale Mode Auto, Feature Scale 5.7, Thresh Mode Auto, Contrast Threshold 35. Hộp thoại "1 Fast Match" tab **Feature Template**: + Create / Load, dòng "New Temp ↑ ↓ ⊗", ảnh thu nhỏ mẫu, nút **Edit Model / Delete All Model**.
- **Find Circle** ("3 Find Circle", Run Param): Radius Range 10 — 100; **Search Mode** "Max Contrast"; Edge Polarity "Any"; Contrast Thre(shold) 15; Filter Size 1; Caliper Numb(er) 30; Number to Ig(nore) 0; "Advance ⌄". Ảnh: lỗ tròn đen viền **xanh lá** trong ROI vuông xanh lá; chữ xanh lá "Radius:26.150".
- **P2P Measure** ("5 P2P Measure"): Input Source "0 Local.ImageData"; **Start Point** – Input Mode By Point / By Coordinat(e), **Startpoint** "3 Find Circle.Center Po(int)"; **End Point** – **Endpoint** "4 Intensity Measure.De(fect…)". Ảnh: **đoạn xanh lá** nối tâm lỗ đến điểm đo; chữ xanh lá "ModuleStatus:1 Angle:-20.818 ,Distance311.987".
- **Intensity Measure** ("4 Intensity Measure"): Input Source "0 Local.ImageData"; ROI Creation Draw / Inherit; Shape (khung góc, tròn, chữ nhật – đang chọn, viền cam); "ROI Para(m) ⌄"; **Position Corr(ection)** (bật); **Choose Mode** By Info / By Point / By Coordinate. Ảnh: ROI **chữ nhật xanh lá** đặt trên vùng sáng của vòm; chữ xanh lá "ModuleStatus:1 MinValue:90 MaxValue:255 AvgValue:201.375 StdValue:35.968 Contrast:61.565".
- **If Module** ("6 If Module"): Judge Method "All – Condition Conforming, The Result is OK"; bảng **Conditioned | Valid Value Range**: "5 P2P Measure.p2(pDistance) | 170.00 — 320.00 | ⊗", "4 Intensity Measu(re)… | 130.00 — 1000.0 | ⊗"; ô kiểu "int" + nút **+**.
- Kết quả cuối (tr. 279): ảnh 1280 × 1024 với chữ lớn **xanh lá "Result:OK"** ở góc trên trái.

### 3.6 Đo đường kính (Diameter Measurement, tr. 336–342)

**Luồng** (dọc, khối nhạt): "0Image S…" → "2Circle Se(arch)…" → "3Scale Tra(nsformation)…" → "4Calibrati(on Transformation)…" → "5Move Po(int)…" → "6Speed R(atio)…" → "7Conditio(n Detection)…" → "8Branch1" → hai nhánh "9Move Po…" → "10Suction…" và "11Move P…" → "12Suction…".

1. **Circle Search** ("2 Circle Search"): Input Source "0 Image Source1.ImageData"; ROI Draw; Shape (khung góc, chữ nhật, tròn bốn chốt); Blind Region; Position Fixture.
2. Tìm bán kính (tr. 339): ảnh bốn đĩa tròn in chữ "45mm Measure", "42mm Measure", "50mm Measure", "38mm Measure". Chú thích đỏ: "Enter the min.value and max.value of the target circle" – **Sector Radius** 0 — 1000 (khung đỏ); "Note down the X coordinate here" – đưa chuột lên hai mép đĩa và đọc tọa độ X ở góc dưới ảnh; bật **Init Locating** (khung đỏ). Sau đó "1. (1200−598)/2=309" → đặt **Sector Radius 300 — 320**, (2) bấm **Execute**; chú thích "Adjust range of radius according to detected value", "Target circle": đĩa 45mm được bao bằng các **vạch caliper xanh dương** quanh chu vi, chữ xanh lá "Radius:312.0149".
3. **Scale Transformation** ("3 …"): Pixel Interval "2 Circle Search1.Radius[]"; Load Calibration File "C:\Users\…\Desktop\…"; Refresh Signal.
4. **Calibration Transformation** ("4 …"): Coord Point "2 Circle Search1.Center P(oint)"; Coord Type Image Coord; Load Calibration File.
5. **Move Point** ("5 Move Point"): X, Y "4 Calibration Transforma(tion)…", Z −55, R 0.
6. **Condition Detection** ("7 …"): "int0 | 4 Calibration… | 15.000 — 20.000" (đường kính thật nằm trong khoảng thì OK).
7. **Branch** ("8 Branch"): Condition Input "7 Condition Detection1.r(esult)"; Index by Value; "Module ID:9 | 1", "Module ID:11 | 0".

### 3.7 Đo khoảng cách (Distance Detection, tr. 279–281)

**Luồng** ngang: "0 Image…" → "1 Fast M…" → "2 Positio(n)…" → tách "3 Find Ci…" → "5 Calib T…" và "4 Find Ci…" → "6 Calib T…", hợp vào "7 P2P M(easure)…".

Ảnh kết quả: dải chân linh kiện đen (răng lược) có một hàng chấm tròn trắng; chữ xanh lá nhỏ trên đầu. Bảng **Number | WorldPointX | WorldPointY | PixelScale** ("0 | 4.393 | 10.063 | 0.026").

### 3.8 Định vị lỗ USB (Location for USB Hole, tr. 271–274)

**Luồng:** "0 Image…" → "1 Match1" → "2 Positio(n)…" → bốn nhánh "3 Find Li…", "4 Find Li…", "5 Find Li…", "6 Find Li…" → bốn khối "7 L2L Me…", "8 L2L Me…", "9 L2L Me…", "10 L2L M…" (mỗi khối nhận hai đường) → "11 P2P…", "12 P2P…" → "13 L2L M…".

ModelSettings của Match1: ảnh 792 × 528, khe USB được phủ **vùng mẫu xanh dương**, viền đặc trưng **xanh lá**, dấu + giữa; Settings – Scale Mode Auto, Speed Scale 3.4, Feature Scale 1, Thresh Mode Auto, Contrast Threshold 14. Ảnh chạy: khe USB viền xanh lá trong ROI xanh lá, chữ "MatchPoint:(…) Angle:…".

Bốn khối **Find Line** ("3"–"6 Find Line"), Basic Params: Input Source "0 Image Source1.ImageData"; ROI Creation Draw; Shape (khung góc / **nhiều ô caliper**); Blind Region; **Position Correction** (bật); Choose Mode By Info / By Point / By Coordinate. Mỗi khối đặt một dải **caliper xanh dương** trên một cạnh của khe USB: cạnh trên, cạnh dưới, cạnh trái (dải dọc), cạnh phải (ô nhỏ xanh lá); điểm biên **+ xanh lá**, tâm khe dấu **+ đỏ**. Run Params (6 Find Line): Edge Type "Strongest Edge"; Edge Polarity "Light to Dark"; Contrast Threshold 5; Filter Kernel Half-Width 1; Caliper Number 6; Reject Number 0; "Fold >"; Distance to remove 5; Projection Width 5.

### 3.9 Hàm vòng lặp (Loop Function, tr. 282–283)

**Luồng:** "0 Image…" → "1 Fast M…" → "21000 Gro(up)…" (khối nhóm có hai cổng cam) → "4 Circle F(it)…"; bên trong nhóm: "2 Find Pe(ak)…" → "3 Data S(et)…".

- Hộp thoại "21000 Group Module", tab **Loop Params**: Loop Enable (bật); Cycle Start Value 0; **Cycle End Value** "1 Fast Match1.MatchNum[]"; Cycle Time(ms) 0; Break Loop (tắt). → Lặp một lần cho mỗi kết quả khớp mẫu.
- "2 Find Peak": ROI Creation **Inherit**; **Inheritance Mode** **By Region** / By Parameter; **Region** "1 Fast Match1.MatchRect" (mỗi vòng dùng khung khớp thứ i); Blind Region; Position Correction.

### 3.10 Kiểm tra lọ thuốc (Medicine Bottle Detection, tr. 289–294)

Màn hình chính có ba tab luồng **Flow0 / Flow1 / Flow2**.

- **Flow0 – đọc nhãn:** "0ImageSo(urce)…" → "1Fast Match" → "2Position…" → ba nhánh "3OcR", "4OcR", "5OcR" → "7Format M(odule)…" → "6Send Data". Ảnh 3840 × 2748: nhãn lọ in "2019/04/27", "190444", "2020/10/26"; chữ xanh lá góc trên "Format Result / date of manufacture2019/04/27 / batch number 190444 / expiry date2020/10/26". Bảng History: **Execute Number | Time | Module Data** ("10 | 2020-07-17 11:25:44:975 | Module Status:1Format Result: date of manufacture2019/04/27 batch number 190444 expiry date2020/10/26").
  - "7 Format Module": hàng nút chèn liên kết / văn bản / bảng / ⓘ; nội dung từng dòng: "\n", "date of manufacture", "<3 OcR.Text(%s)>[0]", "\n", "batch number", "<4 OcR.Text(%s)>[0]", "\n", "expiry date", "<5 OcR.Text(%s)>[0]"; **Input EndChar** ba nút **\r Return / \n Newline / \r\n Return+NewLine**; nút **Save**.
- **Flow1 – kiểm tra chữ in nắp:** "0ImageSo…" → "1OCV" → "2If Module" → "3Send Data". Ảnh nắp tròn trắng in "CLASSY·KISS". History: "ModuleStatus:1,FlawNum:0".
  - Character Training Model (bản 4 bước: Design / Setting Train(ing) – "draw ROI to determine s…" / Setting Train… – "split box for selecting th…" / Statistical Training). Bước 3: mỗi chữ trong **khung xanh dương**, nét chữ **xanh lá**; **Character Segmentation** + nút **Draw Cha(r)**: Char Segm… 5, Char Segm… 128, Display Bin(ary) (tắt), Character (Polarity) "Dark On Light"; **Training Parameter** + nút **Model Tr(aining)**: Scale Mode Auto, Fine Granu(larity) 1.00, Coarse Gra(nularity) 3.00, Thresh Mode Auto, Model Low… 0; **Exact Location Parameter ⌄**. Bước 4: Training Ima(ge) 8; kết quả 12 ký tự đánh số 0–11; "Calibrated8/10"; dải ảnh nắp có dấu ✓ xanh.
- **Flow2 – kiểm tra vết bẩn:** "15ImageS…" → "16BLOB" → "17Position…" → "18Image E(nhancement)…" → "19BLOB" → "13If Module" / "14gross pr(oduct)…"; "13If Module" → "12Branch…" / "20Send Data"; "12Branch…" → "11Save Im(age)…" / "21NG COU(nt)…". Ảnh: nắp trắng hình elip, vết bẩn nhỏ trong **khung xanh dương**; bảng **Number | Area | Perimeter | CentroidX | CentroidY | Angle | LongAxis…** ("0 | 1918.000 | 497.671 | 1882.795 | 1079.906 | 2.361 | 169.403").
  - If Module: "16 BLOB.BlobNum[] | 0.00 — 0.00", "19 BLOB.BlobNum[] | 0.00 — 0.00" (không có vết thì OK).
  - "12 Branch String": Input Text "13 If Module.strResult[]"; bảng **Branch | Condition Input Value | Debug Mode**: "11 | NG | (công tắc)", "21 | NG | (công tắc)".
  - Luồng tổng hợp: "24 Receive…" → "25 Logic…" → "26 Send…".

### 3.11 Giao tiếp nhiều luồng (Multi-Flow Communication, tr. 296–298)

- **Giao diện vận hành "Interface"** (cửa sổ riêng có nút thu nhỏ / phóng to / đóng): hàng trên ba ô ảnh kèm nhãn **Production information** (ảnh nhãn lọ, chữ xanh lá kết quả), **ocv** (nắp "CLASSY·KISS" chữ xanh lá), **Bottle bottom stain detection** (đáy lọ trắng với khung xanh dương). Giữa là khung **"detecting system"**: logo **ISO**, "total:15600", "NG quantity:32", "Currently through products" và ô **NG** nền đỏ chữ trắng. Dưới cùng ba nút lớn: **chạy một lần**, **chạy liên tục**, **dừng** (mờ khi chưa chạy).
- Luồng phụ: "0 Image…" → "1 Match1" → "2 If Mod(ule)…" → "3 Send D(ata)…"; ảnh vòng kim loại có các linh kiện hàn quanh vành.
- **Data Queue** – ô nổi "4 Data Q(ueue)…" trên ba thẻ luồng **Flow1 / Flow2 / Flow3**; mỗi thẻ có chấm đỏ (đang chọn), nút chạy một lần, chạy liên tục, cài đặt; dòng "19Times / 22.34ms", "1Times / 27.00ms", "1Times / 20.57ms" (số lần chạy, thời gian) và công tắc bật/tắt luồng. Hộp thoại **"4 Data Queue"**: **Queue Column number** – bảng **No. | Data Type | Queue Name** ("1 | string | queue0", "2 | string | queue1", "3 | string | queue2", mỗi dòng ⊗), nút **+**; **Queue Row Number** – **Queue Cache Row Number** 256; nút **Confirm / Clear**.
- **Receive Data** ("7 Receive Data") trong luồng "6 Shell M(odule)…" → "7 Receive…" → "11 Logic…" → "12 Send…": Data Source **Data Queue** (đang chọn) / Communication Device / Global Variable; **Data Queue** "4 Data Queue1"; **Row Number Acquisition** 1; **Input Data** – "out0 | queue0", "out1 | queue1", "out2 | queue2".
- **Global Variable**: nút **+ Add**, ô tìm "Enter Variable Name", nút **Save**; bảng **Index | Name | Remark | Type | Current Value | Input Source ⓘ | Binding Target Output ⓘ | Initial ⓘ | Operate** ("1 | var0 | | int | 0 | ------ | (liên kết) | (công tắc) | ⊗", tương tự var1, var2).

### 3.12 Khớp mẫu chữ nhật (Rectangle Template Match, tr. 347–355)

**Luồng** hai cột: "0Image S…" → "1Fast Mat(ch)…" → "2Fast Mat…" → "3Position…" → "4Position…" → "5Line Sear(ch)…" → "6Line Sear…" → "7Variable…" → "8Calibrati(on)…" → nối sang cột phải "9Move Po(int)…" → "10Suction…" → "11Move P…" → "12Calibrat…" → "13Move P…" → "14Suction…" → "15Move P…".

- **Fast Match 1 / 2**: Input Source "0 Image Source1.ImageData"; ROI Draw; Shape. ModelSettings (ảnh 2496 × 1900, khay ô vuông đen): chọn **chữ nhật** (khung đỏ), khoanh một ô – vùng **xanh dương**, viền **xanh lá**, dấu + giữa; Settings: Scale Mode Mannual, Feature Scale 3.0, Thresh Mode Auto, Contrast Threshold 7; "(x, y): (1649, 1072) Gray: 63". Tab Feature Model: "0 New Temp", ảnh thu nhỏ, **Edit Model / Delete All**.
- **Position Fixture 3 / 4**: Choose Mode By Point; Origin "1 Fast Match1.Match Poi(nt)" / "2 Fast Match2.Match Poi…"; Angle "…MatchBox(Angle)"; ScaleX, ScaleY; nút **Create Reference**.
- **Line Search 5 / 6**: Input Source; ROI Draw; **Shape** chọn **nhiều ô caliper** (khung đỏ); "ROI Param ⌄"; Position Fixture (bật); By Info / By Point; bấm **Execute** (khung đỏ). Ảnh: khay chữ "Match", các tấm "DOBOT"; dải **caliper xanh dương** đặt trên mép một tấm (mũi tên đỏ chỉ từ nút Shape sang ROI).
- **Variable Calculation** ("7 …"): biến "var0", biểu thức "<5 Line Search1.LineAngle>[0]-<6 Line Search2.LineAngle>[0]", Init 0, Output Type float. Bấm nút **máy tính** (khung đỏ) mở hộp soạn biểu thức **"var0"**: ô biểu thức + nút liên kết; bàn phím toán tử ( < > != == * / & ( ) ^ % , ||, số 0–9, + − ←) và hàm (**sin asin sinh asinh exp / cos acos cosh acosh sqrt / tan atan tanh atanh trunc / max min round log floor / pow abs ceil log10**); **Orignal Value** 0; công tắc **Initialize**; nút **Check / Cancel / Save**.
- **Calibration Transformation 8 / 12**: Coord Point "1 Fast Match1.Match Poi(nt)" / "2 Fast Match2.Match Poi…"; Coord Type "Image Coord"; Load Calibration File "C:\Users\…\Desktop\…".
- **Move Point 9** (X, Y "8 Calibration Transforma(tion)…", Z −55, R 0) → **SuctionCup 10** (ON/CLOSE **bật** – hút vật) → **Move Point 11** (X, Y như trên, Z 30, **R "7 Variable Calculation1.v(ar0)"** – xoay theo độ lệch góc) → … → **SuctionCup 14** (tắt – nhả vật).

### 3.13 Hiệu chuẩn robot (Robot Calibration, tr. 305–306)

Màn hình chính DobotVisionStudio: luồng "0Image S…" → "1CalibBoa(rd)…" → "2N-point…". Ảnh 2496 × 1900: bảng bàn cờ 4 × 4 có chữ A, B, C, D ở bốn góc; các góc ô đánh dấu **xanh lá**; chữ xanh lá trên đầu "Calibration Error: 0.1858… Pixel Accuracy: 0.003…". Bảng **Number | ModuStatus | Calibration Error | Scale | Pixel Accuracy | CalibPointNum** ("0 | 1 | 0.186 | 315.579 | 0.003 | 9").

- **"1 CalibBoard Calib"** – Basic Params: Input Source "0 Image Source1.ImageData" (khung đỏ); Shape (khung góc / tròn / chữ nhật); **Calib Params** – Set Calibration File Path, **Update File** (công tắc). Run Params: Origin(X) 0.00; Origin(Y) 0.00; Rotation Angle 0.00; **Coordinate System Mode** "Left-Handed Coordinate Sy(stem)"; **Physical Size** 1.00; **Calibration Board Type** "Checkboard Calibration Boa(rd)" (khung đỏ); nhóm **Run Params** – **DOF** "Scale, Rotation, Aspect Ra(tio)…". Đáy: **Create Calibration File / Continue / Execute / Confirm**.
- **"2 N-point Calibration"**: **Calibration Points Acquisi(tion)** "Trigger Acquisition" (khung đỏ); By Point; Image Point "1 CalibBoard Calib1.Calib(Points)"; Translation Number 9 + bút chì; Update File; Set Calibration File Path; Phys Coord Params – Use Relative Coordinates (bật). Đáy: **Clear Calibration Point / Create Calibration File / Execute**.

### 3.14 Hàm script (Script Function, tr. 284–287)

- Luồng có nhóm: "0 Image…" → "1 Fast M…" → "21000 Gro(up)…" → "4 Circle F(it)…"; ảnh bánh răng với vòng tròn khớp **xanh lá**, điểm loại **+ đỏ**.
- Luồng script: "0 Image…" → "1 Fast M…" → "2 Positio(n)…" → "3 Find Ci…" → "4 Shell M(odule)…" → "5 Format…" → "6 Send D(ata)…".
- **"0 / 4 Shell Module"**: Input Param (nút OK) – bảng **Param | (kiểu) | Orignal Value**: "var1_In(put) | int | 1 Find Cir(cle)…" hoặc "circle_r | float | 3 Find Circ(le)…"; nút **+**. **Output Param** (bút chì): "› var1_Output (int)". Trình soạn mã (nút **Lead In / Lead Out**, biểu tượng người dùng góc phải): mẫu C# –
  `using System; using System.Text; using System.Windows.Forms; using Hik.Script.Methods;`
  `class UserScript : ScriptMethods, IProcessMethods` gồm biến `int processCount;` (và ví dụ `float d;`), hàm `Init()` ("Init in Precompile", `processCount = 0;`) và hàm Process. Đáy: **Precompile / Execute / Confirm**.

## 4. Phần riêng của Dobot (tham khảo, không bắt buộc làm theo)

Các màn hình này chỉ có ở bản DobotVisionStudio (điều khiển tay robot Dobot). App hiện không có robot nên chỉ ghi lại để tham khảo.

- **Time Consuming View** (tr. 65): bấm biểu tượng nhỏ cạnh "Flow 41.72ms" trên thanh trạng thái (mũi tên đỏ chỉ vào) sẽ mở hộp **"Time Consuming View"**. Hộp có dòng **"Flow Time: 41.72ms"** và bảng **Module Name | Tool Time(ms) | Algorithm Time(ms)**, ví dụ "Image Source1 | 24.50 | 23.77" và "Find Circle1 | 15.84 | 10.33" (khung đỏ). Ảnh nền: Find Circle với ROI vành khuyên gồm các tia **xanh dương**.
- **DobotPanel** (tr. 66–67): cửa sổ nền tối, phông chữ đơn cách (monospace).
  - Đầu cửa sổ: ô chọn ngôn ngữ "English", nút **Console Log** và nút x.
  - Ảnh robot. Ô chọn kiểu robot "Magician" (hoặc "MG400/M1Pro"), ô chọn cổng "COM3" (hoặc ô **IP** "192.168.1.6"), ô chọn dụng cụ "SuctionCup".
  - Nút **Connect** cam, nút **Home**, **ClearAlarm** (hoặc **Alarm**) và một công tắc. **Mode** chọn **JOG / STEP**. Thanh trượt **Speed**.
  - Cột tọa độ X, Y, Z, R và J1–J4 (ô số tối). Bốn **vòng điều khiển tròn** chia bốn góc phần tư: (Y+, X−, X+, Y−), (Z+, R−, R+, Z−), (J1−, J1+, J2−, J2+), (J3−, J3+, J4−, J4+).
  - Hàng **Forbid ▾ Gripper**, các chấm chọn **SuctionCup** và **Laser**.
  - Nhóm **Dobot Params Setting**: Joint Velocity, Joint Acceleration, XYZ Velocity, XYZ Acceleration, Z Limit, Jump High; nút **OK**.
- **DobotStudio** (tr. 308, dùng khi hiệu chuẩn robot):
  - Hàng trên: Magician, COM7, nút tròn **Disconnect**, ô dụng cụ "Pen" (khung đỏ), **ClearAlarm**, nút **Home**.
  - Tọa độ X 97.1035, Y 0, Z −1.9847, R 0; Joint1–4.
  - Vòng **X+ / X− / Y+ / Y−** (khung đỏ) có hình robot ở giữa, vòng Z± / R±, vòng J1± / J4± và vòng J2± / J3±.
  - Trục **L** với nút L+ / L−; **Speed** 50.
  - Hàng Forbid Gripper, SuctionCup, Laser, Motor(M1).
  - Dobot params Setting: tất cả 200; Z Limit 100; Jump High 20; nút **OK**.
- **Protocol Assembly** (tr. 260): luồng "0 Format…" và "1 Format…" hợp vào "2 Protoc(ol Assembly)…".
  - **Assemble mode**: **Handler Mode** chọn **Text** (có thêm **Split Symbol** ",") hoặc **Script** (có thêm **Select Path** kèm nút thư mục).
  - **Assemble List**: bảng **Index | Content** gồm "1 | 0 Format Module1.(…)" và "2 | 1 Format Module2.(…)", mỗi dòng có ⊗; nút **+**.
- **Move Point** (tr. 261): tab Basic Params có X, Y, Z, R (ô liên kết). Tab Run Params có **Move Mode** chọn **MOVJ** (chuyển động khớp), **MOVL** (đường thẳng) hoặc **JUMP** (nhấc–di–hạ); danh sách thả xuống có khung đỏ.
- **Speed Ratio** (tr. 263): **Speed Ratio** 60. Luồng: "0Speed R…" → "1Move Po…" → "2Speed R…" → "4Move Po…" (các khối nhạt có viền nét đứt khi chưa cấu hình).
- **Home Calibration**: hộp thoại trống, chỉ có tab Basic Params / Result Show.
- **SuctionCup**: công tắc **ON/CLOSE**. **Gripper**: ô **ON/CLOSE** chọn **Forbidden / Close / On**. **Laser**: công tắc **Laser**.
- **IO Function** (tr. 266–267): Basic Params có **Address** (liên kết). Run Params có **IO Function** chọn **DO / Dummy / PWM / DI / ADC**.
- **IO Output**: Address; Run Params **Level** chọn **High / Low**. **IO Input**: chỉ có **Address**.
