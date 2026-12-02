using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PhanQuyenController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public PhanQuyenController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // Trang danh sách duy nhất
        public async Task<IActionResult> Index()
        {
            var roles = await _context.PhanQuyens
                .OrderBy(r => r.MaQuyen)
                .ToListAsync();

            return View(roles);
        }

        // AJAX GET: Lấy thông tin 1 vai trò để đưa vào Modal Sửa
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var role = await _context.PhanQuyens.FindAsync(id);
            if (role == null)
            {
                return Json(new { success = false, message = "Không tìm thấy vai trò!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maQuyen = role.MaQuyen,
                    tenQuyen = role.TenQuyen,
                    moTa = role.MoTa
                }
            });
        }

        // AJAX POST: Thêm mới hoặc Cập nhật vai trò
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] PhanQuyenViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Kiểm tra trùng tên vai trò (trừ chính nó khi sửa)
            bool isExist = await _context.PhanQuyens
                .AnyAsync(r => r.TenQuyen.ToLower() == model.TenQuyen.Trim().ToLower() && r.MaQuyen != model.MaQuyen);

            if (isExist)
            {
                return Json(new { success = false, message = "Tên vai trò này đã tồn tại trên hệ thống!" });
            }

            if (model.MaQuyen == 0)
            {
                // Thêm mới
                var newRole = new PhanQuyen
                {
                    TenQuyen = model.TenQuyen.Trim(),
                    MoTa = model.MoTa?.Trim()
                };

                _context.PhanQuyens.Add(newRole);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới vai trò thành công!" });
            }
            else
            {
                // Cập nhật
                var existingRole = await _context.PhanQuyens.FindAsync(model.MaQuyen);
                if (existingRole == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy dữ liệu cần cập nhật!" });
                }

                existingRole.TenQuyen = model.TenQuyen.Trim();
                existingRole.MoTa = model.MoTa?.Trim();

                _context.PhanQuyens.Update(existingRole);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật thông tin vai trò thành công!" });
            }
        }

        // AJAX POST: Xóa vai trò (Có kiểm tra ràng buộc dữ liệu)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var role = await _context.PhanQuyens.FindAsync(id);
            if (role == null)
            {
                return Json(new { success = false, message = "Vai trò không tồn tại hoặc đã bị xóa!" });
            }

            // Kiểm tra xem vai trò có đang được gán cho người dùng nào không
            bool isUsed = await _context.NguoiDungs.AnyAsync(u => u.MaQuyen == id);
            if (isUsed)
            {
                return Json(new { success = false, message = "Không thể xóa! Vai trò này đang được gán cho tài khoản người dùng trong hệ thống." });
            }

            _context.PhanQuyens.Remove(role);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa vai trò thành công!" });
        }
    }
}