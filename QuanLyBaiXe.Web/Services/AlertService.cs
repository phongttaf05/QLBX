using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Services
{
    public class AlertService : IAlertService
    {
        private readonly QuanLyBaiXeContext _context;

        public AlertService(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        public async Task<CanhBao> CreateAlertAsync(
            string loaiCanhBao,
            string noiDung,
            string mucDo = "CANH_BAO",
            int? maLuotGui = null,
            int? maNhanDang = null)
        {
            var alert = new CanhBao
            {
                LoaiCanhBao = loaiCanhBao,
                NoiDung = noiDung,
                MucDo = mucDo,
                TrangThai = "MOI",
                ThoiGianTao = DateTime.Now,
                MaLuotGui = maLuotGui,
                MaNhanDang = maNhanDang
            };

            _context.CanhBaos.Add(alert);
            await _context.SaveChangesAsync();
            return alert;
        }

        public async Task<List<CanhBao>> GetActiveAlertsAsync()
        {
            return await _context.CanhBaos
                .Include(c => c.MaLuotGuiNavigation)
                .Include(c => c.MaNguoiDungXuLyNavigation)
                .Where(c => c.TrangThai == "MOI" || c.TrangThai == "DANG_XU_LY")
                .OrderByDescending(c => c.ThoiGianTao)
                .ToListAsync();
        }

        public async Task<List<CanhBao>> GetAllAlertsAsync(string? trangThai = null)
        {
            var query = _context.CanhBaos
                .Include(c => c.MaLuotGuiNavigation)
                .Include(c => c.MaNguoiDungXuLyNavigation)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(c => c.TrangThai == trangThai);
            }

            return await query
                .OrderByDescending(c => c.ThoiGianTao)
                .Take(100)
                .ToListAsync();
        }

        public async Task<bool> ResolveAlertAsync(int maCanhBao, int maNguoiDungXuLy, string ketQuaXuLy)
        {
            var alert = await _context.CanhBaos.FindAsync(maCanhBao);
            if (alert == null) return false;

            alert.TrangThai = "DA_XU_LY";
            alert.MaNguoiDungXuLy = maNguoiDungXuLy;
            alert.ThoiGianXuLy = DateTime.Now;
            alert.KetQuaXuLy = ketQuaXuLy;

            // Ghi nhật ký
            _context.NhatKyHeThongs.Add(new NhatKyHeThong
            {
                MaNguoiDung = maNguoiDungXuLy,
                HanhDong = "XU_LY_CANH_BAO",
                MoTaChiTiet = $"Bảo vệ xử lý cảnh báo #{alert.MaCanhBao} ({alert.LoaiCanhBao}): {ketQuaXuLy}",
                ThoiGianTao = DateTime.Now
            });

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
