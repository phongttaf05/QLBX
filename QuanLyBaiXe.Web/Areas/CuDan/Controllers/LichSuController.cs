using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBaiXe.Web.Services;

namespace QuanLyBaiXe.Web.Areas.CuDan.Controllers
{
    [Area("CuDan")]
    [Authorize(Roles = "CuDan")]
    public class LichSuController : CuDanBaseController
    {
        private readonly ICuDanPortalService _cudanService;

        public LichSuController(ICuDanPortalService cudanService)
        {
            _cudanService = cudanService;
        }

        // Trang lịch sử gửi xe
        [HttpGet]
        public async Task<IActionResult> Index(string? bienSo, DateTime? tuNgay, DateTime? denNgay)
        {
            int maCuDan = CurrentCuDanId;
            if (maCuDan == 0)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn chưa được liên kết với hồ sơ Cư dân.";
                return View(new List<ViewModels.CuDan.LuotGuiXeCuDanViewModel>());
            }

            ViewBag.BienSo = bienSo;
            ViewBag.TuNgay = tuNgay?.ToString("yyyy-MM-dd");
            ViewBag.DenNgay = denNgay?.ToString("yyyy-MM-dd");

            var list = await _cudanService.GetLichSuGuiXeAsync(maCuDan, bienSo, tuNgay, denNgay);
            return View(list);
        }

        // Trang lịch sử thanh toán
        [HttpGet]
        public async Task<IActionResult> ThanhToan()
        {
            int maCuDan = CurrentCuDanId;
            if (maCuDan == 0)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn chưa được liên kết với hồ sơ Cư dân.";
                return View(new List<ViewModels.CuDan.ThanhToanCuDanViewModel>());
            }

            var list = await _cudanService.GetLichSuThanhToanAsync(maCuDan);
            return View(list);
        }
    }
}
