using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public AccountController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        #region Đăng nhập

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToUserRoleArea();
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
                return View(model);

            var user = await _context.NguoiDungs
                .Include(u => u.MaQuyenNavigation)
                .FirstOrDefaultAsync(u => u.TenDangNhap == model.TenDangNhap);

            if (user == null || string.IsNullOrEmpty(user.MatKhauMaHoa))
            {
                ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không chính xác.");
                return View(model);
            }

            // Kiểm tra trạng thái tài khoản
            if (user.TrangThai != "HOAT_DONG")
            {
                ModelState.AddModelError(string.Empty, "Tài khoản của bạn đã bị khóa hoặc chưa kích hoạt.");
                return View(model);
            }

            // Xác thực mật khẩu mã hóa BCrypt (bảo vệ chống lỗi Salt / hash không đúng định dạng)
            bool isPasswordValid = false;
            try
            {
                isPasswordValid = BCrypt.Net.BCrypt.Verify(model.MatKhau, user.MatKhauMaHoa);
            }
            catch (Exception)
            {
                // Fallback nếu chuỗi trong DB là plain-text chưa hash
                isPasswordValid = (model.MatKhau == user.MatKhauMaHoa);
            }

            if (!isPasswordValid)
            {
                ModelState.AddModelError(string.Empty, "Tên đăng nhập hoặc mật khẩu không chính xác.");
                return View(model);
            }

            string roleName = user.MaQuyenNavigation?.TenQuyen ?? "CuDan";

            // Khởi tạo Claims
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.MaNguoiDung.ToString()),
                new Claim(ClaimTypes.Name, user.HoTen ?? user.TenDangNhap ?? string.Empty),
                new Claim(ClaimTypes.Role, roleName),
                new Claim("TenDangNhap", user.TenDangNhap ?? string.Empty),
                new Claim("MaCuDan", user.MaCuDan?.ToString() ?? "")
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            // Ghi nhật ký hệ thống
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiDung = user.MaNguoiDung,
                HanhDong = "DANG_NHAP",
                MoTaChiTiet = $"Người dùng {user.TenDangNhap} đăng nhập thành công vào hệ thống.",
                ThoiGianTao = DateTime.Now
            });
            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToRolePage(roleName);
        }

        #endregion

        #region Đăng xuất

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(userIdStr, out int userId))
            {
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = userId,
                    HanhDong = "DANG_XUAT",
                    MoTaChiTiet = "Người dùng đăng xuất khỏi hệ thống.",
                    ThoiGianTao = DateTime.Now
                });
                await _context.SaveChangesAsync();
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        #endregion

        #region Đổi mật khẩu

        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int userId))
            {
                return RedirectToAction(nameof(Login));
            }

            var user = await _context.NguoiDungs.FindAsync(userId);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            // Kiểm tra mật khẩu hiện tại
            if (!BCrypt.Net.BCrypt.Verify(model.MatKhauHienTai, user.MatKhauMaHoa))
            {
                ModelState.AddModelError("MatKhauHienTai", "Mật khẩu hiện tại không đúng.");
                return View(model);
            }

            // Cập nhật mật khẩu mới mã hóa BCrypt
            user.MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.MatKhauMoi);

            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiDung = user.MaNguoiDung,
                HanhDong = "DOI_MAT_KHAU",
                MoTaChiTiet = "Người dùng thực hiện đổi mật khẩu tài khoản.",
                ThoiGianTao = DateTime.Now
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đổi mật khẩu thành công. Vui lòng đăng nhập lại!";
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        #endregion

        #region Access Denied

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        #endregion

        #region Helper Methods

        private IActionResult RedirectToUserRoleArea()
        {
            var role = User.FindFirstValue(ClaimTypes.Role);
            return RedirectToRolePage(role);
        }

        private IActionResult RedirectToRolePage(string? role)
        {
            return role switch
            {
                "Admin" => RedirectToAction("Index", "Dashboard", new { area = "Admin" }),
                "BaoVe" => RedirectToAction("Index", "GiamSat", new { area = "BaoVe" }),
                "CuDan" => RedirectToAction("Index", "Profile", new { area = "CuDan" }),
                _ => RedirectToAction("Login", "Account")
            };
        }

        #endregion
    }
}