using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CanHoController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public CanHoController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách căn hộ
        public async Task<IActionResult> Index()
        {
            var apartments = await _context.CanHos
                .Include(c => c.CuDans)
                .OrderBy(c => c.ToaNha)
                .ThenBy(c => c.Tang)
                .ThenBy(c => c.SoCanHo)
                .ToListAsync();

            // Lấy danh sách tòa nhà duy nhất phục vụ bộ lọc
            ViewBag.DanhSachToaNha = apartments
                .Select(c => c.ToaNha)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .ToList();

            return View(apartments);
        }

        // 2. AJAX GET: Lấy thông tin 1 căn hộ
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var apartment = await _context.CanHos.FindAsync(id);
            if (apartment == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin căn hộ!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maCanHo = apartment.MaCanHo,
                    soCanHo = apartment.SoCanHo,
                    toaNha = apartment.ToaNha,
                    tang = apartment.Tang,
                    tenChuHo = apartment.TenChuHo,
                    soDienThoai = apartment.SoDienThoai
                }
            });
        }

        // 3. AJAX POST: Thêm mới hoặc Cập nhật căn hộ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] CanHoViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Kiểm tra trùng Số căn hộ trong cùng 1 Tòa nhà
            bool isExist = await _context.CanHos
                .AnyAsync(c => c.SoCanHo.ToLower() == model.SoCanHo.Trim().ToLower() 
                            && c.ToaNha.ToLower() == model.ToaNha.Trim().ToLower() 
                            && c.MaCanHo != model.MaCanHo);

            if (isExist)
            {
                return Json(new { success = false, message = $"Căn hộ {model.SoCanHo} tại {model.ToaNha} đã tồn tại!" });
            }

            if (model.MaCanHo == 0)
            {
                // Thêm mới
                var newApartment = new CanHo
                {
                    SoCanHo = model.SoCanHo.Trim(),
                    ToaNha = model.ToaNha.Trim(),
                    Tang = model.Tang,
                    TenChuHo = model.TenChuHo.Trim(),
                    SoDienThoai = model.SoDienThoai?.Trim()
                };

                _context.CanHos.Add(newApartment);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới căn hộ thành công!" });
            }
            else
            {
                // Cập nhật
                var existing = await _context.CanHos.FindAsync(model.MaCanHo);
                if (existing == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy căn hộ cần cập nhật!" });
                }

                existing.SoCanHo = model.SoCanHo.Trim();
                existing.ToaNha = model.ToaNha.Trim();
                existing.Tang = model.Tang;
                existing.TenChuHo = model.TenChuHo.Trim();
                existing.SoDienThoai = model.SoDienThoai?.Trim();

                _context.CanHos.Update(existing);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật thông tin căn hộ thành công!" });
            }
        }

        // 4. AJAX POST: Xóa căn hộ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var apartment = await _context.CanHos
                .Include(c => c.CuDans)
                .Include(c => c.TheXeThangs)
                .FirstOrDefaultAsync(c => c.MaCanHo == id);

            if (apartment == null)
            {
                return Json(new { success = false, message = "Căn hộ không tồn tại hoặc đã bị xóa!" });
            }

            // Kiểm tra ràng buộc dữ liệu: Căn hộ còn Cư dân hoặc Vé tháng đăng ký
            if (apartment.CuDans.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Căn hộ đang có {apartment.CuDans.Count} cư dân liên kết." });
            }

            if (apartment.TheXeThangs.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Căn hộ đang có {apartment.TheXeThangs.Count} vé tháng đang đăng ký." });
            }

            _context.CanHos.Remove(apartment);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa căn hộ thành công!" });
        }
    }
}