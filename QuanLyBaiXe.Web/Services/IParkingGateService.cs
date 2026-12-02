using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Services
{
    public interface IParkingGateService
    {
        string ChuanHoaBienSo(string bienSo);

        // 1. Phân tích & Xử lý cổng vào
        Task<CongVaoViewModel> AnalyzeEntryAsync(AnhNhanDang? anh, string? inputPlate, int maLan, int? maCamera, int? maLoaiXeChon = null);
        Task<(bool Success, string Message, LuotGuiXe? LuotGui)> ConfirmEntryAsync(CongVaoViewModel model, int maBaoVe);
        Task<(bool Success, string Message, LuotGuiXe? LuotGui)> ForceEntryAsync(XacNhanThuCongViewModel model, int maBaoVe);

        // 2. Phân tích & Xử lý cổng ra
        Task<CongRaViewModel> AnalyzeExitAsync(AnhNhanDang? anh, string? inputPlate, int maLan, int? maCamera);
        Task<(bool Success, string Message)> ConfirmExitAsync(CongRaViewModel model, int maBaoVe);
        Task<(bool Success, string Message)> ForceExitAsync(XacNhanThuCongViewModel model, int maBaoVe);

        // 3. Tra cứu lượt
        Task<List<LuotGuiXe>> GetVehiclesInParkingAsync();
        Task<SucChuaBaiXe> GetParkingOccupancyAsync();
        Task<List<LuotGuiXe>> SearchParkingHistoryAsync(string? bienSo, int? maLuot, DateTime? tuNgay, DateTime? denNgay);
        Task<LuotGuiXe?> GetLuotGuiDetailAsync(int maLuotGui);
    }
}
