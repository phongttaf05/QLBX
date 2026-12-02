using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly QuanLyBaiXeContext _context;
        private readonly IPricingService _pricingService;

        public PaymentService(QuanLyBaiXeContext context, IPricingService pricingService)
        {
            _context = context;
            _pricingService = pricingService;
        }

        public async Task<(bool Success, string Message, ThanhToan? Payment)> ProcessPaymentAsync(
            ThanhToanBaoVeViewModel model, int maNguoiDungBaoVe)
        {
            var lan = await _context.LanXes.AsNoTracking()
                .SingleOrDefaultAsync(l => l.MaLan == model.MaLan && l.Huong == LanXe.CongRa);
            if (lan == null)
                return (false, "Vui lòng chọn làn thuộc cổng ra.", null);

            var luotGui = await _context.LuotGuiXes.Include(l => l.MaPhuongTienNavigation)
                .SingleOrDefaultAsync(l => l.MaLuotGui == model.MaLuotGui);
            if (luotGui == null || luotGui.TrangThaiLuot != "TRONG_BAI")
            {
                return (false, "Không tìm thấy thông tin lượt gửi xe cần thanh toán.", null);
            }

            if ((luotGui.MaLoaiXe ?? luotGui.MaPhuongTienNavigation?.MaLoaiXe) is not int vehicleType ||
                !lan.ChapNhanLoaiXe(vehicleType))
                return (false, "Loại xe của lượt gửi không phù hợp với làn thu phí.", null);

            if (luotGui.LoaiVe == "VE_THANG")
                return (false, "Xe dùng vé tháng không phát sinh phí lượt.", null);

            if (luotGui.TrangThaiThanhToan == "DA_THANH_TOAN")
            {
                return (false, "Lượt gửi xe này đã được thanh toán trước đó.", null);
            }

            var now = DateTime.Now;
            var fee = await _pricingService.CalculateFeeAsync(vehicleType, luotGui.ThoiGianVao ?? now, now);
            if (fee == null)
                return (false, "Chưa có cấu hình giá phù hợp với loại xe của làn này.", null);
            if (fee.TotalFee != model.SoTien)
                return (false, "Mức phí đã thay đổi. Vui lòng kiểm tra lại mức phí mới trước khi thu.", null);
            if (fee.TotalFee <= 0)
                return (false, "Lượt gửi này không phát sinh phí.", null);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string maGD = string.IsNullOrWhiteSpace(model.MaGiaoDich)
                    ? $"TXN_{now:yyyyMMddHHmmss}_{luotGui.MaLuotGui}"
                    : model.MaGiaoDich.Trim();

                var thanhToan = new ThanhToan
                {
                    MaLuotGui = luotGui.MaLuotGui,
                    MaNguoiDung = maNguoiDungBaoVe,
                    SoTien = fee.TotalFee,
                    PhuongThucThanhToan = model.PhuongThucThanhToan,
                    ThoiGianThanhToan = now,
                    MaGiaoDich = maGD,
                    TrangThaiThanhToan = "THANH_CONG",
                    GhiChu = model.GhiChu
                };

                _context.ThanhToans.Add(thanhToan);

                // Cập nhật lượt gửi
                luotGui.TienThanhToan = fee.TotalFee;
                luotGui.MaCauHinhRa = fee.MatchedConfigId;
                luotGui.TrangThaiThanhToan = "DA_THANH_TOAN";

                // Ghi nhật ký hệ thống
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = maNguoiDungBaoVe,
                    HanhDong = "THANH_TOAN",
                    MoTaChiTiet = $"Thu phí lượt #{luotGui.MaLuotGui} - Số tiền: {fee.TotalFee:N0} đ - Phương thức: {model.PhuongThucThanhToan} - Mã GD: {maGD}",
                    ThoiGianTao = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, "Ghi nhận thanh toán thành công!", thanhToan);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                return (false, "Lượt gửi vừa được cập nhật ở trạm khác. Vui lòng kiểm tra lại.", null);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi trong quá trình thanh toán: " + ex.Message, null);
            }
        }
    }
}
