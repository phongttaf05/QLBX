using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels.CuDan;

namespace QuanLyBaiXe.Web.Areas.CuDan.Controllers
{
    [Area("CuDan")]
    [Authorize(Roles = "CuDan")]
    public class PhuongTienController : CuDanBaseController
    {
        private readonly ICuDanPortalService _cudanService;
        private readonly QuanLyBaiXeContext _context;
        private readonly IWebHostEnvironment _env;

        public PhuongTienController(
            ICuDanPortalService cudanService,
            QuanLyBaiXeContext context,
            IWebHostEnvironment env)
        {
            _cudanService = cudanService;
            _context = context;
            _env = env;
        }

        // Danh sách phương tiện của cư dân
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int maCuDan = CurrentCuDanId;
            if (maCuDan == 0)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn chưa được liên kết với hồ sơ Cư dân. Vui lòng liên hệ Ban Quản Lý.";
                return View(new List<PhuongTienCuDanViewModel>());
            }

            var list = await _cudanService.GetDanhSachPhuongTienAsync(maCuDan);
            return View(list);
        }

        // Đăng ký phương tiện mới
        [HttpGet]
        public async Task<IActionResult> DangKy()
        {
            ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
            return View(new DangKyPhuongTienViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DangKy(DangKyPhuongTienViewModel model)
        {
            int maCuDan = CurrentCuDanId;
            if (maCuDan == 0)
            {
                ModelState.AddModelError(string.Empty, "Tài khoản của bạn chưa được liên kết với hồ sơ Cư dân.");
                ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                return View(model);
            }

            string? imagePath = null;
            if (model.FileAnh != null && model.FileAnh.Length > 0)
            {
                string ext = Path.GetExtension(model.FileAnh.FileName).ToLower();
                var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp" };
                if (!allowedExts.Contains(ext))
                {
                    ModelState.AddModelError("FileAnh", "Chỉ chấp nhận file ảnh định dạng .jpg, .jpeg, .png, .webp");
                    ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                    return View(model);
                }

                if (model.FileAnh.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("FileAnh", "Dung lượng ảnh không được vượt quá 5MB.");
                    ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                    return View(model);
                }

                string uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "vehicles");
                if (!Directory.Exists(uploadFolder))
                {
                    Directory.CreateDirectory(uploadFolder);
                }

                string fileName = $"vehicle_{Guid.NewGuid():N}{ext}";
                string filePath = Path.Combine(uploadFolder, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.FileAnh.CopyToAsync(stream);
                }
                imagePath = $"/uploads/vehicles/{fileName}";
            }

            var result = await _cudanService.DangKyPhuongTienAsync(maCuDan, model, imagePath);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Message);
                ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        // Cập nhật phương tiện
        [HttpGet]
        public async Task<IActionResult> CapNhat(int id)
        {
            int maCuDan = CurrentCuDanId;
            var vm = await _cudanService.GetPhuongTienForEditAsync(maCuDan, id);
            if (vm == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phương tiện hoặc bạn không có quyền sửa.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CapNhat(CapNhatPhuongTienViewModel model)
        {
            int maCuDan = CurrentCuDanId;
            if (!ModelState.IsValid)
            {
                ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                return View(model);
            }

            string? newImagePath = null;
            if (model.FileAnhMoi != null && model.FileAnhMoi.Length > 0)
            {
                string ext = Path.GetExtension(model.FileAnhMoi.FileName).ToLower();
                var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp" };
                if (!allowedExts.Contains(ext))
                {
                    ModelState.AddModelError("FileAnhMoi", "Chỉ chấp nhận file ảnh .jpg, .jpeg, .png, .webp");
                    ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                    return View(model);
                }

                string uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "vehicles");
                if (!Directory.Exists(uploadFolder))
                {
                    Directory.CreateDirectory(uploadFolder);
                }

                string fileName = $"vehicle_{Guid.NewGuid():N}{ext}";
                string filePath = Path.Combine(uploadFolder, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.FileAnhMoi.CopyToAsync(stream);
                }
                newImagePath = $"/uploads/vehicles/{fileName}";
            }

            var result = await _cudanService.CapNhatPhuongTienAsync(maCuDan, model, newImagePath);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Message);
                ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
                return View(model);
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
