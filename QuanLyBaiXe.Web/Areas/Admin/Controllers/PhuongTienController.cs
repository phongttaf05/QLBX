using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PhuongTienController : Controller
    {
        private readonly QuanLyBaiXeContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public PhuongTienController(QuanLyBaiXeContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        // 1. Trang danh sách phương tiện
        public async Task<IActionResult> Index()
        {
            var vehicles = await _context.PhuongTiens
                .Include(p => p.MaLoaiXeNavigation)
                .Include(p => p.CuDanPhuongTiens)
                    .ThenInclude(cp => cp.MaCuDanNavigation)
                .OrderByDescending(p => p.MaPhuongTien)
                .ToListAsync();

            ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
            ViewBag.DanhSachCuDan = await _context.CuDans
                .Include(c => c.MaCanHoNavigation)
                .Where(c => c.TrangThai == "DANG_O")
                .OrderBy(c => c.HoTen)
                .ToListAsync();

            return View(vehicles);
        }

        // 2. AJAX GET: Lấy thông tin chi tiết phương tiện & cư dân liên kết
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var vehicle = await _context.PhuongTiens
                .Include(p => p.CuDanPhuongTiens)
                .FirstOrDefaultAsync(p => p.MaPhuongTien == id);

            if (vehicle == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin phương tiện!" });
            }

            var cuDanList = vehicle.CuDanPhuongTiens.Select(cp => new
            {
                maCuDan = cp.MaCuDan,
                moiQuanHe = cp.MoiQuanHe
            }).ToList();

            return Json(new
            {
                success = true,
                data = new
                {
                    maPhuongTien = vehicle.MaPhuongTien,
                    maLoaiXe = vehicle.MaLoaiXe,
                    bienSo = vehicle.BienSo,
                    hangXe = vehicle.HangXe,
                    mauXe = vehicle.MauXe,
                    anhPhuongTien = vehicle.AnhPhuongTien,
                    trangThai = vehicle.TrangThai,
                    danhSachCuDan = cuDanList
                }
            });
        }

        // 3. AJAX POST (FormData): Thêm mới / Cập nhật xe & Quan hệ cư dân
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromForm] PhuongTienViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Chuẩn hóa biển số xe (In hoa, loại bỏ khoảng trắng thừa)
            string normalizedBienSo = model.BienSo.Trim().ToUpper().Replace(" ", "");

            // Kiểm tra trùng biển số xe
            bool isExistBienSo = await _context.PhuongTiens
                .AnyAsync(p => p.BienSo.ToUpper() == normalizedBienSo && p.MaPhuongTien != model.MaPhuongTien);

            if (isExistBienSo)
            {
                return Json(new { success = false, message = $"Biển số xe '{normalizedBienSo}' đã đăng ký trong hệ thống!" });
            }

            // Xử lý upload ảnh phương tiện
            string? imagePath = model.AnhPhuongTien;
            if (model.FileAnhPhuongTien != null && model.FileAnhPhuongTien.Length > 0)
            {
                string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "vehicles");
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                string uniqueFileName = $"vehicle_{Guid.NewGuid()}{Path.GetExtension(model.FileAnhPhuongTien.FileName)}";
                string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await model.FileAnhPhuongTien.CopyToAsync(fileStream);
                }

                imagePath = $"/uploads/vehicles/{uniqueFileName}";
            }

            // Giải mã danh sách cư dân liên kết từ JSON
            List<CuDanLienKetItem> residentLinks = new();
            if (!string.IsNullOrWhiteSpace(model.JsonCuDanLienKet))
            {
                try
                {
                    residentLinks = JsonSerializer.Deserialize<List<CuDanLienKetItem>>(model.JsonCuDanLienKet) ?? new();
                }
                catch { }
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                PhuongTien vehicle;
                if (model.MaPhuongTien == 0)
                {
                    // THÊM MỚI PHƯƠNG TIỆN
                    vehicle = new PhuongTien
                    {
                        MaLoaiXe = model.MaLoaiXe,
                        BienSo = normalizedBienSo,
                        HangXe = model.HangXe?.Trim(),
                        MauXe = model.MauXe?.Trim(),
                        AnhPhuongTien = imagePath,
                        TrangThai = model.TrangThai
                    };
                    _context.PhuongTiens.Add(vehicle);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    // CẬP NHẬT PHƯƠNG TIỆN
                    vehicle = await _context.PhuongTiens.FindAsync(model.MaPhuongTien);
                    if (vehicle == null)
                    {
                        return Json(new { success = false, message = "Không tìm thấy dữ liệu xe cần cập nhật!" });
                    }

                    vehicle.MaLoaiXe = model.MaLoaiXe;
                    vehicle.BienSo = normalizedBienSo;
                    vehicle.HangXe = model.HangXe?.Trim();
                    vehicle.MauXe = model.MauXe?.Trim();
                    vehicle.AnhPhuongTien = imagePath;
                    vehicle.TrangThai = model.TrangThai;

                    _context.PhuongTiens.Update(vehicle);
                    await _context.SaveChangesAsync();

                    // Xóa liên kết cư dân cũ để cập nhật lại
                    var oldLinks = await _context.CuDanPhuongTiens
                        .Where(cp => cp.MaPhuongTien == vehicle.MaPhuongTien)
                        .ToListAsync();
                    _context.CuDanPhuongTiens.RemoveRange(oldLinks);
                    await _context.SaveChangesAsync();
                }

                // LƯU CÁC LIÊN KẾT CƯ DÂN - PHƯƠNG TIỆN MỚI
                foreach (var link in residentLinks.Where(l => l.MaCuDan > 0))
                {
                    _context.CuDanPhuongTiens.Add(new CuDanPhuongTien
                    {
                        MaCuDan = link.MaCuDan,
                        MaPhuongTien = vehicle.MaPhuongTien,
                        MoiQuanHe = link.MoiQuanHe,
                        NgayDangKy = DateTime.Now
                    });
                }
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return Json(new { success = true, message = "Lưu thông tin phương tiện và quan hệ cư dân thành công!" });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Json(new { success = false, message = "Lỗi hệ thống: " + ex.Message });
            }
        }

        // 4. AJAX POST: Xóa phương tiện
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var vehicle = await _context.PhuongTiens
                .Include(p => p.TheXeThangs)
                .Include(p => p.LuotGuiXes)
                .Include(p => p.CuDanPhuongTiens)
                .FirstOrDefaultAsync(p => p.MaPhuongTien == id);

            if (vehicle == null)
            {
                return Json(new { success = false, message = "Phương tiện không tồn tại hoặc đã bị xóa!" });
            }

            // Ràng buộc 1: Xe đang đăng ký vé tháng
            if (vehicle.TheXeThangs.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Phương tiện đang có {vehicle.TheXeThangs.Count} thẻ vé tháng đăng ký." });
            }

            // Ràng buộc 2: Xe đang phát sinh lịch sử lượt gửi
            if (vehicle.LuotGuiXes.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Phương tiện đang lưu {vehicle.LuotGuiXes.Count} lịch sử lượt gửi xe trong bãi." });
            }

            // Xóa các bản ghi liên kết cư dân trước
            if (vehicle.CuDanPhuongTiens.Any())
            {
                _context.CuDanPhuongTiens.RemoveRange(vehicle.CuDanPhuongTiens);
            }

            _context.PhuongTiens.Remove(vehicle);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa phương tiện thành công!" });
        }
    }
}