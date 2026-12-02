using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class LuotGuiXeController : Controller
    {
        private readonly QuanLyBaiXeContext _context;

        public LuotGuiXeController(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        // 1. Trang danh sách & lọc lượt gửi xe
        public async Task<IActionResult> Index(LuotGuiXeFilterViewModel filter)
        {
            var query = _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaTheNavigation)
                    .ThenInclude(t => t.MaCanHoNavigation)
                .Include(l => l.MaBaoVeVaoNavigation)
                .Include(l => l.MaBaoVeRaNavigation)
                .AsQueryable();

            // Áp dụng bộ lọc
            if (!string.IsNullOrWhiteSpace(filter.BienSo))
            {
                string kw = filter.BienSo.Trim().ToUpper();
                query = query.Where(l => (l.BienSoVao != null && l.BienSoVao.Contains(kw)) 
                                      || (l.BienSoRa != null && l.BienSoRa.Contains(kw)));
            }

            if (!string.IsNullOrWhiteSpace(filter.LoaiVe))
            {
                query = query.Where(l => l.LoaiVe == filter.LoaiVe);
            }

            if (!string.IsNullOrWhiteSpace(filter.TrangThaiLuot))
            {
                query = query.Where(l => l.TrangThaiLuot == filter.TrangThaiLuot);
            }

            if (filter.MaLoaiXe.HasValue && filter.MaLoaiXe.Value > 0)
            {
                query = query.Where(l => l.MaLoaiXe == filter.MaLoaiXe.Value);
            }

            if (filter.TuNgay.HasValue)
            {
                query = query.Where(l => l.ThoiGianVao >= filter.TuNgay.Value.Date);
            }

            if (filter.DenNgay.HasValue)
            {
                var endDate = filter.DenNgay.Value.Date.AddDays(1);
                query = query.Where(l => l.ThoiGianVao < endDate);
            }

            var list = await query
                .OrderByDescending(l => l.ThoiGianVao)
                .Take(500) // Giới hạn 500 bản ghi mới nhất để tối ưu hiệu năng
                .ToListAsync();

            // Tính toán chỉ số KPI nhanh
            ViewBag.TongDangTrongBai = await _context.LuotGuiXes.CountAsync(l => l.TrangThaiLuot == "TRONG_BAI");
            ViewBag.TongXeVaoHomNay = await _context.LuotGuiXes.CountAsync(l => l.ThoiGianVao >= DateTime.Today);
            ViewBag.TongXeRaHomNay = await _context.LuotGuiXes.CountAsync(l => l.ThoiGianRa.HasValue && l.ThoiGianRa.Value >= DateTime.Today);
            ViewBag.DanhSachLoaiXe = await _context.LoaiXes.ToListAsync();
            ViewBag.Filter = filter;

            return View(list);
        }

        // 2. AJAX GET: Lấy chi tiết lượt gửi xe đối chiếu AI & Hình ảnh
        [HttpGet]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaBaoVeVaoNavigation)
                .Include(l => l.MaBaoVeRaNavigation)
                .Include(l => l.MaCameraVaoNavigation)
                .Include(l => l.MaCameraRaNavigation)
                .Include(l => l.MaTheNavigation)
                    .ThenInclude(t => t.MaCanHoNavigation)
                .FirstOrDefaultAsync(l => l.MaLuotGui == id);

            if (item == null)
            {
                return Json(new { success = false, message = "Không tìm thấy lượt gửi xe!" });
            }

            // Lấy kết quả AI nhận dạng liên quan đến lượt này
            var aiResults = await _context.KetQuaNhanDangs
                .Include(k => k.MaCameraNavigation)
                .Where(k => k.MaLuotGui == id)
                .OrderBy(k => k.ThoiGianNhanDang)
                .Select(k => new KetQuaAIItem
                {
                    LoaiNhanDang = k.LoaiNhanDang ?? "BIEN_SO",
                    GiaTriNhanDang = k.GiaTriNhanDang ?? "---",
                    DoTinCay = k.DoTinCay,
                    DuongDanAnh = k.DuongDanAnh,
                    KetQuaXacThuc = k.KetQuaXacThuc,
                    ThoiGianNhanDang = k.ThoiGianNhanDang,
                    TenCamera = k.MaCameraNavigation != null ? k.MaCameraNavigation.TenCamera : "Camera"
                })
                .ToListAsync();

            // Lấy lịch sử giao dịch thanh toán
            var payments = await _context.ThanhToans
                .Where(t => t.MaLuotGui == id)
                .OrderByDescending(t => t.ThoiGianThanhToan)
                .Select(t => new GiaoDichThanhToanItem
                {
                    SoTien = t.SoTien,
                    PhuongThucThanhToan = t.PhuongThucThanhToan,
                    ThoiGianThanhToan = t.ThoiGianThanhToan,
                    MaGiaoDich = t.MaGiaoDich,
                    TrangThaiThanhToan = t.TrangThaiThanhToan
                })
                .ToListAsync();

            var detail = new LuotGuiXeChiTietViewModel
            {
                MaLuotGui = item.MaLuotGui,
                MaThe = item.MaThe,
                TenLoaiXe = item.MaLoaiXeNavigation?.TenLoaiXe ?? "Khác",
                LoaiVe = item.LoaiVe ?? "VE_LUOT",

                BienSoVao = item.BienSoVao,
                AnhXeVao = item.AnhXeVao,
                AnhMatVao = item.AnhMatVao,
                ThoiGianVao = item.ThoiGianVao,
                TenBaoVeVao = item.MaBaoVeVaoNavigation?.HoTen ?? item.MaBaoVeVaoNavigation?.TenDangNhap,
                TenCameraVao = item.MaCameraVaoNavigation?.TenCamera,
                PhuongThucXacThucVao = item.PhuongThucXacThucVao,

                BienSoRa = item.BienSoRa,
                AnhXeRa = item.AnhXeRa,
                AnhMatRa = item.AnhMatRa,
                ThoiGianRa = item.ThoiGianRa,
                TenBaoVeRa = item.MaBaoVeRaNavigation?.HoTen ?? item.MaBaoVeRaNavigation?.TenDangNhap,
                TenCameraRa = item.MaCameraRaNavigation?.TenCamera,
                PhuongThucXacThucRa = item.PhuongThucXacThucRa,

                KhopKhuonMat = item.KhopKhuonMat,
                LyDoMoTay = item.LyDoMoTay,
                TienThanhToan = item.TienThanhToan,
                TrangThaiThanhToan = item.TrangThaiThanhToan,
                TrangThaiLuot = item.TrangThaiLuot,

                SoCanHo = item.MaTheNavigation?.MaCanHoNavigation?.SoCanHo,
                TenChuHo = item.MaTheNavigation?.MaCanHoNavigation?.TenChuHo,

                DanhSachKetQuaAI = aiResults,
                DanhSachThanhToan = payments
            };

            return Json(new { success = true, data = detail });
        }

        // 3. AJAX POST: Cập nhật lý do mở tay / Xử lý ngoại lệ lượt gửi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateNote(int id, string lyDoMoTay)
        {
            var item = await _context.LuotGuiXes.FindAsync(id);
            if (item == null)
            {
                return Json(new { success = false, message = "Không tìm thấy lượt gửi xe!" });
            }

            item.LyDoMoTay = lyDoMoTay;
            _context.LuotGuiXes.Update(item);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Cập nhật ghi chú xử lý ngoại lệ thành công!" });
        }
    }
}