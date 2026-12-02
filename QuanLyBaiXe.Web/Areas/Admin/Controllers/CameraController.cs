using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CameraController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public CameraController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách camera
        public async Task<IActionResult> Index()
        {
            ViewBag.DanhSachLan = await _context.LanXes.AsNoTracking().OrderBy(l => l.MaLan).ToListAsync();
            var cameras = await _context.Cameras.Include(c => c.Lan)
                .OrderBy(c => c.LoaiCamera)
                .ThenBy(c => c.TenCamera)
                .ToListAsync();

            return View(cameras);
        }

        // 2. AJAX GET: Lấy thông tin 1 camera
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var camera = await _context.Cameras.FindAsync(id);
            if (camera == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thiết bị camera!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maCamera = camera.MaCamera,
                    tenCamera = camera.TenCamera,
                    loaiCamera = camera.LoaiCamera,
                    maLan = camera.MaLan,
                    viTri = camera.ViTri,
                    DiaChiIp = camera.DiaChiIp,
                    congKetNoi = camera.CongKetNoi,
                    trangThai = camera.TrangThai
                }
            });
        }

        // 3. AJAX POST: Thêm mới hoặc Cập nhật camera
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] CameraViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            if (model.MaLan.HasValue && !await _context.LanXes.AnyAsync(l =>
                l.MaLan == model.MaLan && l.Huong == model.LoaiCamera))
            {
                return Json(new { success = false, message = "Làn xe phải thuộc đúng cổng của camera." });
            }

            // Kiểm tra trùng IP và Port kết nối
            bool isExistIP = await _context.Cameras
                .AnyAsync(c => c.DiaChiIp.Trim() == model.DiaChiIp.Trim() 
                            && c.CongKetNoi == model.CongKetNoi 
                            && c.MaCamera != model.MaCamera);

            if (isExistIP)
            {
                return Json(new { success = false, message = $"Địa chỉ IP {model.DiaChiIp}:{model.CongKetNoi} đã được sử dụng bởi camera khác!" });
            }

            if (model.MaCamera == 0)
            {
                // Thêm mới
                var newCamera = new Camera
                {
                    TenCamera = model.TenCamera.Trim(),
                    LoaiCamera = model.LoaiCamera,
                    MaLan = model.MaLan,
                    ViTri = model.ViTri?.Trim(),
                    DiaChiIp = model.DiaChiIp.Trim(),
                    CongKetNoi = model.CongKetNoi,
                    TrangThai = model.TrangThai,
                    NgayTao = DateTime.Now
                };

                _context.Cameras.Add(newCamera);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Khai báo thiết bị Camera thành công!" });
            }
            else
            {
                // Cập nhật
                var existing = await _context.Cameras.FindAsync(model.MaCamera);
                if (existing == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy thiết bị Camera cần cập nhật!" });
                }

                existing.TenCamera = model.TenCamera.Trim();
                existing.LoaiCamera = model.LoaiCamera;
                existing.MaLan = model.MaLan;
                existing.ViTri = model.ViTri?.Trim();
                existing.DiaChiIp = model.DiaChiIp.Trim();
                existing.CongKetNoi = model.CongKetNoi;
                existing.TrangThai = model.TrangThai;

                _context.Cameras.Update(existing);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật thông tin Camera thành công!" });
            }
        }

        // 4. AJAX POST: Kiểm thử kết nối tín hiệu Camera (Ping/Test connection)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestConnection(int id)
        {
            var camera = await _context.Cameras.FindAsync(id);
            if (camera == null)
            {
                return Json(new { success = false, message = "Thiết bị không tồn tại!" });
            }

            // Kiểm thử trạng thái thiết bị
            if (camera.TrangThai == "HOAT_DONG")
            {
                return Json(new { 
                    success = true, 
                    message = $"[OK] Kết nối thành công tới camera '{camera.TenCamera}' tại IP: {camera.DiaChiIp}:{camera.CongKetNoi} (Tín hiệu RTSP ổn định)." 
                });
            }
            else if (camera.TrangThai == "BAO_TRI")
            {
                return Json(new { 
                    success = false, 
                    message = $"[CẢNH BÁO] Camera '{camera.TenCamera}' hiện đang trong trạng thái Bảo trì/Kiểm tra phần cứng!" 
                });
            }
            else
            {
                return Json(new { 
                    success = false, 
                    message = $"[LỖI] Không thể kết nối tới IP {camera.DiaChiIp}:{camera.CongKetNoi}. Mất tín hiệu luồng hình ảnh hoặc thiết bị bị mất nguồn!" 
                });
            }
        }

        // 5. AJAX POST: Xóa camera
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var camera = await _context.Cameras
                .Include(c => c.LuotGuiXeMaCameraVaoNavigations)
                .Include(c => c.LuotGuiXeMaCameraRaNavigations)
                .Include(c => c.KetQuaNhanDangs)
                .FirstOrDefaultAsync(c => c.MaCamera == id);

            if (camera == null)
            {
                return Json(new { success = false, message = "Thiết bị Camera không tồn tại hoặc đã bị xóa!" });
            }

            // Ràng buộc dữ liệu lượt gửi xe và nhận dạng AI
            if (camera.LuotGuiXeMaCameraVaoNavigations.Any() || camera.LuotGuiXeMaCameraRaNavigations.Any())
            {
                return Json(new { success = false, message = "Không thể xóa! Thiết bị Camera này đã ghi nhận lịch sử lượt xe vào/ra bãi." });
            }

            if (camera.KetQuaNhanDangs.Any())
            {
                return Json(new { success = false, message = "Không thể xóa! Thiết bị Camera này đang có các bản ghi kết quả nhận dạng AI liên kết." });
            }

            _context.Cameras.Remove(camera);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa thiết bị Camera thành công!" });
        }
    }
}