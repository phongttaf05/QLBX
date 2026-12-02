# Hệ thống Quản lý Bãi gửi xe Thông minh (QLBX)

Phần mềm quản lý bãi gửi xe chung cư tích hợp nhận dạng biển số xe tự động bằng thị giác máy tính và học sâu, kết hợp **ASP.NET Core 8.0 MVC**, **SQL Server (Entity Framework Core 8)** và dịch vụ **Python FastAPI AI (ONNX Runtime, YOLO, FastPlateOCR)**.

---

## 1. Tính năng chính theo vai trò

| Vai trò | Phân hệ (Area) | Chức năng chính |
| --- | --- | --- |
| **Quản trị viên (Admin)** | `/Admin` | Dashboard thống kê doanh thu/lưu lượng; quản lý Căn hộ, Cư dân, Phương tiện, Loại xe và cấu hình sức chứa ô tô; xét duyệt yêu cầu cấp/gia hạn Vé tháng; cấu hình giá vé lượt chuẩn 24h (hỗ trợ khung giờ qua đêm); quản lý Camera, Lượt gửi xe, Cảnh báo an ninh, Tài khoản và Phân quyền. |
| **Nhân viên bảo vệ (BaoVe)** | `/BaoVe` | Kiểm soát cổng vào/ra theo làn chuyên biệt (ô tô/xe máy) hoặc làn tổng hợp; nhận diện biển số liên tục từ luồng camera/YouTube hoặc tải ảnh trực tiếp; hiển thị ảnh cắt biển số đã nắn phẳng, đối chiếu vé tháng, tính và thu phí vé lượt, xử lý cảnh báo và điều khiển barie mô phỏng (có luồng mở thủ công kèm lý do). |
| **Cư dân (CuDan)** | `/CuDan` | Xem hồ sơ cá nhân, đổi mật khẩu; đăng ký phương tiện; gửi yêu cầu cấp mới hoặc gia hạn vé tháng trực tuyến; tra cứu lịch sử gửi xe và thanh toán. |

---

## 2. Kiến trúc và Công nghệ

- **Ứng dụng Web trung tâm (`QuanLyBaiXe.Web`):**
  - C#, **ASP.NET Core 8.0 MVC**, Razor Views, Bootstrap 5, JavaScript, Chart.js, Flatpickr (chọn giờ chuẩn 24h).
  - **Entity Framework Core 8** kết nối **Microsoft SQL Server** (`QuanLyBaiXe`, 16 bảng thực thể) với giao dịch ACID, `ConcurrencyToken`, `IsolationLevel.Serializable` khi xét duyệt vé tháng và ràng buộc chống trùng lượt đang trong bãi.
  - Xác thực **Cookie Authentication** (Sliding 8 giờ), mật khẩu băm **BCrypt** (`BCrypt.Net-Next`), phân quyền RBAC theo vai trò (`Admin`, `BaoVe`, `CuDan`), bảo vệ CSRF (`[ValidateAntiForgeryToken]`) và ký mã hóa phiên cổng (`CaptureToken` qua `IDataProtectionProvider`).
  - Dịch vụ nền `PythonAiHostedService` tự động giám sát `/api/ai/health` và khởi chạy tiến trình Python AI cục bộ.
- **Dịch vụ Trí tuệ Nhân tạo (`PythonAI`):**
  - **Python, FastAPI, Uvicorn, OpenCV, NumPy, ONNX Runtime, FastPlateOCR**, `yt-dlp`.
  - **Luồng ảnh tải lên (`POST /api/ai/license-plate`):** `YOLOv9` pretrained tìm biển số (`yolo-v9-s-608-license-plate-end2end`) → nắn phẳng phối cảnh (`Otsu` + `Canny` + `approxPolyDP` / `warpPerspective` và `minAreaRect` / `warpAffine`) → `FastPlateOCR` (`cct-s-v2-global-model`) → chuẩn hóa định dạng biển số Việt Nam (có nhánh `EasyOCR` dự phòng).
  - **Luồng camera YouTube & mô phỏng trực tiếp (`/api/ai/youtube-gate`):** `yt-dlp` + OpenCV đọc luồng video, `YOLO11n` nhận diện biển số và phân loại xe (ô tô / xe máy), `FastPlateOCR` đọc ký tự, đẩy sự kiện qua NDJSON kèm hàng đợi tạm dừng/tiếp tục chờ bảo vệ xác nhận.

---

## 3. Cấu trúc thư mục

```text
QuanLyBaiXe_Solution/
├── QuanLyBaiXe.sln                 # Solution chính
├── BaiXe.bat                       # Menu mở / đóng / khởi động lại Web & PythonAI
├── scripts/                        # Tập lệnh PowerShell vận hành (BaiXe.ps1)
├── TONG_QUAN_HE_THONG.md           # Tài liệu tổng quan kỹ thuật chi tiết
├── QuanLyBaiXe.Web/                # Ứng dụng ASP.NET Core 8.0 MVC
│   ├── Areas/
│   │   ├── Admin/                  # Phân hệ Quản trị viên
│   │   ├── BaoVe/                  # Phân hệ Trạm giám sát Bảo vệ
│   │   └── CuDan/                  # Phân hệ Cổng thông tin Cư dân
│   ├── Controllers/                # Account, Home, TestNhanDang
│   ├── Models/                     # QuanLyBaiXeContext và 16 thực thể CSDL
│   ├── Services/                   # ParkingGateService, PricingService, PaymentService, HttpAIService...
│   └── Database/                   # Các tập lệnh nâng cấp CSDL (01 -> 05)
├── PythonAI/                       # Dịch vụ AI FastAPI
│   ├── app/
│   │   ├── main.py                 # Khởi tạo ứng dụng FastAPI
│   │   ├── routers/                # license_plate.py, youtube_gate.py
│   │   └── services/               # plate_service.py, youtube_camera_sim.py
│   └── requirements.txt            # Danh sách thư viện Python
└── BaoCao/                         # Tài liệu báo cáo đồ án
```

---

## 4. Yêu cầu môi trường

- **.NET SDK 8.0** trở lên
- **Microsoft SQL Server** (LocalDB hoặc SQL Server Express/Developer)
- **Python 3.11 / 3.12**

---

## 5. Hướng dẫn cài đặt và chạy dự án

### Bước 1: Thiết lập Cơ sở dữ liệu
1. Tạo cơ sở dữ liệu `QuanLyBaiXe` trên SQL Server và cập nhật chuỗi kết nối `ConnectionStrings:DefaultConnection` trong `QuanLyBaiXe.Web/appsettings.json` cho phù hợp với máy của bạn.
2. Chạy lần lượt các tập lệnh SQL bổ sung trong thư mục `QuanLyBaiXe.Web/Database/`:
   - `01_ThemBonLanXe.sql` (cấu trúc 4 làn xe và chỉ mục chống trùng biển trong bãi)
   - `02_GiaVeThang.sql` (cấu hình đơn giá vé tháng)
   - `03_XetDuyetVeThang.sql` (luồng xét duyệt yêu cầu vé tháng)
   - `04_ThemLanTongHop.sql` (làn tổng hợp)
   - `05_SucChuaBaiXe.sql` (cấu hình sức chứa ô tô)

### Bước 2: Cài đặt thư viện cho `PythonAI`
```powershell
cd PythonAI
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
```
*(Các trọng số mô hình ONNX của `open-image-models` và `fast-plate-ocr` sẽ được tự động tải về trong lần chạy đầu tiên.)*

### Bước 3: Khởi chạy hệ thống

**Cách 1 — Chạy nhanh bằng menu `BaiXe.bat` (Windows):**
```powershell
.\BaiXe.bat start
```
Hoặc chạy `.\BaiXe.bat` để mở menu chọn mở, đóng hoặc khởi động lại cả Web và Python AI.

**Cách 2 — Chạy thủ công từng dịch vụ:**
```powershell
# Terminal 1: Chạy dịch vụ Python AI (mặc định http://127.0.0.1:8000)
cd PythonAI
.\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000

# Terminal 2: Chạy ứng dụng Web (mặc định http://localhost:5079)
cd QuanLyBaiXe.Web
dotnet run
```

---

## 6. Địa chỉ truy cập & API kiểm tra

- **Ứng dụng Web:** `http://localhost:5079`
- **Kiểm tra trạng thái dịch vụ AI:** `GET http://127.0.0.1:8000/api/ai/health`
- **Nhận dạng biển số từ ảnh:** `POST http://127.0.0.1:8000/api/ai/license-plate`
- **Tài liệu Swagger PythonAI:** `http://127.0.0.1:8000/docs`
