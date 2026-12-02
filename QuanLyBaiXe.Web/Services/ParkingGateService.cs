using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Services
{
    public class ParkingGateService : IParkingGateService
    {
        private readonly QuanLyBaiXeContext _context;
        private readonly IPricingService _pricingService;
        private readonly IAlertService _alertService;

        private const double AI_CONFIDENCE_THRESHOLD = 0.85;
        private const double MixedLaneConfidenceThreshold = 0.90;
        private const string CarParkFullMessage = "Bãi đã hết chỗ ô tô. Barrier vẫn đóng.";

        public ParkingGateService(
            QuanLyBaiXeContext context,
            IPricingService pricingService,
            IAlertService alertService)
        {
            _context = context;
            _pricingService = pricingService;
            _alertService = alertService;
        }

        public string ChuanHoaBienSo(string bienSo)
        {
            if (string.IsNullOrWhiteSpace(bienSo)) return string.Empty;
            string normalized = bienSo.ToUpper().Trim();
            return Regex.Replace(normalized, @"[\s\.\-]+", "");
        }

        private async Task<(LanXe? Lan, string? Error)> ValidateLaneAsync(int maLan, string huong, int? maCamera)
        {
            var lan = await _context.LanXes.AsNoTracking()
                .SingleOrDefaultAsync(l => l.MaLan == maLan && l.Huong == huong);
            if (lan == null)
                return (null, "Vui lòng chọn làn thuộc đúng cổng.");

            if (maCamera.HasValue && !await _context.Cameras.AnyAsync(c =>
                c.MaCamera == maCamera && c.MaLan == maLan && c.LoaiCamera == huong && c.TrangThai == "HOAT_DONG"))
                return (null, "Camera đã chọn không hoạt động hoặc không thuộc làn này.");

            return (lan, null);
        }

        private static string WrongLane(LanXe lan) =>
            $"Loại xe không phù hợp với {lan.TenLan.ToLowerInvariant()}. Vui lòng chuyển xe sang làn đúng.";

        private static int? GetSessionVehicleType(LuotGuiXe luotGui) =>
            luotGui.MaLoaiXe ?? luotGui.MaPhuongTienNavigation?.MaLoaiXe;

        private static bool HasReliablePlate(LanXe lane, double confidence) =>
            lane.LaLanTongHop ? confidence > MixedLaneConfidenceThreshold : confidence >= AI_CONFIDENCE_THRESHOLD;

        private async Task<LoaiXe?> FindMixedVehicleTypeAsync(int? maLoaiXe) =>
            maLoaiXe.HasValue
                ? await _context.LoaiXes.AsNoTracking().SingleOrDefaultAsync(l => l.MaLoaiXe == maLoaiXe)
                : null;

        private IQueryable<LuotGuiXe> ParkedVehiclesOfType(int vehicleType) =>
            _context.LuotGuiXes.Where(l => l.TrangThaiLuot == "TRONG_BAI" &&
                (l.MaLoaiXe ?? l.MaPhuongTienNavigation!.MaLoaiXe) == vehicleType);

        private async Task<bool> IsCarParkFullAsync(int vehicleType, bool lockCapacity = false)
        {
            // Giữ khóa trên cùng dòng sức chứa đến khi ghi lượt gửi xong ở mọi làn vào.
            var types = lockCapacity
                ? _context.LoaiXes.FromSqlInterpolated($"""
                    SELECT * FROM dbo.LoaiXe WITH (UPDLOCK, HOLDLOCK)
                    WHERE MaLoaiXe = {vehicleType} AND NhomGiamSat = {LoaiXe.NhomOTo}
                    """)
                : _context.LoaiXes.Where(l => l.MaLoaiXe == vehicleType && l.NhomGiamSat == LoaiXe.NhomOTo);
            int? capacity = await types.AsNoTracking().Select(l => l.SoChoToiDa).SingleOrDefaultAsync();
            return capacity is int limit && await ParkedVehiclesOfType(vehicleType).CountAsync() >= limit;
        }

        public async Task<SucChuaBaiXe> GetParkingOccupancyAsync()
        {
            var counts = await _context.LoaiXes.AsNoTracking()
                .Where(type => type.NhomGiamSat == LoaiXe.NhomOTo || type.NhomGiamSat == LoaiXe.NhomXeMay)
                .Select(type => new
                {
                    type.NhomGiamSat,
                    type.SoChoToiDa,
                    DangGui = _context.LuotGuiXes.Count(l => l.TrangThaiLuot == "TRONG_BAI" &&
                        (l.MaLoaiXe ?? l.MaPhuongTienNavigation!.MaLoaiXe) == type.MaLoaiXe)
                }).ToListAsync();
            var cars = counts.SingleOrDefault(c => c.NhomGiamSat == LoaiXe.NhomOTo);
            var motorcycles = counts.SingleOrDefault(c => c.NhomGiamSat == LoaiXe.NhomXeMay);
            return new SucChuaBaiXe(cars?.DangGui ?? 0, cars?.SoChoToiDa, motorcycles?.DangGui ?? 0);
        }

        private void ApplyPlate(PhanTichCongViewModel model)
        {
            bool hasManualPlate = !string.IsNullOrWhiteSpace(model.BienSoNhap);
            string plate = ChuanHoaBienSo((hasManualPlate ? model.BienSoNhap : model.Anh?.BienSoOcr) ?? "");
            model.BienSoNhanDang = plate.Length is > 0 and <= 30 ? plate : null;
            model.DoTinCayBienSo = hasManualPlate ? 1.0 : model.Anh is { Loi: null } anh ? anh.DoTinCay : 0.0;
        }

        private void SaveRecognition(AnhNhanDang? anh, int maLuotGui, int? maCamera, bool laCongRa, bool daXacNhanThuCong, DateTime time)
        {
            if (anh == null || (string.IsNullOrWhiteSpace(anh.BienSoOcr) && anh.AnhBienSo == null))
                return;

            _context.KetQuaNhanDangs.Add(new KetQuaNhanDang
            {
                MaLuotGui = maLuotGui,
                MaCamera = maCamera,
                LoaiNhanDang = laCongRa ? "BIEN_SO_RA" : "BIEN_SO",
                GiaTriNhanDang = anh.BienSoOcr,
                DoTinCay = anh.DoTinCay,
                DuongDanAnh = anh.AnhBienSo,
                KetQuaXacThuc = daXacNhanThuCong ? "XAC_NHAN_THU_CONG" : "HOP_LE",
                ThoiGianNhanDang = time
            });
        }

        #region 1. CỔNG VÀO (ENTRY GATE)

        public async Task<CongVaoViewModel> AnalyzeEntryAsync(
            AnhNhanDang? anh, string? inputPlate, int maLan, int? maCamera, int? maLoaiXeChon = null)
        {
            var vm = new CongVaoViewModel
            {
                Anh = anh,
                MaLan = maLan,
                BienSoNhap = inputPlate,
                MaCamera = maCamera,
                MaLoaiXeChon = maLoaiXeChon,
                DaPhanTich = true
            };

            var (lan, error) = await ValidateLaneAsync(maLan, LanXe.CongVao, maCamera);
            if (lan == null)
            {
                vm.LyDoCanhBao = error;
                return vm;
            }
            ApplyPlate(vm);
            string? detectedPlate = vm.BienSoNhanDang;

            if (string.IsNullOrEmpty(detectedPlate))
            {
                vm.DuDieuKienTuDong = false;
                vm.LyDoCanhBao = anh?.Loi ?? "Hãy chụp ảnh hoặc nhập biển số xe.";
                return vm;
            }

            // 2. Tìm kiếm thông tin phương tiện trong DB
            var vehicle = await _context.PhuongTiens
                .Include(p => p.MaLoaiXeNavigation)
                .Include(p => p.CuDanPhuongTiens)
                    .ThenInclude(cp => cp.MaCuDanNavigation)
                        .ThenInclude(c => c!.MaCanHoNavigation)
                .FirstOrDefaultAsync(p => p.BienSo == detectedPlate);

            if (vehicle != null)
            {
                vm.TimThayPhuongTien = true;
                vm.MaPhuongTien = vehicle.MaPhuongTien;
                vm.TenLoaiXe = vehicle.MaLoaiXeNavigation?.TenLoaiXe;
                vm.HangXe = vehicle.HangXe;
                vm.MauXe = vehicle.MauXe;
                if (vehicle.MaLoaiXe is int registeredType && !lan.ChapNhanLoaiXe(registeredType))
                {
                    vm.SaiLan = true;
                    vm.LyDoCanhBao = WrongLane(lan);
                    return vm;
                }

                var ownerLink = vehicle.CuDanPhuongTiens.FirstOrDefault();
                if (ownerLink?.MaCuDanNavigation != null)
                {
                    var cdan = ownerLink.MaCuDanNavigation;
                    vm.ThongTinChuXe = $"{cdan.HoTen} ({ownerLink.MoiQuanHe})";
                    if (cdan.MaCanHoNavigation != null)
                    {
                        vm.PhongCanHo = $"P.{cdan.MaCanHoNavigation.SoCanHo} ({cdan.MaCanHoNavigation.ToaNha})";
                    }
                }
            }

            // 3. Kiểm tra xem xe này có đang có lượt gửi TRONG_BAI chưa kết thúc không
            var openSession = await _context.LuotGuiXes
                .FirstOrDefaultAsync(l => l.BienSoVao == detectedPlate && l.TrangThaiLuot == "TRONG_BAI");

            if (openSession != null)
            {
                vm.DangCoLuotMo = true;
                vm.MaLuotDangMo = openSession.MaLuotGui;
                vm.DuDieuKienTuDong = false;
                vm.LyDoCanhBao = $"Phương tiện biển số '{detectedPlate}' đang có lượt gửi #{openSession.MaLuotGui} chưa kết thúc trong bãi.";

                // Tự động phát sinh CanhBao XE_DANG_CO_LUOT_MO
                await _alertService.CreateAlertAsync(
                    "XE_DANG_CO_LUOT_MO",
                    $"Xe biển số {detectedPlate} vào cổng nhưng đang có lượt gửi #{openSession.MaLuotGui} chưa hoàn tất.",
                    "CANH_BAO",
                    openSession.MaLuotGui);

                return vm;
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            var activeTicket = vehicle?.TrangThai != "HOAT_DONG" ? null :
                await MonthlyPassRules.FindCurrentAsync(_context, vehicle.MaPhuongTien, today);
            if (activeTicket != null)
            {
                vm.CoTheXeThang = true;
                vm.MaThe = activeTicket.MaThe;
                vm.TrangThaiThe = "DANG_HIEU_LUC";
                vm.NgayHetHanThe = activeTicket.NgayHetHan;
            }

            int? entryVehicleType = lan.MaLoaiXe;
            if (lan.LaLanTongHop)
            {
                var type = await FindMixedVehicleTypeAsync(vehicle?.MaLoaiXe ?? anh?.MaLoaiXeAi ?? maLoaiXeChon);
                if (type == null)
                {
                    vm.LyDoCanhBao = "Chưa xác định được loại xe. Hãy chọn loại xe rồi kiểm tra lại.";
                    return vm;
                }
                vm.TenLoaiXe = type.TenLoaiXe;
                entryVehicleType = type.MaLoaiXe;
            }
            if (entryVehicleType is int typeId && await IsCarParkFullAsync(typeId))
            {
                vm.HetChoOTo = true;
                vm.LyDoCanhBao = CarParkFullMessage;
                return vm;
            }

            // Quyết định cho xe vào theo biển số và vé tháng.
            bool aiConfident = HasReliablePlate(lan, vm.DoTinCayBienSo);

            if (aiConfident && !vm.DangCoLuotMo)
            {
                vm.DuDieuKienTuDong = true;
                vm.LyDoCanhBao = null;
            }
            else
            {
                vm.DuDieuKienTuDong = false;
                var reasons = new List<string>();
                if (!aiConfident)
                    reasons.Add(lan.LaLanTongHop
                        ? "Độ tin cậy biển số phải trên 90%."
                        : $"Độ tin cậy biển số thấp ({vm.DoTinCayBienSo:P0} < 85%)");
                vm.LyDoCanhBao = string.Join("; ", reasons);
            }

            return vm;
        }

        public async Task<(bool Success, string Message, LuotGuiXe? LuotGui)> ConfirmEntryAsync(CongVaoViewModel model, int maBaoVe)
        {
            string cleanPlate = ChuanHoaBienSo(model.BienSoNhanDang ?? "");
            if (string.IsNullOrEmpty(cleanPlate))
            {
                return (false, "Biển số xe không hợp lệ.", null);
            }

            var (lan, error) = await ValidateLaneAsync(model.MaLan, LanXe.CongVao, model.MaCamera);
            if (lan == null)
                return (false, error!, null);

            var vehicle = await _context.PhuongTiens.FirstOrDefaultAsync(p => p.BienSo == cleanPlate);
            if (vehicle?.MaLoaiXe is int vehicleType && !lan.ChapNhanLoaiXe(vehicleType))
                return (false, WrongLane(lan), null);
            var entryVehicleType = lan.MaLoaiXe ??
                (await FindMixedVehicleTypeAsync(vehicle?.MaLoaiXe ?? model.Anh?.MaLoaiXeAi ?? model.MaLoaiXeChon))?.MaLoaiXe;
            if (entryVehicleType == null)
                return (false, "Cần xác định loại xe trước khi ghi nhận xe vào.", null);

            // Kiểm tra chống trùng lượt gửi đang mở
            var hasOpen = await _context.LuotGuiXes.AnyAsync(l => l.BienSoVao == cleanPlate && l.TrangThaiLuot == "TRONG_BAI");
            if (hasOpen)
            {
                return (false, $"Xe biển số '{cleanPlate}' đang có lượt gửi chưa hoàn tất trong bãi.", null);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                if (await IsCarParkFullAsync(entryVehicleType.Value, lockCapacity: true))
                    return (false, CarParkFullMessage, null);
                var now = DateTime.Now;
                var activeTicket = vehicle?.TrangThai != "HOAT_DONG" ? null :
                    await MonthlyPassRules.FindCurrentAsync(_context, vehicle.MaPhuongTien, DateOnly.FromDateTime(now));
                string loaiVe = activeTicket != null ? "VE_THANG" : "VE_LUOT";

                var luotGui = new LuotGuiXe
                {
                    MaThe = activeTicket?.MaThe,
                    MaPhuongTien = vehicle?.MaPhuongTien,
                    MaLoaiXe = entryVehicleType,
                    MaLanVao = lan.MaLan,
                    LoaiVe = loaiVe,
                    BienSoVao = cleanPlate,
                    AnhXeVao = model.Anh?.AnhGoc,
                    ThoiGianVao = now,
                    MaBaoVeVao = maBaoVe,
                    MaCameraVao = model.MaCamera,
                    PhuongThucXacThucVao = model.BienSoNhap == null ? "TU_DONG_AI" : "NHAP_BIEN_SO",
                    TrangThaiLuot = "TRONG_BAI",
                    TrangThaiThanhToan = loaiVe == "VE_THANG" ? "DA_THANH_TOAN" : "CHUA_THANH_TOAN",
                    TienThanhToan = 0m
                };

                _context.LuotGuiXes.Add(luotGui);
                await _context.SaveChangesAsync();

                SaveRecognition(model.Anh, luotGui.MaLuotGui, model.MaCamera, false, model.BienSoNhap != null, now);

                // Ghi nhật ký
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = maBaoVe,
                    HanhDong = "XE_VAO",
                    MoTaChiTiet = $"Xe {cleanPlate} ({loaiVe}) vào bãi tại lượt #{luotGui.MaLuotGui}. Barrier mở tự động.",
                    ThoiGianTao = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, $"Xe biển số {cleanPlate} ({loaiVe}) đã được ghi nhận vào bãi thành công. Barrier MỞ!", luotGui);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 } sqlError &&
                sqlError.Message.Contains("UX_LuotGuiXe_BienSoTrongBai", StringComparison.Ordinal))
            {
                await transaction.RollbackAsync();
                return (false, $"Xe biển số '{cleanPlate}' vừa được ghi nhận ở làn khác.", null);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi tạo lượt gửi xe vào: " + ex.Message, null);
            }
        }

        public async Task<(bool Success, string Message, LuotGuiXe? LuotGui)> ForceEntryAsync(XacNhanThuCongViewModel model, int maBaoVe)
        {
            if (string.IsNullOrWhiteSpace(model.LyDoMoTay))
            {
                return (false, "Bắt buộc phải nhập lý do khi mở cổng thủ công.", null);
            }

            string cleanPlate = ChuanHoaBienSo(model.BienSoXacNhan);
            if (string.IsNullOrEmpty(cleanPlate))
            {
                return (false, "Biển số xác nhận không hợp lệ.", null);
            }

            var (lan, error) = await ValidateLaneAsync(model.MaLan, LanXe.CongVao, model.MaCamera);
            if (lan == null)
                return (false, error!, null);

            if (await _context.LuotGuiXes.AnyAsync(l => l.BienSoVao == cleanPlate && l.TrangThaiLuot == "TRONG_BAI"))
                return (false, $"Xe biển số '{cleanPlate}' đang có lượt gửi chưa hoàn tất trong bãi.", null);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var now = DateTime.Now;

                // Tìm xem có xe trong hệ thống không
                var vehicle = await _context.PhuongTiens
                    .FirstOrDefaultAsync(p => p.BienSo == cleanPlate);

                if (vehicle?.MaLoaiXe is int vehicleType && !lan.ChapNhanLoaiXe(vehicleType))
                    return (false, WrongLane(lan), null);
                var entryVehicleType = lan.MaLoaiXe ??
                    (await FindMixedVehicleTypeAsync(vehicle?.MaLoaiXe ?? model.Anh?.MaLoaiXeAi ?? model.MaLoaiXeChon))?.MaLoaiXe;
                if (entryVehicleType == null)
                    return (false, "Cần xác định loại xe trước khi ghi nhận xe vào.", null);
                if (await IsCarParkFullAsync(entryVehicleType.Value, lockCapacity: true))
                    return (false, CarParkFullMessage, null);

                var activeTicket = vehicle?.TrangThai != "HOAT_DONG" ? null :
                    await MonthlyPassRules.FindCurrentAsync(_context, vehicle.MaPhuongTien, DateOnly.FromDateTime(now));
                string loaiVe = activeTicket != null ? "VE_THANG" : "VE_LUOT";

                var luotGui = new LuotGuiXe
                {
                    MaThe = activeTicket?.MaThe,
                    MaPhuongTien = vehicle?.MaPhuongTien,
                    MaLoaiXe = entryVehicleType,
                    MaLanVao = lan.MaLan,
                    MaCameraVao = model.MaCamera,
                    LoaiVe = loaiVe,
                    BienSoVao = cleanPlate,
                    AnhXeVao = model.Anh?.AnhGoc,
                    ThoiGianVao = now,
                    MaBaoVeVao = maBaoVe,
                    PhuongThucXacThucVao = "XAC_NHAN_THU_CONG",
                    LyDoMoTay = model.LyDoMoTay,
                    TrangThaiLuot = "TRONG_BAI",
                    TrangThaiThanhToan = loaiVe == "VE_THANG" ? "DA_THANH_TOAN" : "CHUA_THANH_TOAN",
                    TienThanhToan = 0m
                };

                _context.LuotGuiXes.Add(luotGui);
                await _context.SaveChangesAsync();

                SaveRecognition(model.Anh, luotGui.MaLuotGui, model.MaCamera, false, true, now);

                // Tạo cảnh báo xử lý ngoại lệ
                await _alertService.CreateAlertAsync(
                    "MO_CONG_THU_CONG",
                    $"Bảo vệ mở cổng vào thủ công cho xe {cleanPlate}. Lý do: {model.LyDoMoTay}",
                    "THONG_TIN",
                    luotGui.MaLuotGui);

                // Ghi nhật ký
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = maBaoVe,
                    HanhDong = "MO_CONG_THU_CONG",
                    MoTaChiTiet = $"Mở barrier vào thủ công cho xe {cleanPlate} (#{luotGui.MaLuotGui}). Lý do: {model.LyDoMoTay}",
                    ThoiGianTao = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, $"Đã xác nhận cho xe {cleanPlate} vào bãi thủ công. Barrier MỞ!", luotGui);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 } sqlError &&
                sqlError.Message.Contains("UX_LuotGuiXe_BienSoTrongBai", StringComparison.Ordinal))
            {
                await transaction.RollbackAsync();
                return (false, $"Xe biển số '{cleanPlate}' vừa được ghi nhận ở làn khác.", null);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi xác nhận thủ công vào: " + ex.Message, null);
            }
        }

        #endregion

        #region 2. CỔNG RA (EXIT GATE)

        public async Task<CongRaViewModel> AnalyzeExitAsync(
            AnhNhanDang? anh, string? inputPlate, int maLan, int? maCamera)
        {
            var vm = new CongRaViewModel
            {
                Anh = anh,
                MaCamera = maCamera,
                MaLan = maLan,
                BienSoNhap = inputPlate,
                DaPhanTich = true,
                ThoiGianRa = DateTime.Now
            };

            var (lan, error) = await ValidateLaneAsync(maLan, LanXe.CongRa, maCamera);
            if (lan == null)
            {
                vm.LyDoCanhBao = error;
                return vm;
            }

            ApplyPlate(vm);
            string? detectedPlate = vm.BienSoNhanDang;

            if (string.IsNullOrEmpty(detectedPlate))
            {
                vm.DuDieuKienTuDong = false;
                vm.LyDoCanhBao = anh?.Loi ?? "Hãy chụp ảnh hoặc nhập biển số xe.";
                return vm;
            }

            // Tìm lượt gửi đang mở TRONG_BAI theo biển số
            var luotGui = await _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaTheNavigation)
                .Include(l => l.MaPhuongTienNavigation)
                    .ThenInclude(p => p!.MaLoaiXeNavigation)
                .Where(l => l.TrangThaiLuot == "TRONG_BAI")
                .Where(l => l.BienSoVao == detectedPlate || (l.BienSoRa != null && l.BienSoRa == detectedPlate))
                .OrderByDescending(l => l.ThoiGianVao)
                .FirstOrDefaultAsync();

            if (luotGui == null)
            {
                vm.TimThayLuotTrongBai = false;
                vm.DuDieuKienTuDong = false;
                vm.LyDoCanhBao = $"Không tìm thấy thông tin lượt xe '{detectedPlate}' đang gửi trong bãi.";

                // Tự động tạo cảnh báo
                await _alertService.CreateAlertAsync(
                    "KHONG_TIM_THAY_LUOT_GUI",
                    $"Xe ra biển số {detectedPlate} nhưng không có dữ liệu lượt vào trong bãi.",
                    "CANH_BAO");

                return vm;
            }

            vm.TimThayLuotTrongBai = true;
            vm.MaLuotGui = luotGui.MaLuotGui;
            vm.LoaiVe = luotGui.LoaiVe;
            vm.BienSoVao = luotGui.BienSoVao;
            vm.AnhXeVaoUrl = luotGui.AnhXeVao;
            vm.ThoiGianVao = luotGui.ThoiGianVao;
            vm.TenLoaiXe = luotGui.MaLoaiXeNavigation?.TenLoaiXe ??
                luotGui.MaPhuongTienNavigation?.MaLoaiXeNavigation?.TenLoaiXe;
            vm.TrangThaiThanhToan = luotGui.TrangThaiThanhToan;

            int? storedVehicleType = GetSessionVehicleType(luotGui);
            if (storedVehicleType is not int vehicleType || !lan.ChapNhanLoaiXe(vehicleType))
            {
                vm.SaiLan = storedVehicleType.HasValue;
                vm.LyDoCanhBao = vm.SaiLan
                    ? WrongLane(lan)
                    : "Lượt cũ chưa có loại xe. Hãy xác nhận loại xe thủ công.";
                return vm;
            }

            // Đối chiếu biển số vào và ra
            vm.KhopBienSoVaoRa = (ChuanHoaBienSo(luotGui.BienSoVao ?? "") == detectedPlate);
            if (!vm.KhopBienSoVaoRa)
            {
                await _alertService.CreateAlertAsync(
                    "BIEN_SO_KHONG_KHOP",
                    $"Lượt #{luotGui.MaLuotGui}: Biển số vào '{luotGui.BienSoVao}' khác biển số ra nhận dạng '{detectedPlate}'.",
                    "NGUY_HIEM",
                    luotGui.MaLuotGui);
            }

            // Tính tiền
            if (luotGui.LoaiVe == "VE_THANG")
            {
                vm.SoTienCanThanhToan = 0m;
                vm.ChiTietTinhTien = "Phương tiện sử dụng vé tháng - Miễn phí lượt.";
                vm.TrangThaiThanhToan = "DA_THANH_TOAN";
            }
            else if (luotGui.TrangThaiThanhToan == "DA_THANH_TOAN")
            {
                vm.SoTienCanThanhToan = luotGui.TienThanhToan ?? 0m;
                vm.ChiTietTinhTien = "Số tiền đã ghi nhận cho lượt gửi.";
            }
            else
            {
                var fee = await _pricingService.CalculateFeeAsync(vehicleType, luotGui.ThoiGianVao ?? vm.ThoiGianRa.Value, vm.ThoiGianRa.Value);
                if (fee == null)
                {
                    vm.LyDoCanhBao = "Chưa có cấu hình giá phù hợp với loại xe của làn này.";
                    return vm;
                }

                vm.SoTienCanThanhToan = fee.TotalFee;
                vm.ChiTietTinhTien = $"{fee.RuleDescription} (Thời gian gửi: {fee.TotalHours} giờ)";
            }

            bool aiConfident = HasReliablePlate(lan, vm.DoTinCayBienSo);
            bool isPaid = vm.LoaiVe == "VE_THANG" || vm.TrangThaiThanhToan == "DA_THANH_TOAN" || vm.SoTienCanThanhToan == 0;

            if (aiConfident && vm.KhopBienSoVaoRa && isPaid)
            {
                vm.DuDieuKienTuDong = true;
                vm.LyDoCanhBao = null;
            }
            else
            {
                vm.DuDieuKienTuDong = false;
                var reasons = new List<string>();
                if (!aiConfident) reasons.Add("Độ tin cậy biển số ra thấp");
                if (!vm.KhopBienSoVaoRa) reasons.Add("Biển số ra không khớp biển số vào");
                if (!isPaid) reasons.Add("Chưa thu phí lượt gửi");
                vm.LyDoCanhBao = string.Join("; ", reasons);
            }

            return vm;
        }

        public async Task<(bool Success, string Message)> ConfirmExitAsync(CongRaViewModel model, int maBaoVe)
        {
            if (!model.MaLuotGui.HasValue)
            {
                return (false, "Không tìm thấy mã lượt gửi để hoàn tất.");
            }

            var luotGui = await _context.LuotGuiXes.Include(l => l.MaPhuongTienNavigation)
                .SingleOrDefaultAsync(l => l.MaLuotGui == model.MaLuotGui.Value);
            if (luotGui == null || luotGui.TrangThaiLuot != "TRONG_BAI")
            {
                return (false, "Lượt gửi không hợp lệ hoặc xe đã ra khỏi bãi.");
            }

            var (lan, error) = await ValidateLaneAsync(model.MaLan, LanXe.CongRa, model.MaCamera);
            if (lan == null)
                return (false, error!);
            if (GetSessionVehicleType(luotGui) is not int vehicleType || !lan.ChapNhanLoaiXe(vehicleType))
                return (false, WrongLane(lan));

            var now = DateTime.Now;
            if (luotGui.LoaiVe != "VE_THANG" && luotGui.TrangThaiThanhToan != "DA_THANH_TOAN")
            {
                var fee = await _pricingService.CalculateFeeAsync(vehicleType, luotGui.ThoiGianVao ?? now, now);
                if (fee == null)
                    return (false, "Chưa có cấu hình giá phù hợp với loại xe của làn này.");
                if (fee.TotalFee > 0)
                    return (false, "Lượt gửi xe lượt chưa được ghi nhận thanh toán. Vui lòng thanh toán trước khi mở cổng.");

                luotGui.TienThanhToan = 0m;
                luotGui.TrangThaiThanhToan = "DA_THANH_TOAN";
                luotGui.MaCauHinhRa = fee.MatchedConfigId;
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string cleanPlateRa = ChuanHoaBienSo(model.BienSoNhanDang ?? luotGui.BienSoVao ?? "");

                luotGui.BienSoRa = cleanPlateRa;
                luotGui.AnhXeRa = model.Anh?.AnhGoc;
                luotGui.ThoiGianRa = now;
                luotGui.MaBaoVeRa = maBaoVe;
                luotGui.MaCameraRa = model.MaCamera;
                luotGui.MaLanRa = lan.MaLan;
                luotGui.PhuongThucXacThucRa = model.BienSoNhap == null ? "TU_DONG_AI" : "NHAP_BIEN_SO";
                luotGui.TrangThaiLuot = "DA_RA";

                SaveRecognition(model.Anh, luotGui.MaLuotGui, model.MaCamera, true, model.BienSoNhap != null, now);

                // Ghi nhật ký
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = maBaoVe,
                    HanhDong = "XE_RA",
                    MoTaChiTiet = $"Hoàn tất xe {cleanPlateRa} ra bãi (Lượt #{luotGui.MaLuotGui}). Barrier mở.",
                    ThoiGianTao = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, $"Hoàn tất lượt gửi xe {cleanPlateRa}. Barrier Cổng Ra MỞ!");
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                return (false, "Lượt gửi vừa được cập nhật ở trạm khác. Vui lòng kiểm tra lại.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi hoàn tất xe ra: " + ex.Message);
            }
        }

        public async Task<(bool Success, string Message)> ForceExitAsync(XacNhanThuCongViewModel model, int maBaoVe)
        {
            if (string.IsNullOrWhiteSpace(model.LyDoMoTay))
            {
                return (false, "Bắt buộc phải nhập lý do khi mở cổng ra thủ công.");
            }

            if (!model.MaLuotGui.HasValue)
            {
                return (false, "Vui lòng chọn lượt gửi cần xử lý ra thủ công.");
            }

            var luotGui = await _context.LuotGuiXes.Include(l => l.MaPhuongTienNavigation)
                .SingleOrDefaultAsync(l => l.MaLuotGui == model.MaLuotGui.Value);
            if (luotGui == null || luotGui.TrangThaiLuot != "TRONG_BAI")
                return (false, "Lượt gửi không hợp lệ hoặc xe đã ra khỏi bãi.");

            var (lan, error) = await ValidateLaneAsync(model.MaLan, LanXe.CongRa, model.MaCamera);
            if (lan == null)
                return (false, error!);
            var storedType = GetSessionVehicleType(luotGui);
            if (storedType is int vehicleType && !lan.ChapNhanLoaiXe(vehicleType))
                return (false, WrongLane(lan));
            var exitVehicleType = lan.MaLoaiXe ?? storedType ??
                (await FindMixedVehicleTypeAsync(model.MaLoaiXeChon ?? model.Anh?.MaLoaiXeAi))?.MaLoaiXe;
            if (exitVehicleType == null)
                return (false, "Cần xác định loại xe trước khi ghi nhận xe ra.");

            string cleanPlateRa = ChuanHoaBienSo(model.BienSoXacNhan);
            if (string.IsNullOrEmpty(cleanPlateRa))
                return (false, "Biển số xác nhận không hợp lệ.");

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var now = DateTime.Now;
                luotGui.MaLoaiXe ??= exitVehicleType;
                luotGui.MaLanRa = lan.MaLan;
                luotGui.MaCameraRa = model.MaCamera;
                luotGui.BienSoRa = cleanPlateRa;
                luotGui.AnhXeRa = model.Anh?.AnhGoc;
                luotGui.ThoiGianRa = now;
                luotGui.MaBaoVeRa = maBaoVe;
                luotGui.PhuongThucXacThucRa = "XAC_NHAN_THU_CONG";
                luotGui.LyDoMoTay = model.LyDoMoTay;
                luotGui.TrangThaiLuot = "DA_RA";

                SaveRecognition(model.Anh, luotGui.MaLuotGui, model.MaCamera, true, true, now);

                // Cảnh báo mở cổng thủ công
                await _alertService.CreateAlertAsync(
                    "MO_CONG_THU_CONG_RA",
                    $"Bảo vệ mở cổng ra thủ công cho xe {cleanPlateRa} (Lượt #{luotGui.MaLuotGui}). Lý do: {model.LyDoMoTay}",
                    "CANH_BAO",
                    luotGui.MaLuotGui);

                // Ghi nhật ký
                _context.NhatKyHeThongs.Add(new NhatKyHeThong
                {
                    MaNguoiDung = maBaoVe,
                    HanhDong = "MO_CONG_RA_THU_CONG",
                    MoTaChiTiet = $"Mở barrier ra thủ công cho xe {cleanPlateRa} (Lượt #{luotGui.MaLuotGui}). Lý do: {model.LyDoMoTay}",
                    ThoiGianTao = now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, $"Đã xác nhận cho xe {cleanPlateRa} ra thủ công thành công. Barrier MỞ!");
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                return (false, "Lượt gửi vừa được cập nhật ở trạm khác. Vui lòng kiểm tra lại.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, "Lỗi mở cổng ra thủ công: " + ex.Message);
            }
        }

        #endregion

        #region 3. TRA CỨU & DANH SÁCH

        public async Task<List<LuotGuiXe>> GetVehiclesInParkingAsync()
        {
            return await _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaPhuongTienNavigation)
                .Include(l => l.MaTheNavigation)
                .Include(l => l.LanVao)
                .Where(l => l.TrangThaiLuot == "TRONG_BAI")
                .OrderByDescending(l => l.ThoiGianVao)
                .ToListAsync();
        }

        public async Task<List<LuotGuiXe>> SearchParkingHistoryAsync(string? bienSo, int? maLuot, DateTime? tuNgay, DateTime? denNgay)
        {
            var query = _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaPhuongTienNavigation)
                .Include(l => l.MaTheNavigation)
                .Include(l => l.MaBaoVeVaoNavigation)
                .Include(l => l.MaBaoVeRaNavigation)
                .Include(l => l.LanVao)
                .Include(l => l.LanRa)
                .AsQueryable();

            if (maLuot.HasValue)
            {
                query = query.Where(l => l.MaLuotGui == maLuot.Value);
            }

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
                var end = denNgay.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(l => l.ThoiGianVao <= end);
            }

            return await query
                .OrderByDescending(l => l.ThoiGianVao)
                .Take(100)
                .ToListAsync();
        }

        public async Task<LuotGuiXe?> GetLuotGuiDetailAsync(int maLuotGui)
        {
            return await _context.LuotGuiXes
                .Include(l => l.MaLoaiXeNavigation)
                .Include(l => l.MaPhuongTienNavigation)
                .Include(l => l.MaTheNavigation)
                .Include(l => l.MaBaoVeVaoNavigation)
                .Include(l => l.MaBaoVeRaNavigation)
                .Include(l => l.LanVao)
                .Include(l => l.LanRa)
                .Include(l => l.KetQuaNhanDangs)
                .Include(l => l.ThanhToans)
                .Include(l => l.CanhBaos)
                .FirstOrDefaultAsync(l => l.MaLuotGui == maLuotGui);
        }

        #endregion
    }
}
