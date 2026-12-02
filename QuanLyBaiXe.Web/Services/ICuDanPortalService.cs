using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.CuDan;

namespace QuanLyBaiXe.Web.Services
{
    public interface ICuDanPortalService
    {
        // 1. Hồ sơ cá nhân & căn hộ & đổi mật khẩu
        Task<HoSoCuDanViewModel?> GetHoSoAsync(int maNguoiDung);
        Task<(bool Success, string Message)> DoiMatKhauAsync(int maNguoiDung, DoiMatKhauCuDanViewModel model);

        // 2. Quản lý phương tiện
        Task<List<PhuongTienCuDanViewModel>> GetDanhSachPhuongTienAsync(int maCuDan);
        Task<(bool Success, string Message)> DangKyPhuongTienAsync(int maCuDan, DangKyPhuongTienViewModel model, string? imagePath);
        Task<CapNhatPhuongTienViewModel?> GetPhuongTienForEditAsync(int maCuDan, int maPhuongTien);
        Task<(bool Success, string Message)> CapNhatPhuongTienAsync(int maCuDan, CapNhatPhuongTienViewModel model, string? newImagePath);

        // 3. Quản lý vé tháng
        Task<List<TheXeThangCuDanViewModel>> GetDanhSachTheXeThangAsync(int maCuDan);
        Task<List<PhuongTienCuDanViewModel>> GetPhuongTienDuocCapVeAsync(int maCuDan);
        Task<(bool Success, string Message)> DangKyTheXeThangAsync(int maCuDan, DangKyTheXeThangViewModel model);
        Task<GiaHanTheXeThangViewModel?> GetTheXeForGiaHanAsync(int maCuDan, int maThe);
        Task<(bool Success, string Message)> GiaHanTheXeThangAsync(int maCuDan, GiaHanTheXeThangViewModel model);

        // 4. Tra cứu lịch sử gửi xe & thanh toán
        Task<List<LuotGuiXeCuDanViewModel>> GetLichSuGuiXeAsync(int maCuDan, string? bienSo = null, DateTime? tuNgay = null, DateTime? denNgay = null);
        Task<List<ThanhToanCuDanViewModel>> GetLichSuThanhToanAsync(int maCuDan);
        Task<LichSuTongHopCuDanViewModel> GetLichSuTongHopAsync(int maCuDan);

        // Helper
        string ChuanHoaBienSo(string bienSo);
    }
}
