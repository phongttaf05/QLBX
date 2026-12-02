using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.Services;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class YeuCauVeThangController(QuanLyBaiXeContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(bool daXuLy = false)
    {
        ViewBag.DaXuLy = daXuLy;
        var query = context.TheXeThangs.AsNoTracking()
            .Include(t => t.NguoiGuiYeuCau)
            .Include(t => t.MaCanHoNavigation)
            .Include(t => t.MaPhuongTienNavigation)
            .AsQueryable();
        query = daXuLy
            ? query.Where(t => t.ThoiGianXuLy != null).OrderByDescending(t => t.ThoiGianXuLy).ThenByDescending(t => t.MaThe)
            : query.Where(t => t.TrangThai == "CHO_DUYET").OrderByDescending(t => t.NgayDangKy).ThenByDescending(t => t.MaThe);
        return View(await query.ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(int id)
    {
        var ticket = await context.TheXeThangs.AsNoTracking()
            .Include(t => t.NguoiGuiYeuCau)
            .Include(t => t.NguoiXuLy)
            .Include(t => t.MaCanHoNavigation)
            .Include(t => t.MaPhuongTienNavigation).ThenInclude(p => p!.MaLoaiXeNavigation)
            .SingleOrDefaultAsync(t => t.MaThe == id && (t.TrangThai == "CHO_DUYET" || t.ThoiGianXuLy != null));
        return ticket == null ? NotFound() : View(ticket);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Duyet(int id) => ReviewAsync(id, approved: true, reason: null);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> TuChoi(int id, string? lyDo) => ReviewAsync(id, approved: false, reason: lyDo?.Trim());

    private async Task<IActionResult> ReviewAsync(int id, bool approved, string? reason)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int reviewer) || reviewer <= 0)
            return Forbid();
        if (!approved && (string.IsNullOrWhiteSpace(reason) || reason.Length > 500))
            return ReviewError(id, "Nhập lý do từ chối, tối đa 500 ký tự.");

        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var ticket = await context.TheXeThangs
                .Include(t => t.MaPhuongTienNavigation).ThenInclude(p => p!.MaLoaiXeNavigation)
                .SingleOrDefaultAsync(t => t.MaThe == id);
            if (ticket == null)
                return NotFound();
            if (ticket.TrangThai != "CHO_DUYET")
                return ReviewError(id, "Yêu cầu đã được xử lý. Hãy tải lại thông tin.");

            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var oldStart = ticket.NgayBatDau;
            var oldEnd = ticket.NgayHetHan;
            if (approved)
            {
                if (ticket.MaCanHo == null || ticket.MaPhuongTienNavigation?.TrangThai != "HOAT_DONG" ||
                    !await context.CuDanPhuongTiens.AnyAsync(link =>
                        link.MaPhuongTien == ticket.MaPhuongTien && link.MaCuDanNavigation!.MaCanHo == ticket.MaCanHo &&
                        (ticket.MaCuDanYeuCau == null || link.MaCuDan == ticket.MaCuDanYeuCau)))
                    return ReviewError(id, "Xác minh phương tiện đang hoạt động và cư dân còn liên kết với căn hộ.");

                var period = MonthlyPassRules.PeriodForApproval(ticket, today);
                if (period == null)
                    return ReviewError(id, "Yêu cầu thiếu thời hạn hợp lệ. Có thể từ chối để cư dân gửi lại.");

                var rate = ticket.GiaMoiThang ?? ticket.MaPhuongTienNavigation.MaLoaiXeNavigation?.GiaVeThang;
                if (rate is null or < 0)
                    return ReviewError(id, "Cấu hình giá vé tháng cho loại xe này trước khi duyệt yêu cầu.");

                if (await MonthlyPassRules.OverlapsAsync(context, ticket.MaPhuongTien, period.Value.Start, period.Value.End, ticket.MaThe))
                    return ReviewError(id, "Kỳ hiệu lực trùng với vé hoặc yêu cầu khác của phương tiện.");

                ticket.GiaMoiThang = rate;
                ticket.SoThangTinhPhi = period.Value.Months;
                ticket.NgayBatDau = period.Value.Start;
                ticket.NgayHetHan = period.Value.End;
                ticket.TrangThai = period.Value.Start > today ? "CHUA_HIEU_LUC" : "DANG_HIEU_LUC";
            }
            else
            {
                ticket.TrangThai = "TU_CHOI";
                ticket.LyDoTuChoi = reason;
            }

            ticket.MaNguoiDungXuLy = reviewer;
            ticket.ThoiGianXuLy = now;
            context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiDung = reviewer,
                ThoiGianTao = now,
                HanhDong = approved ? "DUYET_VE_THANG" : "TU_CHOI_VE_THANG",
                MoTaChiTiet = approved
                    ? $"Vé #{id}, đề nghị {oldStart:dd/MM/yyyy}–{oldEnd:dd/MM/yyyy}, duyệt {ticket.NgayBatDau:dd/MM/yyyy}–{ticket.NgayHetHan:dd/MM/yyyy}, phí {ticket.TongTienVe:N0} đ."
                    : $"Từ chối vé #{id}. {reason}"
            });

            await context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = approved ? "Đã duyệt yêu cầu vé tháng." : "Đã từ chối yêu cầu vé tháng.";
            return RedirectToAction(nameof(ChiTiet), new { id });
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException { Number: 1205 })
        {
            return ReviewError(id, "Không lưu được quyết định. Hãy tải lại yêu cầu và kiểm tra trạng thái.");
        }
    }

    private IActionResult ReviewError(int id, string message)
    {
        TempData["ErrorMessage"] = message;
        return RedirectToAction(nameof(ChiTiet), new { id });
    }
}
