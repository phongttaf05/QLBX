using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBaiXe.Web.Services;

namespace QuanLyBaiXe.Web.Areas.BaoVe.Controllers
{
    [Area("BaoVe")]
    [Authorize(Roles = "BaoVe,Admin")]
    public class LuotGuiXeController : BaoVeBaseController
    {
        private readonly IParkingGateService _gateService;

        public LuotGuiXeController(IParkingGateService gateService)
        {
            _gateService = gateService;
        }

        // Danh sách xe đang trong bãi
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var list = await _gateService.GetVehiclesInParkingAsync();
            return View(list);
        }

        // Tra cứu lịch sử xe vào/ra
        [HttpGet]
        public async Task<IActionResult> LichSu(string? bienSo, int? maLuot, DateTime? tuNgay, DateTime? denNgay)
        {
            ViewBag.BienSo = bienSo;
            ViewBag.MaLuot = maLuot;
            ViewBag.TuNgay = tuNgay?.ToString("yyyy-MM-dd");
            ViewBag.DenNgay = denNgay?.ToString("yyyy-MM-dd");

            var list = await _gateService.SearchParkingHistoryAsync(bienSo, maLuot, tuNgay, denNgay);
            return View(list);
        }

        // Xem chi tiết một lượt gửi
        [HttpGet]
        public async Task<IActionResult> ChiTiet(int id)
        {
            var detail = await _gateService.GetLuotGuiDetailAsync(id);
            if (detail == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin lượt gửi xe này.";
                return RedirectToAction(nameof(Index));
            }

            return View(detail);
        }
    }
}
