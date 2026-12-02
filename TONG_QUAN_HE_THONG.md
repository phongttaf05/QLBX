# Tổng quan hệ thống quản lý bãi xe

Cập nhật ngày 29/11/2026, tổng hợp từ mã nguồn hiện tại.

## 1. Mục đích và tác nhân

Hệ thống quản lý bãi xe chung cư, hỗ trợ ô tô, xe máy, vé lượt, vé tháng, nhận diện biển số, giám sát vào/ra, thu phí và tra cứu lịch sử.

| Tác nhân | Công việc chính |
|---|---|
| Quản trị viên (Admin) | Quản lý tài khoản, quyền, căn hộ, cư dân, phương tiện, loại xe, camera, giá vé, sức chứa ô tô, xét duyệt vé tháng, xem thống kê và cảnh báo. |
| Bảo vệ (BaoVe) | Chọn làn, kiểm tra nhận diện, xác nhận xe vào/ra, thu phí, xử lý ngoại lệ, xem xe trong bãi và lịch sử. |
| Cư dân (CuDan) | Quản lý hồ sơ, đổi mật khẩu, đăng ký phương tiện, yêu cầu cấp/gia hạn vé tháng, xem lịch sử gửi xe và thanh toán. |
| Khách gửi xe | Sử dụng vé lượt, được bảo vệ tiếp nhận và thu phí tại cổng ra. |
| Camera và dịch vụ AI | Cung cấp hình ảnh, phát hiện biển số, đọc ký tự và phân loại xe cho luồng giám sát. |

## 2. Công nghệ và kiến trúc

- Web dùng C#, ASP.NET Core MVC .NET 8, Razor, Bootstrap và JavaScript; tổ chức thành các Areas Admin, BaoVe, CuDan.
- Dữ liệu dùng SQL Server, Entity Framework Core 8; CSDL mặc định có tên QuanLyBaiXe.
- AI dùng Python, FastAPI, Uvicorn, OpenCV, NumPy, ONNX Runtime, FastPlateOCR; yt-dlp lấy nguồn phát YouTube.
- Web gọi Python qua HTTP. Ảnh tải lên dùng multipart/JSON; camera dùng luồng NDJSON gồm khung hình, kết quả nhận diện và tín hiệu duy trì kết nối.
- Controller tiếp nhận thao tác; các service xử lý nghiệp vụ, giá, thanh toán, cảnh báo; EF Core đọc/ghi CSDL.
- Đăng nhập bằng cookie, mật khẩu BCrypt, phân quyền theo vai trò; các thao tác POST tại cổng có kiểm tra chống giả mạo yêu cầu.

Luồng chính là Camera/ảnh → Python AI → Web → đối chiếu CSDL → bảo vệ quyết định → cập nhật lượt gửi, thanh toán và trạng thái barrier.

## 3. Cơ sở dữ liệu

Các bảng được ánh xạ trong QuanLyBaiXeContext gồm 16 nhóm thực thể sau.

| Bảng | Dữ liệu và vai trò |
|---|---|
| PhanQuyen, NguoiDung | Vai trò, tài khoản, mật khẩu băm, trạng thái, liên kết cư dân. |
| CanHo, CuDan | Căn hộ, tòa, tầng, chủ hộ và thông tin cư dân. |
| PhuongTien, CuDanPhuongTien | Biển số, loại xe, trạng thái và quan hệ cư dân với phương tiện. |
| LoaiXe | Tên loại, giá cơ bản, giá vé tháng, nhóm giám sát OTO/XE_MAY, sức chứa cấu hình. |
| LanXe, Camera | Hướng vào/ra, loại xe được tiếp nhận, làn tổng hợp, thông tin và vị trí camera. |
| TheXeThang | Xe, căn hộ, kỳ hiệu lực, giá mỗi tháng, số tháng, yêu cầu và kết quả xét duyệt. |
| CauHinhGiaVeBuoi | Giá theo loại xe, khung giờ và khoảng ngày áp dụng. |
| LuotGuiXe | Loại vé, biển số, ảnh, thời gian, bảo vệ, làn/camera vào và ra, phí, trạng thái lượt và thanh toán. |
| ThanhToan | Lượt gửi, người thu, số tiền, phương thức, mã giao dịch và kết quả. |
| KetQuaNhanDang | Kết quả AI gắn với lượt gửi. |
| CanhBao, NhatKyHeThong | Sự kiện bất thường, xử lý cảnh báo và lịch sử thao tác. |

Quan hệ chính gồm căn hộ có nhiều cư dân; cư dân liên kết phương tiện; phương tiện thuộc loại xe và có các kỳ vé tháng; lượt gửi liên kết phương tiện/vé tháng khi có, loại xe, làn, camera và bảo vệ. Một lượt gửi có thể liên kết nhiều thanh toán, cảnh báo và kết quả nhận dạng.

Ảnh giám sát lưu thành tệp trong QuanLyBaiXe.Web/App_Data/GatePhotos, CSDL lưu đường dẫn tham chiếu. Các script bổ sung CSDL nằm trong QuanLyBaiXe.Web/Database, từ 01 đến 05, bao gồm làn xe, vé tháng, xét duyệt, làn tổng hợp và sức chứa.

## 4. Quy trình xe vào

1. Bảo vệ chọn làn chuyên loại xe hoặc làn tổng hợp; camera nhận diện liên tục hoặc bảo vệ tải ảnh/nhập biển số.
2. Hệ thống chuẩn hóa biển số, xác định loại xe, kiểm tra đúng làn, lượt đang mở, vé tháng còn hiệu lực và sức chứa ô tô.
3. Vé tháng hợp lệ được gắn vào lượt; trường hợp tiếp nhận theo vé lượt sẽ thu phí khi ra.
4. Bảo vệ xác nhận mở cổng. Hệ thống lưu ảnh, thông tin vào và tạo lượt ở trạng thái TRONG_BAI.
5. Camera tiếp tục phát, giao diện giả lập xe đi qua rồi barrier đóng.

Nhận diện mới chỉ phục vụ đối chiếu. Việc xác nhận tiếp nhận thành công mới ghi nhận xe đã vào bãi.

## 5. Quy trình xe ra và thu phí

1. Nhận diện biển số, tìm lượt TRONG_BAI, hiển thị thông tin/ảnh vào và thông tin ra để đối chiếu.
2. Kiểm tra biển số, loại xe, làn và điều kiện thanh toán.
3. Lượt dùng vé tháng có phí lượt bằng 0. Vé lượt được tính phí theo cấu hình giá.
4. Bảo vệ ghi nhận thanh toán nếu phát sinh phí, sau đó xác nhận mở cổng.
5. Lưu thông tin ra, chuyển lượt thành DA_RA, giải phóng chỗ ô tô và tiếp tục camera.

Phí vé lượt hiện được tính bằng số ngày chênh lệch giữa ngày ra và ngày vào × 4 × giá cơ bản, cộng giá khung giờ tại thời điểm ra. Khi thiếu khung giờ phù hợp, phần phí ra dùng giá cơ bản. Hệ thống tính lại phí lúc thu và yêu cầu đối chiếu lại nếu số tiền đã thay đổi.

Thanh toán lưu phương thức, người thu và mã giao dịch, đồng thời cập nhật lượt thành DA_THANH_TOAN. Luồng hiện tại ghi nhận thu tiền qua giao diện bảo vệ.

## 6. Vé tháng và quản lý sức chứa

- Cư dân đăng ký phương tiện, gửi yêu cầu cấp hoặc gia hạn vé tháng; quản trị viên xét duyệt.
- Vé lưu giá tại thời điểm đăng ký và số tháng tính phí. Tổng giá vé bằng giá mỗi tháng × số tháng.
- Trạng thái có CHO_DUYET, CHUA_HIEU_LUC, DANG_HIEU_LUC, HET_HAN, TAM_KHOA, HUY, TU_CHOI. Kiểm tra thời hạn và kỳ trùng khi cấp/gia hạn.
- Ô tô có số chỗ tối đa cấu hình trong LoaiXe, giá trị khởi tạo của script là 10; admin chỉnh ở quản lý loại xe.
- Số xe đang gửi được tính từ lượt TRONG_BAI. Hết chỗ ô tô thì cổng vào giữ barrier đóng; mức 0 dừng tiếp nhận ô tô. Xe máy được thống kê số lượng và tiếp nhận linh động.
- Khi xác nhận xe vào, hệ thống dùng giao dịch và khóa dữ liệu sức chứa để kiểm tra chỗ còn lại giữa các làn hoạt động đồng thời.

## 7. Nhận diện xe và biển số

**Camera YouTube và chương trình mô phỏng trực tiếp**

1. yt-dlp lấy URL phát, OpenCV đọc video; vùng tìm kiếm mặc định là toàn khung hình.
2. YOLO11n chuyên biển số tìm vị trí biển; cắt ảnh, chỉnh phối cảnh/độ nghiêng và xử lý bố cục một hoặc hai hàng.
3. FastPlateOCR đọc ký tự, chuẩn hóa theo dạng biển số Việt Nam; biển hai hàng có xử lý tách hàng.
4. Bộ lọc theo dõi kết quả qua các lần đọc, chỉ tiếp nhận độ tin cậy lớn hơn 90%.
5. YOLO11n nhận diện khối xe, ghép biển với xe theo vị trí và phân nhóm ô tô/xe máy; trả ảnh khối xe, ảnh biển số, loại xe và độ tin cậy.
6. Python đưa sự kiện vào hàng đợi; web hiện tối đa 8 ảnh gần nhất với viền xanh và nhãn biển số – loại xe. Chương trình desktop hiển thị bằng OpenCV.

**Ảnh tải lên**

API /api/ai/license-plate hiện dùng plate_service.py với YOLOv9, xử lý hình học và FastPlateOCR; có nhánh EasyOCR dự phòng. Luồng YOLO11 của YouTube nằm ở youtube_camera_sim.py.

Kết quả phụ thuộc kích thước biển, độ nét, góc nhìn, ánh sáng và che khuất. Khi không đủ dữ liệu hoặc chưa rõ loại xe, bảo vệ có thể kiểm tra ảnh và nhập/chọn thủ công.

## 8. Hàng đợi, cảnh báo và barrier giả lập

- Camera làn tổng hợp nằm trên; phần thông số AI và đối chiếu nằm dưới, tự chạy khi có sự kiện nhận diện đủ điều kiện.
- Python tạm dừng video khi gửi xe sang web. Xe chờ đối chiếu, xác nhận hoặc thu phí; web gửi lệnh tiếp tục sau quyết định.
- Danh sách biển số đã xếp hàng được giữ trong phiên camera, độc lập với 8 ảnh hiển thị, tránh gửi lặp ở mỗi khung hình.
- Khi xe vừa được ghi nhận vào bãi, trạng thái mới cho phép nhận diện lại một lần để cảnh báo xe đã có lượt gửi. Chọn “Không cho vào · Tiếp tục camera” sẽ giữ barrier đóng và tiếp tục video.
- Khi xe ra, cổng vào có thể tiếp nhận lượt mới. Tải lại trang tạo phiên hàng đợi mới; dữ liệu lượt gửi vẫn nằm trong CSDL.
- Các tình huống xử lý gồm xe đã trong bãi, không tìm thấy lượt ra, sai làn, thiếu loại xe, biển không khớp, AI chưa chắc chắn, thiếu giá, chưa thu phí hoặc hết chỗ.
- Có luồng xác nhận thủ công kèm lý do và ghi nhật ký. Giao diện đang mô phỏng trạng thái mở/đóng barrier.

## 9. Vận hành và tệp chính

- Chạy BaiXe.bat ở thư mục gốc, chọn mở, đóng hoặc khởi động lại web và Python. Web mặc định localhost:5079, Python 127.0.0.1:8000.
- PythonAiHostedService tự khởi động và giám sát Python khi bật AutoStart; cấu hình địa chỉ AI và video trong appsettings.json.
- GiamSatController, ParkingGateService xử lý cổng; PricingService tính phí; PaymentService ghi nhận thu tiền; ParkingPlateIndex lưu bộ nhớ đệm biển đang trong bãi.
- PythonAI/app/routers/youtube_gate.py quản lý stream, hàng đợi, tạm dừng/tiếp tục; PythonAI/app/services/youtube_camera_sim.py xử lý AI YouTube và mô phỏng desktop.
- /api/ai/health kiểm tra dịch vụ; /docs hiển thị API Python. Nhật ký chạy bằng BaiXe.bat nằm trong QuanLyBaiXe.Web/obj/BaiXe.log và BaiXe.err.log.
- Mã nguồn còn có FaceComparer dùng YuNet/SFace và các trường ảnh mặt; luồng cổng tổng hợp hiện đối chiếu biển số và loại xe, chưa gọi nhận diện khuôn mặt.
