using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Web.Services;
using QuanLyBaiXe.Web.ViewModels.BaoVe;

namespace QuanLyBaiXe.Web.Areas.BaoVe.Controllers
{
    [Area("BaoVe")]
    [Authorize(Roles = "BaoVe,Admin")]
    public class GiamSatController : BaoVeBaseController
    {
        private readonly IParkingGateService _gateService;
        private readonly IPaymentService _paymentService;
        private readonly QuanLyBaiXeContext _context;
        private readonly GatePhotoStore _photoStore;
        private readonly IAIService _aiService;
        private readonly IDataProtectionProvider _protection;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly IMemoryCache _captures;
        private readonly ParkingPlateIndex _parkedPlates;
        private readonly ILogger<GiamSatController> _logger;
        private static readonly JsonSerializerOptions StreamJson = new(JsonSerializerDefaults.Web);

        private sealed record CameraReading(
            string Plate, double Confidence, string? VehicleType, byte[] Photo, byte[] Crop, Guid? HoldId = null, byte[]? Still = null);
        private sealed record CameraCapture(int UserId, int LaneId, bool IsEntry, CameraReading Reading);

        public GiamSatController(
            IParkingGateService gateService,
            IPaymentService paymentService,
            QuanLyBaiXeContext context,
            GatePhotoStore photoStore,
            IAIService aiService,
            IDataProtectionProvider protection,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            IMemoryCache captures,
            ParkingPlateIndex parkedPlates,
            ILogger<GiamSatController> logger)
        {
            _gateService = gateService;
            _paymentService = paymentService;
            _context = context;
            _photoStore = photoStore;
            _aiService = aiService;
            _protection = protection;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _captures = captures;
            _parkedPlates = parkedPlates;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            // Màn hình tổng quan trạm trực: hiển thị nhanh camera và xe trong bãi
            ViewBag.XeTrongBai = await _gateService.GetVehiclesInParkingAsync();
            ViewData["SucChuaBaiXe"] = await _gateService.GetParkingOccupancyAsync();
            ViewBag.DanhSachCamera = await _context.Cameras.Where(c => c.TrangThai == "HOAT_DONG").ToListAsync();
            return View(await _context.LanXes.AsNoTracking().OrderBy(l => l.MaLan).ToListAsync());
        }

        #region 1. CỔNG VÀO

        [HttpGet]
        public async Task<IActionResult> CongVao(int? maLan)
        {
            if (!maLan.HasValue)
                return await ChonLanAsync(LanXe.CongVao);

            if (!await LoadLaneAsync(maLan.Value, LanXe.CongVao))
                return NotFound();

            return View(new CongVaoViewModel { MaLan = maLan.Value });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PhanTichVao(CongVaoViewModel model)
        {
            if (!await LoadLaneAsync(model.MaLan, LanXe.CongVao))
                return NotFound();

            if (!ModelState.IsValid)
                return View(nameof(CongVao), model);

            var previous = Restore<CongVaoViewModel>(model.CaptureToken, model.MaLan);
            var anh = await PreparePhotoAsync(model.FileAnhXe, previous?.Anh);
            if (!ModelState.IsValid)
            {
                model.Anh = previous?.Anh;
                return View(nameof(CongVao), model);
            }

            // Ảnh mới luôn được đưa qua OCR, kể cả khi ô nhập tay còn nội dung.
            string? nhapTay = model.FileAnhXe == null ? model.BienSoNhap : null;
            var vm = await _gateService.AnalyzeEntryAsync(anh, nhapTay, model.MaLan, model.MaCamera, model.MaLoaiXeChon);
            if (model.FileAnhXe != null)
                ModelState.Remove(nameof(model.BienSoNhap));
            Sign(vm);
            return View(nameof(CongVao), vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XacNhanChoVao(int maLan, string? captureToken)
        {
            var model = Restore<CongVaoViewModel>(captureToken, maLan);
            if (model == null || !model.DuDieuKienTuDong)
                return BadRequest("Vui lòng phân tích lại trước khi xác nhận xe.");

            var result = await _gateService.ConfirmEntryAsync(model, CurrentUserId);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(CongVao), new { maLan = model.MaLan });
            }

            TempData["SuccessMessage"] = result.Message;
            _parkedPlates.Invalidate();
            TempData[$"BarrierAction_{model.MaLan}"] = "OPEN_ENTRY";
            return RedirectToAction(nameof(CongVao), new { maLan = model.MaLan });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoThuCongVao(XacNhanThuCongViewModel model)
        {
            if (!await LoadLaneAsync(model.MaLan, LanXe.CongVao))
                return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập đầy đủ biển số và lý do mở thủ công.";
                return RedirectToAction(nameof(CongVao), new { maLan = model.MaLan });
            }

            var scan = Restore<CongVaoViewModel>(model.CaptureToken, model.MaLan);
            if (scan == null || scan.SaiLan)
                return BadRequest("Vui lòng phân tích lại trước khi xác nhận thủ công.");

            model.Anh = scan.Anh;
            model.MaCamera = scan.MaCamera;
            var result = await _gateService.ForceEntryAsync(model, CurrentUserId);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(CongVao), new { maLan = model.MaLan });
            }

            TempData["SuccessMessage"] = result.Message;
            _parkedPlates.Invalidate();
            TempData[$"BarrierAction_{model.MaLan}"] = "OPEN_ENTRY_MANUAL";
            return RedirectToAction(nameof(CongVao), new { maLan = model.MaLan });
        }

        #endregion

        #region 2. CỔNG RA

        [HttpGet]
        public async Task<IActionResult> CongRa(int? maLan)
        {
            if (!maLan.HasValue)
                return await ChonLanAsync(LanXe.CongRa);

            if (!await LoadLaneAsync(maLan.Value, LanXe.CongRa))
            {
                // URL của làn tổng hợp vào cũ vẫn mở được trang cổng ra.
                if (!await _context.LanXes.AnyAsync(l => l.MaLan == maLan && l.Huong == LanXe.CongVao && l.MaLoaiXe == null))
                    return NotFound();
                int? mixedExit = await _context.LanXes.Where(l => l.Huong == LanXe.CongRa && l.MaLoaiXe == null)
                    .Select(l => (int?)l.MaLan).SingleOrDefaultAsync();
                return mixedExit.HasValue ? RedirectToAction(nameof(CongRa), new { maLan = mixedExit }) : NotFound();
            }

            string? token = TempData[$"LuotSauThanhToan_{maLan.Value}"] as string;
            var previous = Restore<CongRaViewModel>(token, maLan.Value);
            if (previous == null)
                return View(new CongRaViewModel { MaLan = maLan.Value });

            var model = await _gateService.AnalyzeExitAsync(
                previous.Anh, previous.BienSoNhap, previous.MaLan, previous.MaCamera);
            Sign(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PhanTichRa(CongRaViewModel model)
        {
            if (!await LoadLaneAsync(model.MaLan, LanXe.CongRa))
                return NotFound();

            if (!ModelState.IsValid)
                return View(nameof(CongRa), model);

            var previous = Restore<CongRaViewModel>(model.CaptureToken, model.MaLan);
            var anh = await PreparePhotoAsync(model.FileAnhXe, previous?.Anh);
            if (!ModelState.IsValid)
            {
                model.Anh = previous?.Anh;
                return View(nameof(CongRa), model);
            }

            // Ảnh mới luôn được đưa qua OCR, kể cả khi ô nhập tay còn nội dung.
            string? nhapTay = model.FileAnhXe == null ? model.BienSoNhap : null;
            var vm = await _gateService.AnalyzeExitAsync(anh, nhapTay, model.MaLan, model.MaCamera);
            if (model.FileAnhXe != null)
                ModelState.Remove(nameof(model.BienSoNhap));
            Sign(vm);
            return View(nameof(CongRa), vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XacNhanChoRa(int maLan, string? captureToken)
        {
            var model = Restore<CongRaViewModel>(captureToken, maLan);
            if (model == null || !model.DuDieuKienTuDong)
                return BadRequest("Vui lòng phân tích lại trước khi xác nhận xe.");

            var result = await _gateService.ConfirmExitAsync(model, CurrentUserId);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
                TempData[$"LuotSauThanhToan_{maLan}"] = captureToken;
                return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
            }

            TempData["SuccessMessage"] = result.Message;
            _parkedPlates.Invalidate();
            TempData[$"BarrierAction_{model.MaLan}"] = "OPEN_EXIT";
            return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoThuCongRa(XacNhanThuCongViewModel model)
        {
            if (!await LoadLaneAsync(model.MaLan, LanXe.CongRa))
                return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập đầy đủ thông tin và lý do mở ra thủ công.";
                return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
            }

            var scan = Restore<CongRaViewModel>(model.CaptureToken, model.MaLan);
            if (scan == null || scan.SaiLan || !scan.MaLuotGui.HasValue)
                return BadRequest("Vui lòng phân tích lại trước khi xác nhận thủ công.");

            model.Anh = scan.Anh;
            model.MaCamera = scan.MaCamera;
            model.MaLuotGui = scan.MaLuotGui;
            var result = await _gateService.ForceExitAsync(model, CurrentUserId);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
            }

            TempData["SuccessMessage"] = result.Message;
            _parkedPlates.Invalidate();
            TempData[$"BarrierAction_{model.MaLan}"] = "OPEN_EXIT_MANUAL";
            return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ThanhToanTaiTram(ThanhToanBaoVeViewModel model)
        {
            if (!await LoadLaneAsync(model.MaLan, LanXe.CongRa))
                return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Thông tin thanh toán không hợp lệ.";
                return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
            }

            var scan = Restore<CongRaViewModel>(model.CaptureToken, model.MaLan);
            if (scan == null || scan.SaiLan || !scan.MaLuotGui.HasValue || scan.SoTienCanThanhToan <= 0)
                return BadRequest("Vui lòng phân tích lại trước khi thu phí.");

            model.MaLuotGui = scan.MaLuotGui.Value;
            model.SoTien = scan.SoTienCanThanhToan;
            var result = await _paymentService.ProcessPaymentAsync(model, CurrentUserId);
            TempData[$"LuotSauThanhToan_{model.MaLan}"] = model.CaptureToken;
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
            }
            else
            {
                TempData["SuccessMessage"] = result.Message;
            }

            return RedirectToAction(nameof(CongRa), new { maLan = model.MaLan });
        }

        #endregion

        private async Task<IActionResult> ChonLanAsync(string huong)
        {
            ViewData["Title"] = huong == LanXe.CongVao ? "Chọn làn cổng vào" : "Chọn làn cổng ra";
            return View("ChonLan", await _context.LanXes.AsNoTracking()
                .Where(l => l.Huong == huong).OrderBy(l => l.MaLan).ToListAsync());
        }

        private async Task<bool> LoadLaneAsync(int maLan, string huong)
        {
            var lan = await _context.LanXes.AsNoTracking()
                .SingleOrDefaultAsync(l => l.MaLan == maLan && l.Huong == huong);
            if (lan == null)
                return false;

            ViewBag.Lan = lan;
            ViewData["SucChuaBaiXe"] = await _gateService.GetParkingOccupancyAsync();
            ViewBag.DanhSachCamera = await _context.Cameras.AsNoTracking()
                .Where(c => c.MaLan == maLan && c.LoaiCamera == huong && c.TrangThai == "HOAT_DONG")
                .OrderBy(c => c.TenCamera).ToListAsync();
            if (lan.LaLanTongHop)
                ViewBag.LoaiXeTongHop = await _context.LoaiXes.AsNoTracking().OrderBy(l => l.TenLoaiXe).ToListAsync();
            return true;
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> SucChuaHienTai() =>
            PartialView("_SucChuaBaiXe", await _gateService.GetParkingOccupancyAsync());

        [HttpGet]
        public async Task CameraTongHop(int maLan)
        {
            var lane = await _context.LanXes.AsNoTracking().SingleOrDefaultAsync(l => l.MaLan == maLan);
            if (lane?.LaLanTongHop != true)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            bool isEntry = lane.Huong == LanXe.CongVao;
            string direction = isEntry ? "EntryVideoId" : "ExitVideoId";
            string? videoId = _configuration[$"MixedLane:{direction}"];
            if (videoId == null || !System.Text.RegularExpressions.Regex.IsMatch(videoId, @"\A[A-Za-z0-9_-]{11}\z"))
            {
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            }

            var cancellation = HttpContext.RequestAborted;
            using var client = _httpClientFactory.CreateClient("PythonAIService");
            string streamPath = $"/api/ai/youtube-gate/{videoId}?pause_on_capture=true" + (isEntry ? "&skip_parked=true" : "");
            using var request = new HttpRequestMessage(HttpMethod.Get, streamPath);
            Response.ContentType = "application/x-ndjson; charset=utf-8";
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-Accel-Buffering"] = "no";
            HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();
            var recent = new List<(string Plate, Guid Id)>();
            try
            {
                var initial = await _parkedPlates.GetAsync(cancellation);
                await PublishParkedPlatesAsync(client, initial, cancellation);
                long synchronizedRevision = initial.Revision;
                long nextSync = Environment.TickCount64 + 1000;
                using var upstream = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
                upstream.EnsureSuccessStatusCode();
                await using var body = await upstream.Content.ReadAsStreamAsync(cancellation);
                using var reader = new StreamReader(body);
                while (await reader.ReadLineAsync(cancellation) is { } line)
                {
                    if (Environment.TickCount64 >= nextSync)
                    {
                        var snapshot = await _parkedPlates.GetAsync(cancellation);
                        if (snapshot.Revision != synchronizedRevision)
                        {
                            await PublishParkedPlatesAsync(client, snapshot, cancellation);
                            synchronizedRevision = snapshot.Revision;
                        }
                        nextSync = Environment.TickCount64 + 1000;
                    }
                    using var json = JsonDocument.Parse(line);
                    if (json.RootElement.GetProperty("kind").GetString() == "capture")
                    {
                        var reading = json.RootElement.Deserialize<CameraReading>(StreamJson);
                        bool discard = reading == null || string.IsNullOrWhiteSpace(reading.Plate) || reading.Plate.Length > 30 ||
                            !(reading.Confidence is > 0.90 and <= 1.0) ||
                            reading.Photo is not { Length: > 0 and <= GatePhotoStore.MaxPhotoBytes } ||
                            reading.Crop is not { Length: > 0 and <= GatePhotoStore.MaxPhotoBytes };
                        if (discard || reading == null)
                        {
                            if (reading?.HoldId is Guid invalidHold)
                            {
                                using var release = await client.PostAsync($"/api/ai/youtube-gate/resume/{invalidHold}", null, cancellation);
                                release.EnsureSuccessStatusCode();
                            }
                            continue;
                        }

                        var oldIndex = recent.FindIndex(item => item.Plate == reading.Plate);
                        if (oldIndex >= 0)
                        {
                            _captures.Remove(recent[oldIndex].Id);
                            recent.RemoveAt(oldIndex);
                        }
                        if (recent.Count == 8)
                        {
                            _captures.Remove(recent[0].Id);
                            recent.RemoveAt(0);
                        }
                        var id = Guid.NewGuid();
                        recent.Add((reading.Plate, id));
                        _captures.Set(id, new CameraCapture(CurrentUserId, maLan, isEntry, reading with { Still = null }),
                            TimeSpan.FromHours(8));
                        line = JsonSerializer.Serialize(new
                        {
                            kind = "capture",
                            id,
                            reading.Plate,
                            reading.Confidence,
                            reading.VehicleType,
                            vehiclePhoto = reading.VehicleType is "car" or "motorcycle" ? reading.Photo : null,
                            reading.Still,
                            reading.Crop
                        }, StreamJson);
                    }
                    await Response.WriteAsync(line + "\n", cancellation);
                    await Response.Body.FlushAsync(cancellation);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
            {
                if (!cancellation.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Luồng camera Python AI của làn {LaneId} bị gián đoạn.", maLan);
                    var text = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }
                        ? "Python AI chưa có API camera. Hãy khởi động lại đúng phiên bản dịch vụ."
                        : "Kết nối Python AI bị gián đoạn. Hãy thử kết nối lại camera.";
                    await Response.WriteAsync(JsonSerializer.Serialize(new { kind = "error", text }, StreamJson) + "\n", cancellation);
                    await Response.Body.FlushAsync(cancellation);
                }
            }
            finally
            {
                foreach (var capture in recent)
                    _captures.Remove(capture.Id);
            }
        }

        private static async Task PublishParkedPlatesAsync(HttpClient client, ParkingPlateIndex.Snapshot snapshot, CancellationToken cancellation)
        {
            using var response = await client.PutAsJsonAsync("/api/ai/youtube-gate/parked",
                new { snapshot.Revision, snapshot.Plates }, cancellation);
            response.EnsureSuccessStatusCode();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TiepTucCameraTongHop(int maLan, Guid captureId)
        {
            if (!_captures.TryGetValue<CameraCapture>(captureId, out var capture) ||
                capture == null || capture.UserId != CurrentUserId || capture.LaneId != maLan)
                return BadRequest("Ảnh nhận diện đã hết hạn. Hãy kết nối lại camera.");
            if (capture.Reading.HoldId is not Guid holdId)
                return NoContent();

            using var client = _httpClientFactory.CreateClient("PythonAIService");
            try
            {
                await PublishParkedPlatesAsync(client, await _parkedPlates.GetAsync(HttpContext.RequestAborted), HttpContext.RequestAborted);
                using var result = await client.PostAsync($"/api/ai/youtube-gate/resume/{holdId}", null, HttpContext.RequestAborted);
                if (result.IsSuccessStatusCode)
                    return NoContent();
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested) { }
            return StatusCode(StatusCodes.Status502BadGateway, "Chưa tiếp tục được camera. Hãy thử lại.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PhanTichCameraTongHop(int maLan, Guid captureId)
        {
            if (!_captures.TryGetValue<CameraCapture>(captureId, out var capture) ||
                capture == null || capture.UserId != CurrentUserId || capture.LaneId != maLan)
                return BadRequest("Ảnh nhận diện đã hết hạn. Hãy chọn ảnh mới.");

            var reading = capture.Reading;
            if (capture.IsEntry && (await _parkedPlates.GetAsync(HttpContext.RequestAborted)).Plates.Contains(
                    ParkingPlateIndex.Normalize(reading.Plate)))
            {
                Response.Headers["X-Gate-Capture"] = "parked";
                return Conflict("Xe đã có lượt gửi trong bãi.");
            }

            var lane = await _context.LanXes.AsNoTracking().SingleOrDefaultAsync(l => l.MaLan == maLan);
            if (lane?.LaLanTongHop != true || !await LoadLaneAsync(maLan, lane.Huong))
                return NotFound();

            var (vehicleGroup, typeLabel) = reading.VehicleType switch
            {
                "car" => (LoaiXe.NhomOTo, "Ô tô"),
                "motorcycle" => (LoaiXe.NhomXeMay, "Xe máy"),
                _ => ((string?)null, (string?)null)
            };
            var types = (IReadOnlyList<LoaiXe>)ViewBag.LoaiXeTongHop;
            int? typeId = vehicleGroup == null ? null : types.SingleOrDefault(type => type.NhomGiamSat == vehicleGroup)?.MaLoaiXe;
            await using var photo = new MemoryStream(reading.Photo, writable: false);
            await using var crop = new MemoryStream(reading.Crop, writable: false);
            var photoUrl = await _photoStore.SaveAsync(photo, HttpContext.RequestAborted);
            var cropUrl = await _photoStore.SaveAsync(crop, HttpContext.RequestAborted);
            if (photoUrl == null || cropUrl == null)
                return BadRequest("Ảnh từ camera không hợp lệ.");
            var evidence = new AnhNhanDang(photoUrl, cropUrl, reading.Plate, reading.Confidence, null, typeId, typeLabel);
            if (lane.Huong == LanXe.CongVao)
            {
                var model = await _gateService.AnalyzeEntryAsync(evidence, null, maLan, null);
                Sign(model);
                return View(nameof(CongVao), model);
            }
            else
            {
                var model = await _gateService.AnalyzeExitAsync(evidence, null, maLan, null);
                Sign(model);
                return View(nameof(CongRa), model);
            }
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult AnhXe(string id)
        {
            if (string.IsNullOrEmpty(id) || _photoStore.Find(id) is not { } image)
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return PhysicalFile(image.Path, image.ContentType);
        }

        private async Task<AnhNhanDang?> PreparePhotoAsync(IFormFile? file, AnhNhanDang? previous)
        {
            if (file == null)
                return previous;

            const string field = nameof(PhanTichCongViewModel.FileAnhXe);
            if (file.Length == 0 || file.Length > GatePhotoStore.MaxPhotoBytes)
            {
                ModelState.AddModelError(field, "Hãy chọn ảnh có dung lượng tối đa 10 MB.");
                return null;
            }

            await using var stream = file.OpenReadStream();
            string? url = await _photoStore.SaveAsync(stream, HttpContext.RequestAborted);
            if (url == null)
            {
                ModelState.AddModelError(field, "Hãy chọn ảnh JPG, PNG hoặc WebP.");
                return null;
            }

            var result = await _aiService.RecognizeVehicleAsync(url, HttpContext.RequestAborted);
            return new AnhNhanDang(url, result.CropUrl, result.PlateNumber, result.PlateConfidence, result.ErrorMessage);
        }

        private IDataProtector Protector<T>() =>
            _protection.CreateProtector("BaoVe.GiamSat", typeof(T).Name, CurrentUserId.ToString(CultureInfo.InvariantCulture));

        private void Sign<T>(T model) where T : PhanTichCongViewModel =>
            model.CaptureToken = Protector<T>().Protect(JsonSerializer.Serialize(model));

        private T? Restore<T>(string? token, int maLan) where T : PhanTichCongViewModel
        {
            if (string.IsNullOrEmpty(token))
                return null;

            try
            {
                var model = JsonSerializer.Deserialize<T>(Protector<T>().Unprotect(token));
                return model?.MaLan == maLan ? model : null;
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
            {
                return null;
            }
        }
    }
}
