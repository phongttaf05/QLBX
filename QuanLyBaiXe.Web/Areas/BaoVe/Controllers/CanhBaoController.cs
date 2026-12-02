using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Areas.BaoVe.Controllers
{
    [Area("BaoVe")]
    [Authorize(Roles = "BaoVe,Admin")]
    public class CanhBaoController : BaoVeBaseController
    {
        private readonly IAlertService _alertService;

        public CanhBaoController(IAlertService alertService)
        {
            _alertService = alertService;
        }

        // Danh sách cảnh báo chưa xử lý
        [HttpGet]
        public async Task<IActionResult> Index(string? trangThai = null)
        {
            ViewBag.CurrentTrangThai = trangThai;
            var list = await _alertService.GetAllAlertsAsync(trangThai);
            return View(list);
        }

        // Form xử lý cảnh báo
        [HttpGet]
        public async Task<IActionResult> XuLy(int id)
        {
            var alerts = await _alertService.GetAllAlertsAsync();
            var alert = alerts.FirstOrDefault(a => a.MaCanhBao == id);
            if (alert == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy cảnh báo.";
                return RedirectToAction(nameof(Index));
            }

            var vm = new XuLyCanhBaoViewModel
            {
                MaCanhBao = alert.MaCanhBao,
                LoaiCanhBao = alert.LoaiCanhBao,
                NoiDung = alert.NoiDung,
                MucDo = alert.MucDo,
                ThoiGianTao = alert.ThoiGianTao,
                MaLuotGui = alert.MaLuotGui
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XuLy(XuLyCanhBaoViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            bool success = await _alertService.ResolveAlertAsync(
                model.MaCanhBao, CurrentUserId, model.KetQuaXuLy);

            if (!success)
            {
                TempData["ErrorMessage"] = "Lỗi trong quá trình cập nhật kết quả xử lý cảnh báo.";
                return View(model);
            }

            TempData["SuccessMessage"] = $"Đã xử lý và đóng cảnh báo #{model.MaCanhBao} thành công.";
            return RedirectToAction(nameof(Index));
        }
    }
}
