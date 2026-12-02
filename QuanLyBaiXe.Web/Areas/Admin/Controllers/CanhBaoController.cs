using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,BaoVe")]
    public class CanhBaoController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public CanhBaoController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Danh sách & Lọc Cảnh báo An ninh
        public async Task<IActionResult> Index(CanhBaoFilterViewModel filter)
        {
            var query = _context.CanhBaos
                .Include(c => c.MaLuotGuiNavigation)
                .Include(c => c.MaNhanDangNavigation)
                .Include(c => c.MaNguoiDungXuLyNavigation)
                .AsQueryable();

            // Nếu người dùng đăng nhập có vai trò Bảo Vệ (không phải Admin), tự động ưu tiên lọc các cảnh báo phân công cho họ hoặc cảnh báo mới
            if (!User.IsInRole("Admin"))
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userIdClaim, out int currentUserId))
                {
                    // Lọc theo người được phân công hoặc cảnh báo chưa phân công
                    query = query.Where(c => c.MaNguoiDungXuLy == currentUserId || c.MaNguoiDungXuLy == null || c.TrangThai == "MOI");
                }
            }

            // Áp dụng các điều kiện lọc nâng cao
            if (!string.IsNullOrWhiteSpace(filter.LoaiCanhBao))
            {
                query = query.Where(c => c.LoaiCanhBao == filter.LoaiCanhBao);
            }

            if (!string.IsNullOrWhiteSpace(filter.MucDo))
            {
                query = query.Where(c => c.MucDo == filter.MucDo);
            }

            if (!string.IsNullOrWhiteSpace(filter.TrangThai))
            {
                query = query.Where(c => c.TrangThai == filter.TrangThai);
            }

            if (filter.MaNguoiDungXuLy.HasValue && filter.MaNguoiDungXuLy.Value > 0)
            {
                query = query.Where(c => c.MaNguoiDungXuLy == filter.MaNguoiDungXuLy.Value);
            }

            if (filter.TuNgay.HasValue)
            {
                query = query.Where(c => c.ThoiGianTao >= filter.TuNgay.Value.Date);
            }

            if (filter.DenNgay.HasValue)
            {
                var endDate = filter.DenNgay.Value.Date.AddDays(1);
                query = query.Where(c => c.ThoiGianTao < endDate);
            }

            var alertsList = await query
                .OrderByDescending(c => c.ThoiGianTao)
                .Take(300)
                .ToListAsync();

            // Thống kê KPI
            ViewBag.TongCanhBaoMoi = await _context.CanhBaos.CountAsync(c => c.TrangThai == "MOI");
            ViewBag.TongDangXuLy = await _context.CanhBaos.CountAsync(c => c.TrangThai == "DA_PHAN_CONG" || c.TrangThai == "DANG_XU_LY");
            ViewBag.TongMucDoCao = await _context.CanhBaos.CountAsync(c => c.MucDo == "CAO" && c.TrangThai != "DA_XU_LY" && c.TrangThai != "HUY_BO");

            // Danh sách người dùng để phân công (Chỉ lấy Admin và Bảo vệ, loại trừ Cư dân)
            ViewBag.DanhSachNguoiDung = await _context.NguoiDungs
                .Include(n => n.MaQuyenNavigation)
                .Where(n => n.TrangThai == "HOAT_DONG" && (n.MaQuyenNavigation!.TenQuyen == "Admin" || n.MaQuyenNavigation!.TenQuyen == "BaoVe"))
                .OrderBy(n => n.HoTen ?? n.TenDangNhap)
                .ToListAsync();

            ViewBag.Filter = filter;

            return View(alertsList);
        }

        // 2. AJAX GET: Lấy thông tin chi tiết cảnh báo
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var alert = await _context.CanhBaos
                .Include(c => c.MaLuotGuiNavigation)
                .Include(c => c.MaNhanDangNavigation)
                .Include(c => c.MaNguoiDungXuLyNavigation)
                .FirstOrDefaultAsync(c => c.MaCanhBao == id);

            if (alert == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin cảnh báo!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maCanhBao = alert.MaCanhBao,
                    maLuotGui = alert.MaLuotGui,
                    maNhanDang = alert.MaNhanDang,
                    maNguoiDungXuLy = alert.MaNguoiDungXuLy,
                    tenNguoiDungXuLy = alert.MaNguoiDungXuLyNavigation?.HoTen ?? alert.MaNguoiDungXuLyNavigation?.TenDangNhap,
                    loaiCanhBao = alert.LoaiCanhBao,
                    noiDung = alert.NoiDung,
                    mucDo = alert.MucDo,
                    trangThai = alert.TrangThai,
                    thoiGianTao = alert.ThoiGianTao?.ToString("dd/MM/yyyy HH:mm:ss"),
                    thoiGianXuLy = alert.ThoiGianXuLy?.ToString("dd/MM/yyyy HH:mm:ss"),
                    ketQuaXuLy = alert.KetQuaXuLy,

                    // Thông tin liên kết lượt gửi xe
                    bienSoVao = alert.MaLuotGuiNavigation?.BienSoVao,
                    bienSoRa = alert.MaLuotGuiNavigation?.BienSoRa,

                    // Thông tin AI Nhận dạng (nếu có)
                    loaiNhanDang = alert.MaNhanDangNavigation?.LoaiNhanDang,
                    giaTriNhanDang = alert.MaNhanDangNavigation?.GiaTriNhanDang,
                    duongDanAnh = alert.MaNhanDangNavigation?.DuongDanAnh
                }
            });
        }

        // 3. AJAX POST: Phân công người dùng xử lý cảnh báo
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PhanCong([FromBody] PhanCongCanhBaoViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            var alertItem = await _context.CanhBaos.FindAsync(model.MaCanhBao);
            if (alertItem == null)
            {
                return Json(new { success = false, message = "Cảnh báo không tồn tại!" });
            }

            alertItem.MaNguoiDungXuLy = model.MaNguoiDungXuLy;
            alertItem.TrangThai = "DA_PHAN_CONG";

            if (!string.IsNullOrWhiteSpace(model.GhiChuPhanCong))
            {
                string noteLog = $"[{DateTime.Now:dd/MM/yyyy HH:mm}] Phân công: {model.GhiChuPhanCong.Trim()}";
                alertItem.KetQuaXuLy = string.IsNullOrEmpty(alertItem.KetQuaXuLy) 
                    ? noteLog 
                    : $"{alertItem.KetQuaXuLy} | {noteLog}";
            }

            _context.CanhBaos.Update(alertItem);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Phân công người dùng xử lý cảnh báo thành công!" });
        }

        // 4. AJAX POST: Xử lý & Cập nhật kết quả sự cố
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XuLy([FromBody] XuLyCanhBaoViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            var alertItem = await _context.CanhBaos.FindAsync(model.MaCanhBao);
            if (alertItem == null)
            {
                return Json(new { success = false, message = "Không tìm thấy dữ liệu cảnh báo cần xử lý!" });
            }

            // Lấy ID người dùng hiện tại nếu chưa được gán
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(userIdClaim, out int currentUserId))
            {
                if (!alertItem.MaNguoiDungXuLy.HasValue || alertItem.MaNguoiDungXuLy == 0)
                {
                    alertItem.MaNguoiDungXuLy = currentUserId;
                }
            }

            alertItem.TrangThai = model.TrangThaiMoi;
            alertItem.ThoiGianXuLy = DateTime.Now;

            string resultLog = $"[{DateTime.Now:dd/MM/yyyy HH:mm}] [{model.TrangThaiMoi}]: {model.KetQuaXuLy.Trim()}";
            alertItem.KetQuaXuLy = string.IsNullOrEmpty(alertItem.KetQuaXuLy) 
                ? resultLog 
                : $"{alertItem.KetQuaXuLy} | {resultLog}";

            _context.CanhBaos.Update(alertItem);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Ghi nhận kết quả xử lý cảnh báo thành công!" });
        }

        // 5. AJAX POST: Xóa bản ghi cảnh báo
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var alertItem = await _context.CanhBaos.FindAsync(id);
            if (alertItem == null)
            {
                return Json(new { success = false, message = "Cảnh báo không tồn tại hoặc đã bị xóa!" });
            }

            _context.CanhBaos.Remove(alertItem);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Xóa cảnh báo an ninh thành công!" });
        }
    }
}