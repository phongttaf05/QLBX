using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels.CuDan;

namespace QuanLyBaiXe.Web.Areas.CuDan.Controllers
{
    [Area("CuDan")]
    [Authorize(Roles = "CuDan")]
    public class TheXeThangController : CuDanBaseController
    {
        private readonly ICuDanPortalService _cudanService;

        public TheXeThangController(ICuDanPortalService cudanService)
        {
            _cudanService = cudanService;
        }

        // Danh sách vé tháng
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int maCuDan = CurrentCuDanId;
            if (maCuDan == 0)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn chưa được liên kết với hồ sơ Cư dân.";
                return View(new List<TheXeThangCuDanViewModel>());
            }

            var list = await _cudanService.GetDanhSachTheXeThangAsync(maCuDan);
            return View(list);
        }

        // Đăng ký vé tháng mới
        [HttpGet]
        public async Task<IActionResult> DangKy()
        {
            int maCuDan = CurrentCuDanId;
            var availableVehicles = await _cudanService.GetPhuongTienDuocCapVeAsync(maCuDan);

            ViewBag.DanhSachPhuongTien = availableVehicles.Select(v => new SelectListItem
            {
                Value = v.MaPhuongTien.ToString(),
                Text = $"{v.BienSo} - {v.TenLoaiXe} · {v.GiaVeThang:N0} đ/tháng"
            }).ToList();

            var model = new DangKyTheXeThangViewModel
            {
                NgayBatDau = DateOnly.FromDateTime(DateTime.Now),
                SoThang = 1
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DangKy(DangKyTheXeThangViewModel model)
        {
            int maCuDan = CurrentCuDanId;
            if (!ModelState.IsValid)
            {
                var availableVehicles = await _cudanService.GetPhuongTienDuocCapVeAsync(maCuDan);
                ViewBag.DanhSachPhuongTien = availableVehicles.Select(v => new SelectListItem
                {
                    Value = v.MaPhuongTien.ToString(),
                    Text = $"{v.BienSo} - {v.TenLoaiXe} · {v.GiaVeThang:N0} đ/tháng"
                }).ToList();
                return View(model);
            }

            var result = await _cudanService.DangKyTheXeThangAsync(maCuDan, model);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Message);
                var availableVehicles = await _cudanService.GetPhuongTienDuocCapVeAsync(maCuDan);
                ViewBag.DanhSachPhuongTien = availableVehicles.Select(v => new SelectListItem
                {
                    Value = v.MaPhuongTien.ToString(),
                    Text = $"{v.BienSo} - {v.TenLoaiXe} · {v.GiaVeThang:N0} đ/tháng"
                }).ToList();
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        // Gia hạn vé tháng
        [HttpGet]
        public async Task<IActionResult> GiaHan(int id)
        {
            int maCuDan = CurrentCuDanId;
            var vm = await _cudanService.GetTheXeForGiaHanAsync(maCuDan, id);
            if (vm == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin vé tháng hoặc bạn không có quyền gia hạn vé này.";
                return RedirectToAction(nameof(Index));
            }

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GiaHan(GiaHanTheXeThangViewModel model)
        {
            int maCuDan = CurrentCuDanId;
            var ticket = await _cudanService.GetTheXeForGiaHanAsync(maCuDan, model.MaThe);
            if (ticket == null)
                return NotFound();

            model.BienSo = ticket.BienSo;
            model.TenLoaiXe = ticket.TenLoaiXe;
            model.NgayHetHanHienTai = ticket.NgayHetHanHienTai;
            model.GiaMoiThang = ticket.GiaMoiThang;
            if (!ModelState.IsValid)
                return View(model);

            var result = await _cudanService.GiaHanTheXeThangAsync(maCuDan, model);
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
