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
    public class DashboardController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public DashboardController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;
            var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);

            var model = new DashboardViewModel();

            // 1. Thống kê lượt xe và số xe trong bãi
            model.TongXeTrongBai = await _context.LuotGuiXes
                .CountAsync(l => l.TrangThaiLuot == "TRONG_BAI");

            model.LuotVaoHomNay = await _context.LuotGuiXes
                .CountAsync(l => l.ThoiGianVao >= today);

            model.LuotRaHomNay = await _context.LuotGuiXes
                .CountAsync(l => l.ThoiGianRa.HasValue && l.ThoiGianRa.Value >= today);

            // 2. Thống kê xe đang trong bãi theo loại xe (1: Xe máy, 2: Ô tô)
            model.XeMayTrongBai = await _context.LuotGuiXes
                .CountAsync(l => l.TrangThaiLuot == "TRONG_BAI" && l.MaLoaiXe == 1);

            model.OtoTrongBai = await _context.LuotGuiXes
                .CountAsync(l => l.TrangThaiLuot == "TRONG_BAI" && l.MaLoaiXe == 2);

            // 3. Thống kê Doanh thu
            model.DoanhThuHomNay = await _context.ThanhToans
                .Where(t => t.TrangThaiThanhToan == "THANH_CONG" && t.ThoiGianThanhToan >= today)
                .SumAsync(t => (decimal?)t.SoTien) ?? 0;

            model.DoanhThuThangNay = await _context.ThanhToans
                .Where(t => t.TrangThaiThanhToan == "THANH_CONG" && t.ThoiGianThanhToan >= firstDayOfMonth)
                .SumAsync(t => (decimal?)t.SoTien) ?? 0;

            model.DoanhThuTienMat = await _context.ThanhToans
                .Where(t => t.TrangThaiThanhToan == "THANH_CONG" && t.PhuongThucThanhToan == "TIEN_MAT")
                .SumAsync(t => (decimal?)t.SoTien) ?? 0;

            model.DoanhThuChuyenKhoan = await _context.ThanhToans
                .Where(t => t.TrangThaiThanhToan == "THANH_CONG" && t.PhuongThucThanhToan != "TIEN_MAT")
                .SumAsync(t => (decimal?)t.SoTien) ?? 0;

            // 4. Vé tháng & Cảnh báo
            var todayDate = DateOnly.FromDateTime(today);
            model.VeThangDangHiuLuc = await _context.TheXeThangs
                .CountAsync(t => MonthlyPassRules.Approved.Contains(t.TrangThai!) &&
                    t.NgayBatDau <= todayDate && t.NgayHetHan >= todayDate);

            model.CanhBaoChuaXuLy = await _context.CanhBaos
                .CountAsync(c => c.TrangThai == "MOI" || c.TrangThai == "DANG_XU_LY");

            // 5. Doanh thu 7 ngày gần đây cho Biểu đồ Chart.js
            for (int i = 6; i >= 0; i--)
            {
                var date = today.AddDays(-i);
                var nextDate = date.AddDays(1);

                var dailyRevenue = await _context.ThanhToans
                    .Where(t => t.TrangThaiThanhToan == "THANH_CONG" && t.ThoiGianThanhToan >= date && t.ThoiGianThanhToan < nextDate)
                    .SumAsync(t => (decimal?)t.SoTien) ?? 0;

                model.ChartLabels.Add(date.ToString("dd/MM"));
                model.ChartRevenueData.Add(dailyRevenue);
            }

            // 6. Danh sách 5 lượt gửi xe gần nhất
            model.LuotGuiGanDay = await _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .OrderByDescending(l => l.ThoiGianVao)
                .Take(5)
                .Select(l => new LuotGuiThongKeItem
                {
                    MaLuotGui = l.MaLuotGui,
                    BienSo = l.BienSoVao ?? "---",
                    LoaiXe = l.MaLoaiXeNavigation != null ? l.MaLoaiXeNavigation.TenLoaiXe ?? "Khác" : "Khác",
                    LoaiVe = l.LoaiVe ?? "Vé lượt",
                    ThoiGianVao = l.ThoiGianVao ?? DateTime.Now,
                    ThoiGianRa = l.ThoiGianRa,
                    TrangThaiLuot = l.TrangThaiLuot ?? "KHOONG_XAC_DINH"
                })
                .ToListAsync();

            // 7. Danh sách 5 cảnh báo mới chưa xử lý
            model.CanhBaoMoi = await _context.CanhBaos
                .Where(c => c.TrangThai == "MOI")
                .OrderByDescending(c => c.ThoiGianTao)
                .Take(5)
                .Select(c => new CanhBaoItem
                {
                    MaCanhBao = c.MaCanhBao,
                    LoaiCanhBao = c.LoaiCanhBao ?? "Cảnh báo",
                    NoiDung = c.NoiDung ?? "",
                    MucDo = c.MucDo ?? "THUONG",
                    ThoiGianTao = c.ThoiGianTao ?? DateTime.Now
                })
                .ToListAsync();

            return View(model);
        }
    }
}