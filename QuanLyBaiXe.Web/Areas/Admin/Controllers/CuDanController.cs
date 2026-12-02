using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CuDanController : Controller
    {
        private readonly QuanLyBaiXeContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public CuDanController(QuanLyBaiXeContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        // 1. Trang danh sách cư dân
        public async Task<IActionResult> Index()
        {
            var residents = await _context.CuDans
                .Include(c => c.MaCanHoNavigation)
                .OrderBy(c => c.MaCanHoNavigation != null ? c.MaCanHoNavigation.SoCanHo : "")
                .ThenByDescending(c => c.LaChuHo)
                .ThenBy(c => c.HoTen)
                .ToListAsync();

            ViewBag.DanhSachCanHo = await _context.CanHos
                .OrderBy(c => c.ToaNha)
                .ThenBy(c => c.SoCanHo)
                .ToListAsync();

            return View(residents);
        }

        // 2. AJAX GET: Lấy thông tin 1 cư dân
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var resident = await _context.CuDans.FindAsync(id);
            if (resident == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin cư dân!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maCuDan = resident.MaCuDan,
                    maCanHo = resident.MaCanHo,
                    hoTen = resident.HoTen,
                    SoCccd = resident.SoCccd,
                    soDienThoai = resident.SoDienThoai,
                    email = resident.Email,
                    duongDanKhuonMat = resident.DuongDanKhuonMat,
                    laChuHo = resident.LaChuHo ?? false,
                    trangThai = resident.TrangThai
                }
            });
        }

        // 3. AJAX POST (FormData): Thêm mới hoặc Cập nhật cư dân kèm upload ảnh
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromForm] CuDanViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Kiểm tra trùng CCCD (nếu có nhập)
            if (!string.IsNullOrWhiteSpace(model.SoCccd))
            {
                bool isExistCCCD = await _context.CuDans
                    .AnyAsync(c => c.SoCccd != null && c.SoCccd.Trim() == model.SoCccd.Trim() && c.MaCuDan != model.MaCuDan);

                if (isExistCCCD)
                {
                    return Json(new { success = false, message = $"Số CCCD {model.SoCccd} đã tồn tại trên hệ thống!" });
                }
            }

            // Xử lý upload ảnh khuôn mặt (nếu có chọn file mới)
            string? imagePath = model.DuongDanKhuonMat;
            if (model.FileAnhKhuonMat != null && model.FileAnhKhuonMat.Length > 0)
            {
                string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "faces");
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                string uniqueFileName = $"face_{Guid.NewGuid()}{Path.GetExtension(model.FileAnhKhuonMat.FileName)}";
                string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await model.FileAnhKhuonMat.CopyToAsync(fileStream);
                }

                imagePath = $"/uploads/faces/{uniqueFileName}";
            }

            if (model.MaCuDan == 0)
            {
                // Thêm mới
                var newResident = new QuanLyBaiXe.Web.Models.CuDan()
                {
                    MaCanHo = model.MaCanHo,
                    HoTen = model.HoTen.Trim(),
                    SoCccd = model.SoCccd?.Trim(),
                    SoDienThoai = model.SoDienThoai?.Trim(),
                    Email = model.Email?.Trim(),
                    DuongDanKhuonMat = imagePath,
                    LaChuHo = model.LaChuHo,
                    TrangThai = model.TrangThai
                };

                _context.CuDans.Add(newResident);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới cư dân thành công!" });
            }
            else
            {
                // Cập nhật
                var existing = await _context.CuDans.FindAsync(model.MaCuDan);
                if (existing == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy dữ liệu cư dân cần cập nhật!" });
                }

                existing.MaCanHo = model.MaCanHo;
                existing.HoTen = model.HoTen.Trim();
                existing.SoCccd = model.SoCccd?.Trim();
                existing.SoDienThoai = model.SoDienThoai?.Trim();
                existing.Email = model.Email?.Trim();
                existing.DuongDanKhuonMat = imagePath;
                existing.LaChuHo = model.LaChuHo;
                existing.TrangThai = model.TrangThai;

                _context.CuDans.Update(existing);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật thông tin cư dân thành công!" });
            }
        }

        // 4. AJAX POST: Xóa cư dân
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var resident = await _context.CuDans
                .Include(c => c.NguoiDungs)
                .Include(c => c.CuDanPhuongTiens)
                .FirstOrDefaultAsync(c => c.MaCuDan == id);

            if (resident == null)
            {
                return Json(new { success = false, message = "Cư dân không tồn tại hoặc đã bị xóa!" });
            }

            // Ràng buộc 1: Tài khoản đăng nhập hệ thống đang gán với cư dân
            if (resident.NguoiDungs.Any())
            {
                return Json(new { success = false, message = "Không thể xóa! Cư dân đang có tài khoản người dùng liên kết trong hệ thống." });
            }

            // Ràng buộc 2: Phương tiện xe đang liên kết
            if (resident.CuDanPhuongTiens.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Cư dân đang liên kết với {resident.CuDanPhuongTiens.Count} phương tiện gửi xe." });
            }

            _context.CuDans.Remove(resident);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa cư dân thành công!" });
        }
    }
}