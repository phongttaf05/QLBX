using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class NguoiDungController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public NguoiDungController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách chính
        public async Task<IActionResult> Index()
        {
            var users = await _context.NguoiDungs
                .Include(u => u.MaQuyenNavigation)
                .Include(u => u.MaCuDanNavigation)
                .OrderByDescending(u => u.NgayTao)
                .ToListAsync();

            ViewBag.DanhSachQuyen = await _context.PhanQuyens.ToListAsync();
            ViewBag.DanhSachCuDan = await _context.CuDans.ToListAsync();

            return View(users);
        }

        // 2. AJAX GET: Lấy thông tin tài khoản để đưa vào Modal Sửa
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user == null)
            {
                return Json(new { success = false, message = "Không tìm thấy người dùng!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maNguoiDung = user.MaNguoiDung,
                    tenDangNhap = user.TenDangNhap,
                    hoTen = user.HoTen,
                    email = user.Email,
                    soDienThoai = user.SoDienThoai,
                    maQuyen = user.MaQuyen,
                    maCuDan = user.MaCuDan,
                    trangThai = user.TrangThai
                }
            });
        }

        // 3. AJAX POST: Thêm mới hoặc Cập nhật tài khoản
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] NguoiDungViewModel model)
        {
            if (model.MaNguoiDung == 0 && string.IsNullOrWhiteSpace(model.MatKhau))
            {
                return Json(new { success = false, message = "Vui lòng nhập mật khẩu cho tài khoản mới!" });
            }

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            // Kiểm tra trùng tên đăng nhập
            bool isExist = await _context.NguoiDungs
                .AnyAsync(u => u.TenDangNhap.ToLower() == model.TenDangNhap.Trim().ToLower() && u.MaNguoiDung != model.MaNguoiDung);

            if (isExist)
            {
                return Json(new { success = false, message = "Tên đăng nhập này đã được sử dụng!" });
            }

            if (model.MaNguoiDung == 0)
            {
                // THÊM MỚI
                var newUser = new NguoiDung
                {
                    TenDangNhap = model.TenDangNhap.Trim(),
                    MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.MatKhau),
                    HoTen = model.HoTen.Trim(),
                    Email = model.Email?.Trim(),
                    SoDienThoai = model.SoDienThoai?.Trim(),
                    MaQuyen = model.MaQuyen,
                    MaCuDan = model.MaCuDan > 0 ? model.MaCuDan : null,
                    TrangThai = model.TrangThai,
                    NgayTao = DateTime.Now
                };

                _context.NguoiDungs.Add(newUser);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới tài khoản thành công!" });
            }
            else
            {
                // CẬP NHẬT
                var existingUser = await _context.NguoiDungs.FindAsync(model.MaNguoiDung);
                if (existingUser == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy tài khoản cần cập nhật!" });
                }

                existingUser.HoTen = model.HoTen.Trim();
                existingUser.Email = model.Email?.Trim();
                existingUser.SoDienThoai = model.SoDienThoai?.Trim();
                existingUser.MaQuyen = model.MaQuyen;
                existingUser.MaCuDan = model.MaCuDan > 0 ? model.MaCuDan : null;
                existingUser.TrangThai = model.TrangThai;

                _context.NguoiDungs.Update(existingUser);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật tài khoản thành công!" });
            }
        }

        // 4. AJAX POST: Đổi trạng thái (Khóa / Mở khóa)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var user = await _context.NguoiDungs.FindAsync(id);
            if (user == null)
            {
                return Json(new { success = false, message = "Tài khoản không tồn tại!" });
            }

            user.TrangThai = user.TrangThai == "HOAT_DONG" ? "TAM_KHOA" : "HOAT_DONG";
            _context.NguoiDungs.Update(user);
            await _context.SaveChangesAsync();

            return Json(new { 
                success = true, 
                message = user.TrangThai == "HOAT_DONG" ? "Đã kích hoạt tài khoản!" : "Đã khóa tài khoản!",
                newStatus = user.TrangThai 
            });
        }

        // 5. AJAX POST: Đặt lại mật khẩu (Reset Password)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return Json(new { success = false, message = "Mật khẩu mới không hợp lệ (tối thiểu 6 ký tự)!" });
            }

            var user = await _context.NguoiDungs.FindAsync(model.MaNguoiDung);
            if (user == null)
            {
                return Json(new { success = false, message = "Không tìm thấy tài khoản!" });
            }

            user.MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.MatKhauMoi);
            _context.NguoiDungs.Update(user);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đặt lại mật khẩu thành công!" });
        }
    }
}