using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class TheXeThangController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public TheXeThangController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách vé tháng
        public async Task<IActionResult> Index()
        {
            var today = DateOnly.FromDateTime(DateTime.Now);

            var tickets = await _context.TheXeThangs.AsNoTracking()
                .Include(t => t.MaCanHoNavigation)
                .Include(t => t.MaPhuongTienNavigation)
                    .ThenInclude(p => p.MaLoaiXeNavigation)
                .OrderByDescending(t => t.NgayDangKy ?? t.NgayBatDau)
                .ThenByDescending(t => t.MaThe)
                .ToListAsync();

            ViewBag.DanhSachCanHo = await _context.CanHos
                .OrderBy(c => c.ToaNha)
                .ThenBy(c => c.SoCanHo)
                .ToListAsync();

            ViewBag.DanhSachPhuongTien = await _context.PhuongTiens
                .Include(p => p.MaLoaiXeNavigation)
                .Where(p => p.TrangThai == "HOAT_DONG")
                .OrderBy(p => p.BienSo)
                .ToListAsync();

            foreach (var ticket in tickets)
                ticket.TrangThai = MonthlyPassRules.StatusOn(ticket, today);

            return View(tickets);
        }

        // 2. AJAX GET: Lấy danh sách phương tiện theo Căn hộ (phục vụ chọn xe khi cấp vé)
        [HttpGet]
        public async Task<IActionResult> GetVehiclesByApartment(int maCanHo)
        {
            // Tìm các xe có liên kết với cư dân thuộc căn hộ này
            var vehicleIds = await _context.CuDanPhuongTiens
                .Include(cp => cp.MaCuDanNavigation)
                .Where(cp => cp.MaCuDanNavigation != null && cp.MaCuDanNavigation.MaCanHo == maCanHo)
                .Select(cp => cp.MaPhuongTien)
                .Distinct()
                .ToListAsync();

            var vehicles = await _context.PhuongTiens
                .Include(p => p.MaLoaiXeNavigation)
                .Where(p => vehicleIds.Contains(p.MaPhuongTien) && p.TrangThai == "HOAT_DONG")
                .OrderBy(p => p.BienSo)
                .Select(p => new
                {
                    maPhuongTien = p.MaPhuongTien,
                    bienSo = p.BienSo,
                    tenLoaiXe = p.MaLoaiXeNavigation != null ? p.MaLoaiXeNavigation.TenLoaiXe : "Khác",
                    giaVeThang = p.MaLoaiXeNavigation != null ? p.MaLoaiXeNavigation.GiaVeThang : null,
                    hangXe = p.HangXe ?? ""
                })
                .ToListAsync();

            return Json(new { success = true, data = vehicles });
        }

        // 3. AJAX GET: Lấy chi tiết 1 vé tháng
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var ticket = await _context.TheXeThangs
                .Include(t => t.MaCanHoNavigation)
                .Include(t => t.MaPhuongTienNavigation)
                .FirstOrDefaultAsync(t => t.MaThe == id);

            if (ticket == null)
            {
                return Json(new { success = false, message = "Không tìm thấy vé tháng!" });
            }

            return Json(new
            {
                success = true,
                data = new
                {
                    maThe = ticket.MaThe,
                    maCanHo = ticket.MaCanHo,
                    maPhuongTien = ticket.MaPhuongTien,
                    ngayDangKy = ticket.NgayDangKy?.ToString("yyyy-MM-dd"),
                    ngayBatDau = ticket.NgayBatDau?.ToString("yyyy-MM-dd"),
                    ngayHetHan = ticket.NgayHetHan?.ToString("yyyy-MM-dd"),
                    vuotDinhMuc = ticket.VuotDinhMuc ?? false,
                    trangThai = MonthlyPassRules.StatusOn(ticket, DateOnly.FromDateTime(DateTime.Today)),
                    giaMoiThang = ticket.GiaMoiThang,
                    tongTienVe = ticket.TongTienVe,
                    ghiChu = ticket.GhiChu,
                    bienSo = ticket.MaPhuongTienNavigation?.BienSo,
                    soCanHo = ticket.MaCanHoNavigation?.SoCanHo
                }
            });
        }

        // 4. AJAX POST: Thêm mới hoặc Cập nhật vé tháng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] TheXeThangViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = string.Join("<br/>", errors) });
            }

            var start = DateOnly.FromDateTime(model.NgayBatDau);
            var end = DateOnly.FromDateTime(model.NgayHetHan);
            if (end < start || start.Year >= 9998)
                return Json(new { success = false, message = "Khoảng thời gian vé tháng không hợp lệ." });
            if (!MonthlyPassRules.IsEditableStatus(model.TrangThai))
                return Json(new { success = false, message = "Trạng thái vé không hợp lệ." });

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var ticket = model.MaThe == 0 ? new TheXeThang() : await _context.TheXeThangs.FindAsync(model.MaThe);
            if (ticket == null)
                return Json(new { success = false, message = "Không tìm thấy vé tháng." });
            if (ticket.TrangThai is "CHO_DUYET" or "TU_CHOI")
                return Json(new { success = false, message = "Xử lý yêu cầu cư dân trong mục Duyệt vé tháng." });

            var vehicle = await _context.PhuongTiens.Include(p => p.MaLoaiXeNavigation)
                .SingleOrDefaultAsync(p => p.MaPhuongTien == model.MaPhuongTien && p.TrangThai == "HOAT_DONG");
            if (model.TrangThai != "HUY" && (vehicle == null || !await _context.CuDanPhuongTiens.AnyAsync(cp =>
                cp.MaPhuongTien == model.MaPhuongTien && cp.MaCuDanNavigation!.MaCanHo == model.MaCanHo)))
                return Json(new { success = false, message = "Chọn phương tiện đang hoạt động và thuộc căn hộ này." });

            if (model.TrangThai != "HUY" && await MonthlyPassRules.OverlapsAsync(_context, model.MaPhuongTien, start, end, model.MaThe))
                return Json(new { success = false, message = "Phương tiện đã có kỳ vé trùng thời gian này." });

            bool changedPeriod = model.MaThe == 0 || ticket.MaPhuongTien != model.MaPhuongTien ||
                ticket.NgayBatDau != start || ticket.NgayHetHan != end;
            if (ticket.ThoiGianXuLy.HasValue && (changedPeriod || ticket.MaCanHo != model.MaCanHo))
                return Json(new { success = false, message = "Kỳ vé đã duyệt được lưu trong lịch sử. Tạo kỳ gia hạn để cấp thêm thời gian." });

            if (model.TrangThai != "HUY" && changedPeriod)
            {
                var savedRate = ticket.MaPhuongTien == model.MaPhuongTien ? ticket.GiaMoiThang : null;
                if ((savedRate ?? vehicle?.MaLoaiXeNavigation?.GiaVeThang) is not decimal rate)
                    return Json(new { success = false, message = "Loại xe này chưa được cấu hình giá vé tháng." });

                ticket.GiaMoiThang = rate;
                ticket.SoThangTinhPhi = MonthlyPassRules.BilledMonths(start, end);
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            ticket.MaCanHo = model.MaCanHo;
            ticket.MaPhuongTien = model.MaPhuongTien;
            if (model.MaThe == 0)
                ticket.NgayDangKy = today;
            ticket.NgayBatDau = start;
            ticket.NgayHetHan = end;
            ticket.VuotDinhMuc = model.VuotDinhMuc;
            ticket.TrangThai = model.TrangThai;
            ticket.TrangThai = MonthlyPassRules.StatusOn(ticket, today);
            ticket.GhiChu = model.GhiChu?.Trim();

            if (model.MaThe == 0)
                _context.TheXeThangs.Add(ticket);
            return await CommitChangeAsync(transaction, "Đã lưu vé tháng.", ticket.TongTienVe);
        }

        // 5. AJAX POST: Gia hạn vé tháng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GiaHan([FromBody] GiaHanVeViewModel model)
        {
            if (!ModelState.IsValid)
                return Json(new { success = false, message = "Số tháng hoặc ghi chú gia hạn không hợp lệ." });

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var previous = await _context.TheXeThangs
                .Include(t => t.MaPhuongTienNavigation).ThenInclude(p => p!.MaLoaiXeNavigation)
                .SingleOrDefaultAsync(t => t.MaThe == model.MaThe);

            if (previous?.TrangThai == null || !MonthlyPassRules.Approved.Contains(previous.TrangThai) ||
                previous.MaPhuongTienNavigation?.TrangThai != "HOAT_DONG")
                return Json(new { success = false, message = "Chỉ gia hạn vé đã duyệt của phương tiện đang hoạt động." });
            if (previous.MaPhuongTienNavigation.MaLoaiXeNavigation?.GiaVeThang is not decimal rate)
                return Json(new { success = false, message = "Loại xe này chưa được cấu hình giá vé tháng." });

            var today = DateOnly.FromDateTime(DateTime.Today);
            if (previous.NgayHetHan?.Year >= 9997)
                return Json(new { success = false, message = "Ngày hết hạn cũ nằm ngoài khoảng có thể gia hạn." });
            var start = MonthlyPassRules.RenewalStart(previous.NgayHetHan, today);
            var end = MonthlyPassRules.EndDate(start, model.SoThangGiaHan);
            if (await MonthlyPassRules.OverlapsAsync(_context, previous.MaPhuongTien, start, end))
                return Json(new { success = false, message = "Đã có kỳ vé hoặc yêu cầu gia hạn trùng thời gian." });

            var ticket = new TheXeThang
            {
                MaCanHo = previous.MaCanHo,
                MaPhuongTien = previous.MaPhuongTien,
                NgayDangKy = today,
                NgayBatDau = start,
                NgayHetHan = end,
                VuotDinhMuc = previous.VuotDinhMuc,
                TrangThai = start > today ? "CHUA_HIEU_LUC" : "DANG_HIEU_LUC",
                GiaMoiThang = rate,
                SoThangTinhPhi = model.SoThangGiaHan,
                GhiChu = $"Gia hạn từ vé #{previous.MaThe}. {model.GhiChuGiaHan}".Trim()
            };

            _context.TheXeThangs.Add(ticket);
            return await CommitChangeAsync(transaction, $"Đã tạo kỳ gia hạn đến {end:dd/MM/yyyy}.", ticket.TongTienVe);
        }

        // 6. AJAX POST: Đổi trạng thái vé (Tạm khóa / Kích hoạt / Hủy)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id, string newStatus)
        {
            var ticket = await _context.TheXeThangs.FindAsync(id);
            if (ticket?.MaCanHo == null || ticket.MaPhuongTien == null ||
                ticket.NgayBatDau == null || ticket.NgayHetHan == null)
                return Json(new { success = false, message = "Vé không tồn tại hoặc thiếu thông tin kỳ hạn." });

            return await Save(new TheXeThangViewModel
            {
                MaThe = id, MaCanHo = ticket.MaCanHo.Value, MaPhuongTien = ticket.MaPhuongTien.Value,
                NgayBatDau = ticket.NgayBatDau.Value.ToDateTime(TimeOnly.MinValue),
                NgayHetHan = ticket.NgayHetHan.Value.ToDateTime(TimeOnly.MinValue),
                VuotDinhMuc = ticket.VuotDinhMuc ?? false, TrangThai = newStatus, GhiChu = ticket.GhiChu
            });
        }

        private async Task<IActionResult> CommitChangeAsync(
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, string message, decimal? total)
        {
            try
            {
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return Json(new { success = true, message, tongTienVe = total });
            }
            catch (DbUpdateException)
            {
                return Json(new { success = false, message = "Không lưu được kỳ vé. Hãy tải lại danh sách và thử lại." });
            }
        }

        // 7. AJAX POST: Xóa vé tháng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var ticket = await _context.TheXeThangs
                .Include(t => t.LuotGuiXes)
                .FirstOrDefaultAsync(t => t.MaThe == id);

            if (ticket == null)
            {
                return Json(new { success = false, message = "Vé tháng không tồn tại hoặc đã bị xóa!" });
            }

            if (ticket.TrangThai is "CHO_DUYET" or "TU_CHOI" || ticket.ThoiGianXuLy.HasValue)
                return Json(new { success = false, message = "Yêu cầu của cư dân được lưu trong lịch sử duyệt vé tháng." });

            if (ticket.LuotGuiXes.Any())
            {
                return Json(new { success = false, message = $"Không thể xóa! Thẻ vé tháng đã có {ticket.LuotGuiXes.Count} lượt gửi xe liên kết." });
            }

            _context.TheXeThangs.Remove(ticket);
            try
            {
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Xóa vé tháng thành công!" });
            }
            catch (DbUpdateException)
            {
                return Json(new { success = false, message = "Vé vừa thay đổi hoặc đã được sử dụng. Vui lòng tải lại danh sách." });
            }
        }
    }
}