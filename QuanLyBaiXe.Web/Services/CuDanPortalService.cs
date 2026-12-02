using System.Text.RegularExpressions;
using System.Data;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.CuDan;

namespace QuanLyBaiXe.Web.Services
{
    public class CuDanPortalService : ICuDanPortalService
    {
        private readonly QuanLyBaiXeContext _context;

        public CuDanPortalService(QuanLyBaiXeContext context)
        {
            _context = context;
        }

        #region Helper Methods

        public string ChuanHoaBienSo(string bienSo)
        {
            if (string.IsNullOrWhiteSpace(bienSo)) return string.Empty;
            // Viết hoa, loại bỏ khoảng trắng, dấu chấm, dấu gạch ngang
            string normalized = bienSo.ToUpper().Trim();
            normalized = Regex.Replace(normalized, @"[\s\.\-]+", "");
            return normalized;
        }

        private async Task GhiNhatKyAsync(int? maNguoiDung, string hanhDong, string moTa)
        {
            try
            {
                var nhatKy = new NhatKyHeThong
                {
                    MaNguoiDung = maNguoiDung,
                    HanhDong = hanhDong,
                    MoTaChiTiet = moTa,
                    ThoiGianTao = DateTime.Now
                };
                _context.NhatKyHeThongs.Add(nhatKy);
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Không để lỗi ghi log làm hỏng flow nghiệp vụ
            }
        }

        #endregion

        #region 1. Hồ sơ cá nhân & Đổi mật khẩu

        public async Task<HoSoCuDanViewModel?> GetHoSoAsync(int maNguoiDung)
        {
            var user = await _context.NguoiDungs
                .Include(u => u.MaCuDanNavigation)
                    .ThenInclude(c => c!.MaCanHoNavigation)
                .FirstOrDefaultAsync(u => u.MaNguoiDung == maNguoiDung);

            if (user == null) return null;

            var cuDan = user.MaCuDanNavigation;
            var canHo = cuDan?.MaCanHoNavigation;

            int tongPhuongTien = 0;
            int tongVeHieuLuc = 0;
            int tongDangGui = 0;

            if (cuDan != null)
            {
                var vehicleIds = await _context.CuDanPhuongTiens
                    .Where(cp => cp.MaCuDan == cuDan.MaCuDan && cp.MaPhuongTien.HasValue)
                    .Select(cp => cp.MaPhuongTien!.Value)
                    .Distinct()
                    .ToListAsync();

                tongPhuongTien = vehicleIds.Count;

                var today = DateOnly.FromDateTime(DateTime.Now);
                tongVeHieuLuc = await _context.TheXeThangs
                    .CountAsync(t => t.MaPhuongTien.HasValue 
                                     && vehicleIds.Contains(t.MaPhuongTien.Value)
                                     && MonthlyPassRules.Approved.Contains(t.TrangThai!)
                                     && t.NgayBatDau <= today && t.NgayHetHan >= today);

                tongDangGui = await _context.LuotGuiXes
                    .CountAsync(l => l.MaPhuongTien.HasValue 
                                     && vehicleIds.Contains(l.MaPhuongTien.Value)
                                     && l.TrangThaiLuot == "TRONG_BAI");
            }

            return new HoSoCuDanViewModel
            {
                MaNguoiDung = user.MaNguoiDung,
                TenDangNhap = user.TenDangNhap ?? string.Empty,
                Email = user.Email,
                SoDienThoai = user.SoDienThoai,
                TrangThaiTaiKhoan = user.TrangThai,
                NgayTao = user.NgayTao,

                MaCuDan = cuDan?.MaCuDan,
                HoTen = cuDan?.HoTen ?? user.HoTen,
                SoCccd = cuDan?.SoCccd,
                SoDienThoaiCuDan = cuDan?.SoDienThoai,
                EmailCuDan = cuDan?.Email,
                LaChuHo = cuDan?.LaChuHo,
                TrangThaiCuDan = cuDan?.TrangThai,
                DuongDanKhuonMat = cuDan?.DuongDanKhuonMat,

                MaCanHo = canHo?.MaCanHo,
                SoCanHo = canHo?.SoCanHo,
                ToaNha = canHo?.ToaNha,
                Tang = canHo?.Tang,
                TenChuHo = canHo?.TenChuHo,
                SoDienThoaiChuHo = canHo?.SoDienThoai,

                TongPhuongTien = tongPhuongTien,
                TongVeThangHieuLuc = tongVeHieuLuc,
                TongLuotGuiDangTrongBai = tongDangGui
            };
        }

        public async Task<(bool Success, string Message)> DoiMatKhauAsync(int maNguoiDung, DoiMatKhauCuDanViewModel model)
        {
            var user = await _context.NguoiDungs.FindAsync(maNguoiDung);
            if (user == null)
            {
                return (false, "Không tìm thấy thông tin tài khoản người dùng.");
            }

            if (string.IsNullOrEmpty(user.MatKhauMaHoa) || !BCrypt.Net.BCrypt.Verify(model.MatKhauHienTai, user.MatKhauMaHoa))
            {
                return (false, "Mật khẩu hiện tại không chính xác.");
            }

            user.MatKhauMaHoa = BCrypt.Net.BCrypt.HashPassword(model.MatKhauMoi);
            await _context.SaveChangesAsync();

            await GhiNhatKyAsync(maNguoiDung, "DOI_MAT_KHAU", "Cư dân thay đổi mật khẩu tài khoản thành công qua Cổng Cư Dân.");

            return (true, "Đổi mật khẩu thành công. Vui lòng ghi nhớ mật khẩu mới.");
        }

        #endregion

        #region 2. Quản lý phương tiện

        public async Task<List<PhuongTienCuDanViewModel>> GetDanhSachPhuongTienAsync(int maCuDan)
        {
            var links = await _context.CuDanPhuongTiens
                .Include(cp => cp.MaPhuongTienNavigation)
                    .ThenInclude(p => p!.MaLoaiXeNavigation)
                .Include(cp => cp.MaPhuongTienNavigation)
                    .ThenInclude(p => p!.TheXeThangs)
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTienNavigation != null)
                .OrderByDescending(cp => cp.NgayDangKy)
                .ThenByDescending(cp => cp.MaCuDanPhuongTien)
                .ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.Now);

            return links.Select(cp =>
            {
                var pt = cp.MaPhuongTienNavigation!;
                var theXe = pt.TheXeThangs
                    .OrderByDescending(t => MonthlyPassRules.StatusOn(t, today) == "DANG_HIEU_LUC")
                    .ThenByDescending(t => t.NgayDangKy ?? t.NgayBatDau)
                    .ThenByDescending(t => t.MaThe)
                    .FirstOrDefault();

                return new PhuongTienCuDanViewModel
                {
                    MaPhuongTien = pt.MaPhuongTien,
                    MaLoaiXe = pt.MaLoaiXe,
                    TenLoaiXe = pt.MaLoaiXeNavigation?.TenLoaiXe,
                    BienSo = pt.BienSo,
                    HangXe = pt.HangXe,
                    MauXe = pt.MauXe,
                    AnhPhuongTien = pt.AnhPhuongTien,
                    TrangThai = pt.TrangThai,

                    MaCuDanPhuongTien = cp.MaCuDanPhuongTien,
                    MoiQuanHe = cp.MoiQuanHe,
                    NgayDangKy = cp.NgayDangKy,

                    CoVeThang = theXe != null,
                    TrangThaiVeThang = theXe == null ? null : MonthlyPassRules.StatusOn(theXe, today),
                    GiaVeThang = pt.MaLoaiXeNavigation?.GiaVeThang,
                    NgayHetHanVeThang = theXe?.NgayHetHan
                };
            }).ToList();
        }

        public async Task<(bool Success, string Message)> DangKyPhuongTienAsync(int maCuDan, DangKyPhuongTienViewModel model, string? imagePath)
        {
            var cuDan = await _context.CuDans.FindAsync(maCuDan);
            if (cuDan == null)
            {
                return (false, "Không tìm thấy hồ sơ cư dân liên kết.");
            }

            string cleanPlate = ChuanHoaBienSo(model.BienSo);
            if (string.IsNullOrWhiteSpace(cleanPlate))
            {
                return (false, "Biển số xe không hợp lệ.");
            }

            // Kiểm tra trùng biển số xe đã tồn tại trong hệ thống
            var existingVehicle = await _context.PhuongTiens.FirstOrDefaultAsync(p => p.BienSo == cleanPlate);
            if (existingVehicle != null)
            {
                // Kiểm tra xem cư dân này đã liên kết với xe này chưa
                bool isLinked = await _context.CuDanPhuongTiens
                    .AnyAsync(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien == existingVehicle.MaPhuongTien);
                if (isLinked)
                {
                    return (false, $"Biển số '{cleanPlate}' đã có trong danh sách phương tiện của bạn.");
                }
                return (false, $"Biển số '{cleanPlate}' đã tồn tại trong hệ thống (thuộc chủ sở hữu khác hoặc đã đăng ký trước đó). Vui lòng liên hệ ban quản lý nếu đây là xe của bạn.");
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Tạo phương tiện mới ở trạng thái CHO_DUYET
                var phuongTien = new PhuongTien
                {
                    MaLoaiXe = model.MaLoaiXe,
                    BienSo = cleanPlate,
                    HangXe = model.HangXe.Trim(),
                    MauXe = model.MauXe.Trim(),
                    AnhPhuongTien = imagePath,
                    TrangThai = "CHO_DUYET" // Chờ Ban quản trị duyệt theo tài liệu đặc tả
                };
                _context.PhuongTiens.Add(phuongTien);
                await _context.SaveChangesAsync();

                // 2. Tạo liên kết CuDan_PhuongTien
                var cuDanPhuongTien = new CuDanPhuongTien
                {
                    MaCuDan = maCuDan,
                    MaPhuongTien = phuongTien.MaPhuongTien,
                    MoiQuanHe = model.MoiQuanHe,
                    NgayDangKy = DateTime.Now
                };
                _context.CuDanPhuongTiens.Add(cuDanPhuongTien);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                // Ghi nhật ký
                var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaCuDan == maCuDan);
                await GhiNhatKyAsync(user?.MaNguoiDung, "DANG_KY_PHUONG_TIEN", 
                    $"Cư dân {cuDan.HoTen} đã gửi yêu cầu đăng ký phương tiện biển số {cleanPlate} ({model.HangXe} - {model.MauXe}) ở trạng thái CHO_DUYET.");

                return (true, "Gửi yêu cầu đăng ký phương tiện thành công! Vui lòng chờ Ban Quản Trị phê duyệt.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi trong quá trình đăng ký phương tiện: " + ex.Message);
            }
        }

        public async Task<CapNhatPhuongTienViewModel?> GetPhuongTienForEditAsync(int maCuDan, int maPhuongTien)
        {
            var link = await _context.CuDanPhuongTiens
                .Include(cp => cp.MaPhuongTienNavigation)
                .FirstOrDefaultAsync(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien == maPhuongTien);

            if (link == null || link.MaPhuongTienNavigation == null) return null;

            var pt = link.MaPhuongTienNavigation;

            return new CapNhatPhuongTienViewModel
            {
                MaPhuongTien = pt.MaPhuongTien,
                MaLoaiXe = pt.MaLoaiXe ?? 0,
                BienSo = pt.BienSo ?? string.Empty,
                HangXe = pt.HangXe ?? string.Empty,
                MauXe = pt.MauXe ?? string.Empty,
                MoiQuanHe = link.MoiQuanHe ?? "CHU_SO_HUU",
                AnhHienTai = pt.AnhPhuongTien
            };
        }

        public async Task<(bool Success, string Message)> CapNhatPhuongTienAsync(int maCuDan, CapNhatPhuongTienViewModel model, string? newImagePath)
        {
            var link = await _context.CuDanPhuongTiens
                .Include(cp => cp.MaPhuongTienNavigation)
                .FirstOrDefaultAsync(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien == model.MaPhuongTien);

            if (link == null || link.MaPhuongTienNavigation == null)
            {
                return (false, "Bạn không có quyền chỉnh sửa phương tiện này hoặc phương tiện không tồn tại.");
            }

            var pt = link.MaPhuongTienNavigation;

            // Nếu xe đã được duyệt hoạt động và đã có lượt gửi/vé tháng, không nên đổi biển số tự ý
            string cleanPlate = ChuanHoaBienSo(model.BienSo);
            if (cleanPlate != pt.BienSo)
            {
                var dup = await _context.PhuongTiens.AnyAsync(p => p.BienSo == cleanPlate && p.MaPhuongTien != pt.MaPhuongTien);
                if (dup)
                {
                    return (false, $"Biển số '{cleanPlate}' đã tồn tại trong hệ thống.");
                }

                // Nếu phương tiện đã HOAT_DONG mà cư dân tự sửa biển số -> đưa về CHO_DUYET để Admin xác thực lại
                if (pt.TrangThai == "HOAT_DONG")
                {
                    pt.TrangThai = "CHO_DUYET";
                }
                pt.BienSo = cleanPlate;
            }

            pt.MaLoaiXe = model.MaLoaiXe;
            pt.HangXe = model.HangXe.Trim();
            pt.MauXe = model.MauXe.Trim();
            if (!string.IsNullOrEmpty(newImagePath))
            {
                pt.AnhPhuongTien = newImagePath;
            }

            link.MoiQuanHe = model.MoiQuanHe;

            await _context.SaveChangesAsync();

            var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaCuDan == maCuDan);
            await GhiNhatKyAsync(user?.MaNguoiDung, "CAP_NHAT_PHUONG_TIEN", 
                $"Cư dân cập nhật thông tin phương tiện #{pt.MaPhuongTien} - Biển số {pt.BienSo}.");

            return (true, "Cập nhật thông tin phương tiện thành công!");
        }

        #endregion

        #region 3. Quản lý vé tháng

        public async Task<List<TheXeThangCuDanViewModel>> GetDanhSachTheXeThangAsync(int maCuDan)
        {
            var cuDan = await _context.CuDans.FindAsync(maCuDan);
            if (cuDan == null) return new List<TheXeThangCuDanViewModel>();

            // Lấy danh sách ID phương tiện liên kết với cư dân này
            var vehicleIds = await _context.CuDanPhuongTiens
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien.HasValue)
                .Select(cp => cp.MaPhuongTien!.Value)
                .ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.Now);

            // Truy vấn danh sách vé tháng của các xe thuộc quyền quản lý hoặc thuộc căn hộ của cư dân
            var tickets = await _context.TheXeThangs
                .Include(t => t.MaCanHoNavigation)
                .Include(t => t.MaPhuongTienNavigation)
                    .ThenInclude(p => p!.MaLoaiXeNavigation)
                .Where(t => (t.MaPhuongTien.HasValue && vehicleIds.Contains(t.MaPhuongTien.Value))
                            || (cuDan.MaCanHo.HasValue && t.MaCanHo == cuDan.MaCanHo))
                .OrderByDescending(t => t.NgayDangKy ?? t.NgayBatDau)
                .ThenByDescending(t => t.MaThe)
                .ToListAsync();

            return tickets.Select(t => new TheXeThangCuDanViewModel
            {
                MaThe = t.MaThe,
                MaCanHo = t.MaCanHo,
                SoCanHo = t.MaCanHoNavigation?.SoCanHo,
                ToaNha = t.MaCanHoNavigation?.ToaNha,
                MaPhuongTien = t.MaPhuongTien,
                BienSo = t.MaPhuongTienNavigation?.BienSo,
                HangXe = t.MaPhuongTienNavigation?.HangXe,
                MauXe = t.MaPhuongTienNavigation?.MauXe,
                TenLoaiXe = t.MaPhuongTienNavigation?.MaLoaiXeNavigation?.TenLoaiXe,
                NgayDangKy = t.NgayDangKy,
                NgayBatDau = t.NgayBatDau,
                NgayHetHan = t.NgayHetHan,
                VuotDinhMuc = t.VuotDinhMuc,
                TrangThai = MonthlyPassRules.StatusOn(t, today),
                GiaMoiThang = t.GiaMoiThang,
                TongTienVe = t.TongTienVe,
                ThoiGianXuLy = t.ThoiGianXuLy,
                LyDoTuChoi = t.MaCuDanYeuCau == null || t.MaCuDanYeuCau == maCuDan ? t.LyDoTuChoi : null,
                GhiChu = t.GhiChu
            }).ToList();
        }

        public async Task<List<PhuongTienCuDanViewModel>> GetPhuongTienDuocCapVeAsync(int maCuDan)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var blocked = await _context.TheXeThangs
                .Where(t => t.MaPhuongTien.HasValue && t.NgayHetHan >= today &&
                    _context.CuDanPhuongTiens.Any(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien == t.MaPhuongTien) &&
                    (MonthlyPassRules.Approved.Contains(t.TrangThai!) || t.TrangThai == "CHO_DUYET" || t.TrangThai == "TAM_KHOA"))
                .Select(t => t.MaPhuongTien!.Value)
                .Distinct().ToListAsync();
            var vehicles = await GetDanhSachPhuongTienAsync(maCuDan);
            return vehicles.Where(v => v.TrangThai == "HOAT_DONG" && v.GiaVeThang.HasValue &&
                !blocked.Contains(v.MaPhuongTien)).ToList();
        }

        public async Task<(bool Success, string Message)> DangKyTheXeThangAsync(int maCuDan, DangKyTheXeThangViewModel model)
        {
            var cuDan = await _context.CuDans
                .Include(c => c.MaCanHoNavigation)
                .FirstOrDefaultAsync(c => c.MaCuDan == maCuDan);

            if (cuDan == null) return (false, "Không tìm thấy hồ sơ cư dân.");
            if (!cuDan.MaCanHo.HasValue) return (false, "Bạn chưa được liên kết với căn hộ nào để đăng ký vé tháng.");

            // Kiểm tra xe có thuộc quyền sở hữu/sử dụng của cư dân không
            var isOwner = await _context.CuDanPhuongTiens
                .AnyAsync(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien == model.MaPhuongTien);

            if (!isOwner)
            {
                return (false, "Phương tiện không thuộc quyền sử dụng của bạn.");
            }

            var phuongTien = await _context.PhuongTiens.Include(p => p.MaLoaiXeNavigation)
                .SingleOrDefaultAsync(p => p.MaPhuongTien == model.MaPhuongTien);
            if (phuongTien == null || phuongTien.TrangThai != "HOAT_DONG")
            {
                return (false, "Phương tiện chưa được Ban Quản Trị phê duyệt hoạt động.");
            }

            if (phuongTien.MaLoaiXeNavigation?.GiaVeThang is not decimal rate)
                return (false, "Loại xe này chưa được cấu hình giá vé tháng.");

            var today = DateOnly.FromDateTime(DateTime.Today);
            var startDate = model.NgayBatDau ?? today;
            if (startDate < today || startDate.Year >= 9998 || model.SoThang is < 1 or > 12)
                return (false, "Ngày bắt đầu hoặc số tháng đăng ký không hợp lệ.");

            var endDate = MonthlyPassRules.EndDate(startDate, model.SoThang);
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await MonthlyPassRules.OverlapsAsync(_context, model.MaPhuongTien, startDate, endDate))
                return (false, "Phương tiện đã có kỳ vé hoặc yêu cầu trùng thời gian.");

            try
            {
                var theXe = new TheXeThang
                {
                    MaCanHo = cuDan.MaCanHo.Value,
                    MaPhuongTien = model.MaPhuongTien,
                    NgayDangKy = today,
                    NgayBatDau = startDate,
                    NgayHetHan = endDate,
                    MaCuDanYeuCau = maCuDan,
                    GiaMoiThang = rate,
                    SoThangTinhPhi = model.SoThang,
                    VuotDinhMuc = false,
                    TrangThai = "CHO_DUYET", // Theo tài liệu: Cư dân đăng ký tạo bản ghi ở trạng thái CHO_DUYET
                    GhiChu = string.IsNullOrWhiteSpace(model.GhiChu) 
                        ? $"Cư dân {cuDan.HoTen} gửi yêu cầu cấp vé tháng ({model.SoThang} tháng)" 
                        : model.GhiChu.Trim()
                };

                _context.TheXeThangs.Add(theXe);
                await _context.SaveChangesAsync();

                var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaCuDan == maCuDan);
                await GhiNhatKyAsync(user?.MaNguoiDung, "DANG_KY_VE_THANG", 
                    $"Cư dân {cuDan.HoTen} gửi yêu cầu cấp vé tháng mới cho xe {phuongTien.BienSo} (Từ {startDate} đến {endDate}) - Trạng thái: CHO_DUYET.");

                await transaction.CommitAsync();
                return (true, "Gửi yêu cầu đăng ký vé tháng thành công! Vui lòng chờ Ban Quản Trị xác nhận.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi đăng ký vé tháng: " + ex.Message);
            }
        }

        public async Task<GiaHanTheXeThangViewModel?> GetTheXeForGiaHanAsync(int maCuDan, int maThe)
        {
            var vehicleIds = await _context.CuDanPhuongTiens
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien.HasValue)
                .Select(cp => cp.MaPhuongTien!.Value)
                .ToListAsync();

            var ticket = await _context.TheXeThangs
                .Include(t => t.MaPhuongTienNavigation)
                    .ThenInclude(p => p!.MaLoaiXeNavigation)
                .FirstOrDefaultAsync(t => t.MaThe == maThe && t.MaPhuongTien.HasValue && vehicleIds.Contains(t.MaPhuongTien.Value));

            if (ticket?.TrangThai == null || !MonthlyPassRules.Approved.Contains(ticket.TrangThai) ||
                ticket.MaPhuongTienNavigation?.TrangThai != "HOAT_DONG") return null;

            return new GiaHanTheXeThangViewModel
            {
                MaThe = ticket.MaThe,
                BienSo = ticket.MaPhuongTienNavigation.BienSo,
                TenLoaiXe = ticket.MaPhuongTienNavigation.MaLoaiXeNavigation?.TenLoaiXe,
                NgayHetHanHienTai = ticket.NgayHetHan,
                GiaMoiThang = ticket.MaPhuongTienNavigation.MaLoaiXeNavigation?.GiaVeThang,
                SoThangGiaHan = 1
            };
        }

        public async Task<(bool Success, string Message)> GiaHanTheXeThangAsync(int maCuDan, GiaHanTheXeThangViewModel model)
        {
            var vehicleIds = await _context.CuDanPhuongTiens
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien.HasValue)
                .Select(cp => cp.MaPhuongTien!.Value)
                .ToListAsync();

            var oldTicket = await _context.TheXeThangs
                .Include(t => t.MaPhuongTienNavigation).ThenInclude(p => p!.MaLoaiXeNavigation)
                .FirstOrDefaultAsync(t => t.MaThe == model.MaThe && t.MaPhuongTien.HasValue && vehicleIds.Contains(t.MaPhuongTien.Value));

            if (oldTicket == null || !oldTicket.MaCanHo.HasValue || !oldTicket.MaPhuongTien.HasValue)
            {
                return (false, "Không tìm thấy vé tháng cần gia hạn hoặc bạn không có quyền thao tác.");
            }

            if (oldTicket.TrangThai == null || !MonthlyPassRules.Approved.Contains(oldTicket.TrangThai) ||
                oldTicket.MaPhuongTienNavigation?.TrangThai != "HOAT_DONG")
                return (false, "Chỉ gia hạn vé đã duyệt của phương tiện đang hoạt động.");
            if (oldTicket.MaPhuongTienNavigation.MaLoaiXeNavigation?.GiaVeThang is not decimal rate)
                return (false, "Loại xe này chưa được cấu hình giá vé tháng.");
            if (oldTicket.NgayHetHan?.Year >= 9998 || model.SoThangGiaHan is < 1 or > 12)
                return (false, "Thời hạn gia hạn không hợp lệ.");

            var today = DateOnly.FromDateTime(DateTime.Today);
            var startDate = MonthlyPassRules.RenewalStart(oldTicket.NgayHetHan, today);
            var endDate = MonthlyPassRules.EndDate(startDate, model.SoThangGiaHan);

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await MonthlyPassRules.OverlapsAsync(_context, oldTicket.MaPhuongTien, startDate, endDate))
                return (false, "Đã có kỳ vé hoặc yêu cầu gia hạn trùng thời gian.");

            try
            {
                // Tạo kỳ vé tháng mới để bảo lưu lịch sử kỳ cũ (theo tài liệu: không ghi đè làm mất lịch sử kỳ cũ)
                var newTicket = new TheXeThang
                {
                    MaCanHo = oldTicket.MaCanHo,
                    MaPhuongTien = oldTicket.MaPhuongTien,
                    NgayDangKy = today,
                    NgayBatDau = startDate,
                    NgayHetHan = endDate,
                    MaCuDanYeuCau = maCuDan,
                    GiaMoiThang = rate,
                    SoThangTinhPhi = model.SoThangGiaHan,
                    VuotDinhMuc = oldTicket.VuotDinhMuc,
                    TrangThai = "CHO_DUYET", // Trạng thái chờ duyệt
                    GhiChu = model.GhiChu?.Trim() ?? $"Gia hạn từ vé #{oldTicket.MaThe}."
                };

                _context.TheXeThangs.Add(newTicket);
                await _context.SaveChangesAsync();

                var user = await _context.NguoiDungs.FirstOrDefaultAsync(u => u.MaCuDan == maCuDan);
                await GhiNhatKyAsync(user?.MaNguoiDung, "GIA_HAN_VE_THANG", 
                    $"Cư dân gửi yêu cầu gia hạn vé tháng #{oldTicket.MaThe} cho xe {oldTicket.MaPhuongTienNavigation?.BienSo} thêm {model.SoThangGiaHan} tháng (Kỳ mới: #{newTicket.MaThe} từ {startDate} đến {endDate}).");

                await transaction.CommitAsync();
                return (true, $"Gửi yêu cầu gia hạn vé tháng thành công! Kỳ mới ({startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}) đang chờ Ban Quản Trị phê duyệt.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi gia hạn vé tháng: " + ex.Message);
            }
        }

        #endregion

        #region 4. Lịch sử gửi xe & Thanh toán

        public async Task<List<LuotGuiXeCuDanViewModel>> GetLichSuGuiXeAsync(int maCuDan, string? bienSo = null, DateTime? tuNgay = null, DateTime? denNgay = null)
        {
            var vehicleIds = await _context.CuDanPhuongTiens
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien.HasValue)
                .Select(cp => cp.MaPhuongTien!.Value)
                .ToListAsync();

            if (!vehicleIds.Any()) return new List<LuotGuiXeCuDanViewModel>();

            var query = _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Where(l => l.MaPhuongTien.HasValue && vehicleIds.Contains(l.MaPhuongTien.Value));

            if (!string.IsNullOrWhiteSpace(bienSo))
            {
                string clean = ChuanHoaBienSo(bienSo);
                query = query.Where(l => (l.BienSoVao != null && l.BienSoVao.Contains(clean)) || 
                                         (l.BienSoRa != null && l.BienSoRa.Contains(clean)));
            }

            if (tuNgay.HasValue)
            {
                query = query.Where(l => l.ThoiGianVao >= tuNgay.Value);
            }

            if (denNgay.HasValue)
            {
                // Cuối ngày
                var end = denNgay.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(l => l.ThoiGianVao <= end);
            }

            var list = await query
                .OrderByDescending(l => l.ThoiGianVao)
                .Take(100)
                .ToListAsync();

            return list.Select(l => new LuotGuiXeCuDanViewModel
            {
                MaLuotGui = l.MaLuotGui,
                MaPhuongTien = l.MaPhuongTien,
                BienSoVao = l.BienSoVao,
                BienSoRa = l.BienSoRa,
                TenLoaiXe = l.MaLoaiXeNavigation?.TenLoaiXe,
                LoaiVe = l.LoaiVe,
                ThoiGianVao = l.ThoiGianVao,
                ThoiGianRa = l.ThoiGianRa,
                AnhXeVao = l.AnhXeVao,
                AnhXeRa = l.AnhXeRa,
                TienThanhToan = l.TienThanhToan,
                TrangThaiThanhToan = l.TrangThaiThanhToan,
                TrangThaiLuot = l.TrangThaiLuot
            }).ToList();
        }

        public async Task<List<ThanhToanCuDanViewModel>> GetLichSuThanhToanAsync(int maCuDan)
        {
            var vehicleIds = await _context.CuDanPhuongTiens
                .Where(cp => cp.MaCuDan == maCuDan && cp.MaPhuongTien.HasValue)
                .Select(cp => cp.MaPhuongTien!.Value)
                .ToListAsync();

            if (!vehicleIds.Any()) return new List<ThanhToanCuDanViewModel>();

            var payments = await _context.ThanhToans
                .Include(t => t.MaLuotGuiNavigation)
                .Where(t => t.MaLuotGuiNavigation != null 
                            && t.MaLuotGuiNavigation.MaPhuongTien.HasValue 
                            && vehicleIds.Contains(t.MaLuotGuiNavigation.MaPhuongTien.Value))
                .OrderByDescending(t => t.ThoiGianThanhToan)
                .Take(100)
                .ToListAsync();

            return payments.Select(t => new ThanhToanCuDanViewModel
            {
                MaThanhToan = t.MaThanhToan,
                MaLuotGui = t.MaLuotGui,
                BienSo = t.MaLuotGuiNavigation?.BienSoRa ?? t.MaLuotGuiNavigation?.BienSoVao,
                SoTien = t.SoTien,
                PhuongThucThanhToan = t.PhuongThucThanhToan,
                ThoiGianThanhToan = t.ThoiGianThanhToan,
                MaGiaoDich = t.MaGiaoDich,
                TrangThaiThanhToan = t.TrangThaiThanhToan,
                GhiChu = t.GhiChu
            }).ToList();
        }

        public async Task<LichSuTongHopCuDanViewModel> GetLichSuTongHopAsync(int maCuDan)
        {
            var luotGui = await GetLichSuGuiXeAsync(maCuDan);
            var thanhToan = await GetLichSuThanhToanAsync(maCuDan);

            return new LichSuTongHopCuDanViewModel
            {
                DanhSachLuotGui = luotGui,
                DanhSachThanhToan = thanhToan
            };
        }

        #endregion
    }
}
