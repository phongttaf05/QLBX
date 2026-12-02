using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels.CuDan;

namespace QuanLyBaiXe.Web.Areas.CuDan.Controllers
{
    [Area("CuDan")]
    [Authorize(Roles = "CuDan")]
    public class ProfileController : CuDanBaseController
    {
        private readonly ICuDanPortalService _cudanService;

        public ProfileController(ICuDanPortalService cudanService)
        {
            _cudanService = cudanService;
        }

        // Trang tổng quan & hồ sơ cá nhân
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var hoSo = await _cudanService.GetHoSoAsync(CurrentUserId);
            if (hoSo == null)
            {
                return NotFound("Không tìm thấy thông tin hồ sơ tài khoản.");
            }

            return View(hoSo);
        }

        // Đổi mật khẩu
        [HttpGet]
        public IActionResult DoiMatKhau()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DoiMatKhau(DoiMatKhauCuDanViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = await _cudanService.DoiMatKhauAsync(CurrentUserId, model);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Message);
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
