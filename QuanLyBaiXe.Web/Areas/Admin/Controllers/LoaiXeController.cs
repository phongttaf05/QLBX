using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class LoaiXeController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public LoaiXeController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách loại xe
        public async Task<IActionResult> Index()
        {
            var vehicleTypes = await _context.LoaiXes
                .Include(l => l.PhuongTiens)
                .OrderBy(l => l.MaLoaiXe)
                .ToListAsync();

            return View(vehicleTypes);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CapNhatSucChuaOTo(int? soChoToiDa)
        {
            if (!ModelState.IsValid || soChoToiDa is null or < 0)
            {
                TempData["ErrorMessage"] = "Số chỗ ô tô phải là số nguyên từ 0 trở lên.";
                return RedirectToAction(nameof(Index));
            }

            var carType = await _context.LoaiXes.SingleOrDefaultAsync(type => type.NhomGiamSat == LoaiXe.NhomOTo);
            if (carType == null)
                return NotFound();

            carType.SoChoToiDa = soChoToiDa;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã cập nhật sức chứa tối đa {soChoToiDa} ô tô.";
            return RedirectToAction(nameof(Index));
        }

        // 2. AJAX GET: Lấy thông tin 1 loại xe
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _context.LoaiXes.FindAsync(id);
            if (item == null)
            {
                return Json(new { success = false, message = "Không tìm thấy dữ liệu loại xe!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maLoaiXe = item.MaLoaiXe,
                    tenLoaiXe = item.TenLoaiXe,
                    giaCoBan = item.GiaCoBan,
                    giaVeThang = item.GiaVeThang,
                    moTa = item.MoTa
                }
            });
        }

        // 3. AJAX POST: Thêm mới hoặc Cập nhật loại xe
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] LoaiXeViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Kiểm tra trùng tên loại xe
            bool isExist = await _context.LoaiXes
                .AnyAsync(l => l.TenLoaiXe.ToLower() == model.TenLoaiXe.Trim().ToLower() && l.MaLoaiXe != model.MaLoaiXe);

            if (isExist)
            {
                return Json(new { success = false, message = $"Loại xe '{model.TenLoaiXe}' đã tồn tại trong hệ thống!" });
            }

            if (model.MaLoaiXe == 0)
            {
                // Thêm mới
                var newItem = new LoaiXe
                {
                    TenLoaiXe = model.TenLoaiXe.Trim(),
                    GiaCoBan = model.GiaCoBan,
                    MoTa = model.MoTa?.Trim()
                };

                _context.LoaiXes.Add(newItem);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới loại xe thành công!" });
            }
            else
            {
                // Cập nhật
                var existing = await _context.LoaiXes.FindAsync(model.MaLoaiXe);
                if (existing == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy loại xe cần cập nhật!" });
                }

                existing.TenLoaiXe = model.TenLoaiXe.Trim();
                existing.GiaCoBan = model.GiaCoBan;
                existing.MoTa = model.MoTa?.Trim();

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật loại xe thành công!" });
            }
        }

        // 4. AJAX POST: Xóa loại xe
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.LoaiXes
                .Include(l => l.PhuongTiens)
                .Include(l => l.CauHinhGiaVeBuois)
                .Include(l => l.LuotGuiXes)
                .FirstOrDefaultAsync(l => l.MaLoaiXe == id);

            if (item == null)
            {
                return Json(new { success = false, message = "Loại xe không tồn tại hoặc đã bị xóa!" });
            }

            // Ràng buộc 1: Đã có phương tiện đăng ký theo loại xe này
            if (item.PhuongTiens.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Đã có {item.PhuongTiens.Count} phương tiện được đăng ký theo loại xe này." });
            }

            // Ràng buộc 2: Đã có cấu hình bảng giá vé lượt
            if (item.CauHinhGiaVeBuois.Any())
            {
                return Json(new { success = false, message = "Không thể xóa! Đã có cấu hình bảng giá vé áp dụng cho loại xe này." });
            }

            // Ràng buộc 3: Đã phát sinh lịch sử gửi xe
            if (item.LuotGuiXes.Any())
            {
                return Json(new { success = false, message = "Không thể xóa! Đã có lịch sử lượt gửi xe ghi nhận loại xe này." });
            }

            if (await _context.LanXes.AnyAsync(l => l.MaLoaiXe == id))
            {
                return Json(new { success = false, message = "Loại xe đang được sử dụng để phân làn." });
            }

            _context.LoaiXes.Remove(item);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa loại xe thành công!" });
        }
    }
}
