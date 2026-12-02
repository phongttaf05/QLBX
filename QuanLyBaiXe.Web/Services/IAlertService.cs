using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Services
{
    public interface IAlertService
    {
        Task<CanhBao> CreateAlertAsync(
            string loaiCanhBao,
            string noiDung,
            string mucDo = "CANH_BAO",
            int? maLuotGui = null,
            int? maNhanDang = null);

        Task<List<CanhBao>> GetActiveAlertsAsync();
        Task<List<CanhBao>> GetAllAlertsAsync(string? trangThai = null);
        Task<bool> ResolveAlertAsync(int maCanhBao, int maNguoiDungXuLy, string ketQuaXuLy);
    }
}
