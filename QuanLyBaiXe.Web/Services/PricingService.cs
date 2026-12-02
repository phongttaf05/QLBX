using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Services;

public class PricingService(QuanLyBaiXeContext context) : IPricingService
{
    public async Task<ParkingFeeResult?> CalculateFeeAsync(int maLoaiXe, DateTime thoiGianVao, DateTime thoiGianRa)
    {
        if (thoiGianRa < thoiGianVao)
            thoiGianRa = thoiGianVao;

        var dateOut = DateOnly.FromDateTime(thoiGianRa);
        var timeOut = TimeOnly.FromDateTime(thoiGianRa);
        var configs = await context.CauHinhGiaVeBuois.AsNoTracking()
            .Where(c => c.MaLoaiXe == maLoaiXe && c.GiaTien >= 0 &&
                c.GioBatDau.HasValue && c.GioKetThuc.HasValue &&
                (!c.NgayApDung.HasValue || c.NgayApDung <= dateOut) &&
                (!c.NgayKetThuc.HasValue || c.NgayKetThuc >= dateOut))
            .OrderByDescending(c => c.NgayApDung)
            .ThenByDescending(c => c.MaCauHinh)
            .ToListAsync();

        var config = configs.FirstOrDefault(c => timeOut.IsBetween(c.GioBatDau!.Value, c.GioKetThuc!.Value));
        var vehicleType = await context.LoaiXes.AsNoTracking()
            .SingleOrDefaultAsync(l => l.MaLoaiXe == maLoaiXe);

        // Mỗi lần qua ngày tính thêm 4 lần giá cơ bản của loại xe.
        int days = (thoiGianRa.Date - thoiGianVao.Date).Days;
        decimal? basePrice = vehicleType?.GiaCoBan;
        if ((days > 0 || config == null) && basePrice is null or < 0)
            return null;

        decimal dayFee = days * (basePrice ?? 0) * 4;
        decimal exitFee = config?.GiaTien ?? basePrice!.Value;
        string dayNote = days > 0 ? $"Gửi qua {days} ngày ({dayFee:N0} đ) + " : "";
        string exitNote = config == null
            ? $"Giá cơ bản {vehicleType?.TenLoaiXe}: {exitFee:N0} đ"
            : $"Khung giờ '{config.TenKhungGio}' ({config.GioBatDau:HH\\:mm} - {config.GioKetThuc:HH\\:mm}): {exitFee:N0} đ";

        return new ParkingFeeResult
        {
            TotalFee = dayFee + exitFee,
            RuleDescription = dayNote + exitNote,
            MatchedConfigId = config?.MaCauHinh,
            TotalHours = Math.Max(0.5, Math.Ceiling((thoiGianRa - thoiGianVao).TotalHours))
        };
    }
}
