using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Services
{
    public interface IPaymentService
    {
        Task<(bool Success, string Message, ThanhToan? Payment)> ProcessPaymentAsync(
            ThanhToanBaoVeViewModel model, int maNguoiDungBaoVe);
    }
}
