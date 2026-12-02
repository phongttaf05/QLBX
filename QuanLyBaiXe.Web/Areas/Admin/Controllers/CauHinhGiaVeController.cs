using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CauHinhGiaVeController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public CauHinhGiaVeController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách cấu hình giá vé
        public async Task<IActionResult> Index()
        {
            var pricingConfigs = await _context.CauHinhGiaVeBuois
                .Include(c => c.MaLoaiXeNavigation)
                .OrderBy(c => c.MaLoaiXe)
                .ThenBy(c => c.GioBatDau)
                .ToListAsync();

            ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();

            return View(pricingConfigs);
        }

        // 2. AJAX GET: Lấy thông tin 1 cấu hình giá
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var config = await _context.CauHinhGiaVeBuois.FindAsync(id);
            if (config == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin cấu hình giá!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maCauHinh = config.MaCauHinh,
                    maLoaiXe = config.MaLoaiXe,
                    tenKhungGio = config.TenKhungGio,
                    gioBatDau = config.GioBatDau?.ToString("HH:mm"),
                    gioKetThuc = config.GioKetThuc?.ToString("HH:mm"),
                    giaTien = config.GiaTien,
                    ngayApDung = config.NgayApDung?.ToString("yyyy-MM-dd"),
                    ngayKetThuc = config.NgayKetThuc?.ToString("yyyy-MM-dd"),
                    moTa = config.MoTa
                }
            });
        }

        // 3. AJAX POST: Thêm mới hoặc Cập nhật cấu hình giá
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] CauHinhGiaVeViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            if (!TimeOnly.TryParse(model.GioBatDau, out var timeBatDau))
            {
                return Json(new { success = false, message = "Giờ bắt đầu không đúng định dạng 24 giờ (HH:mm)!" });
            }

            if (!TimeOnly.TryParse(model.GioKetThuc, out var timeKetThuc))
            {
                return Json(new { success = false, message = "Giờ kết thúc không đúng định dạng 24 giờ (HH:mm)!" });
            }

            // Kiểm tra khung giờ: cho phép GioBatDau > GioKetThuc (vắt qua nửa đêm), chỉ chặn khi trùng giờ phút (0 phút)
            if (timeBatDau == timeKetThuc)
            {
                return Json(new { success = false, message = "Giờ bắt đầu và giờ kết thúc không được trùng nhau (khung giờ phải lớn hơn 0 phút)!" });
            }

            if (model.NgayKetThuc.HasValue && model.NgayKetThuc.Value < model.NgayApDung)
            {
                return Json(new { success = false, message = "Ngày kết thúc không được sớm hơn ngày bắt đầu áp dụng!" });
            }

            if (model.MaCauHinh == 0)
            {
                // Thêm mới
                var newConfig = new CauHinhGiaVeBuoi
                {
                    MaLoaiXe = model.MaLoaiXe,
                    TenKhungGio = model.TenKhungGio?.Trim(),
                    GioBatDau = timeBatDau,
                    GioKetThuc = timeKetThuc,
                    GiaTien = model.GiaTien,
                    NgayApDung = DateOnly.FromDateTime(model.NgayApDung),
                    NgayKetThuc = model.NgayKetThuc.HasValue
                                    ? DateOnly.FromDateTime(model.NgayKetThuc.Value)
                                    : null,
                    MoTa = model.MoTa?.Trim()
                };

                _context.CauHinhGiaVeBuois.Add(newConfig);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Thêm mới cấu hình giá vé thành công!" });
            }
            else
            {
                // Cập nhật
                var existing = await _context.CauHinhGiaVeBuois.FindAsync(model.MaCauHinh);
                if (existing == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy cấu hình giá cần cập nhật!" });
                }

                existing.MaLoaiXe = model.MaLoaiXe;
                existing.TenKhungGio = model.TenKhungGio?.Trim();
                existing.GioBatDau = timeBatDau;
                existing.GioKetThuc = timeKetThuc;
                existing.GiaTien = model.GiaTien;
                existing.NgayApDung = DateOnly.FromDateTime(model.NgayApDung);
                existing.NgayKetThuc = model.NgayKetThuc.HasValue
                                    ? DateOnly.FromDateTime(model.NgayKetThuc.Value)
                                    : null;
                existing.MoTa = model.MoTa?.Trim();

                _context.CauHinhGiaVeBuois.Update(existing);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Cập nhật cấu hình giá vé thành công!" });
            }
        }

        // 4. AJAX POST: Xóa cấu hình giá
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var config = await _context.CauHinhGiaVeBuois.FindAsync(id);
            if (config == null)
            {
                return Json(new { success = false, message = "Cấu hình giá không tồn tại hoặc đã bị xóa!" });
            }

            // Kiểm tra ràng buộc xem bảng giá này đã từng được áp dụng cho lượt gửi xe nào chưa
            bool isUsedInParkingLogs = await _context.LuotGuiXes
                .AnyAsync(l => l.MaCauHinhVao == id || l.MaCauHinhRa == id);

            if (isUsedInParkingLogs)
            {
                return Json(new { success = false, message = "Không thể xóa! Cấu hình giá này đã được ghi nhận trong lịch sử tính tiền lượt gửi xe." });
            }

            _context.CauHinhGiaVeBuois.Remove(config);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa cấu hình giá vé thành công!" });
        }
    }
}