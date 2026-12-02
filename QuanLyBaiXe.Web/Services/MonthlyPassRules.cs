using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Services;

public static class MonthlyPassRules
{
    public static readonly string[] Approved = ["DANG_HIEU_LUC", "CHUA_HIEU_LUC", "HET_HAN"];
    private static readonly string[] Reserved = [.. Approved, "CHO_DUYET", "TAM_KHOA"];

    public static bool IsEditableStatus(string status) => Approved.Contains(status) || status is "TAM_KHOA" or "HUY";

    public static (DateOnly Start, DateOnly End, int Months)? PeriodForApproval(TheXeThang ticket, DateOnly today)
    {
        if (ticket.NgayBatDau is not DateOnly start || ticket.NgayHetHan is not DateOnly end ||
            end < start || start.Year >= 9998 || end.Year >= 9998)
            return null;

        int months = ticket.SoThangTinhPhi ?? BilledMonths(start, end);
        if (months <= 0 || months > (9998 - today.Year) * 12)
            return null;

        // Giữ số tháng đã đăng ký khi xử lý yêu cầu sau ngày bắt đầu dự kiến.
        return start < today ? (today, EndDate(today, months), months) : (start, end, months);
    }

    public static string? StatusOn(TheXeThang ticket, DateOnly day)
    {
        if (ticket.TrangThai == null || !Approved.Contains(ticket.TrangThai))
            return ticket.TrangThai;
        if (ticket.NgayBatDau == null || ticket.NgayHetHan == null || ticket.NgayHetHan < day)
            return "HET_HAN";
        return ticket.NgayBatDau > day ? "CHUA_HIEU_LUC" : "DANG_HIEU_LUC";
    }

    public static Task<TheXeThang?> FindCurrentAsync(QuanLyBaiXeContext context, int vehicle, DateOnly day) =>
        context.TheXeThangs.AsNoTracking()
            .Where(t => t.MaPhuongTien == vehicle && Approved.Contains(t.TrangThai!) &&
                t.NgayBatDau <= day && t.NgayHetHan >= day)
            .OrderByDescending(t => t.NgayBatDau).ThenByDescending(t => t.MaThe)
            .FirstOrDefaultAsync();

    public static Task<bool> OverlapsAsync(QuanLyBaiXeContext context, int? vehicle, DateOnly start, DateOnly end, int exceptId = 0) =>
        context.TheXeThangs.AnyAsync(t => t.MaPhuongTien == vehicle && t.MaThe != exceptId &&
            Reserved.Contains(t.TrangThai!) && t.NgayBatDau <= end && t.NgayHetHan >= start);

    public static DateOnly EndDate(DateOnly start, int months) => start.AddMonths(months).AddDays(-1);

    public static int BilledMonths(DateOnly start, DateOnly end)
    {
        int months = Math.Max(1, (end.Year - start.Year) * 12 + end.Month - start.Month);
        if (EndDate(start, months) < end)
            months++;
        return months;
    }

    public static DateOnly RenewalStart(DateOnly? lastEnd, DateOnly today) =>
        lastEnd is DateOnly end && end >= today ? end.AddDays(1) : today;
}
