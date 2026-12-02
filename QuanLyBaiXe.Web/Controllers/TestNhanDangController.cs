// Controllers/TestNhanDangController.cs
using Microsoft.AspNetCore.Mvc;
using QuanLyBaiXe.Services;
using QuanLyBaiXe.ViewModels;
using System;
using System.IO;
using System.Threading.Tasks;

namespace QuanLyBaiXe.Controllers
{
    public class TestNhanDangController : Controller
    {
        private readonly AIService _aiService;
        private readonly ParkingService _parkingService;
        private readonly FaceComparer _faceComparer;
        private readonly string _uploadFolder;

        public TestNhanDangController(AIService aiService, ParkingService parkingService,
            FaceComparer faceComparer)
        {
            _aiService = aiService;
            _parkingService = parkingService;
            _faceComparer = faceComparer;
            _uploadFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
            if (!Directory.Exists(_uploadFolder))
                Directory.CreateDirectory(_uploadFolder);
        }

        [HttpGet]
        public IActionResult Index() => View(new TestNhanDangViewModel());

        [HttpPost]
        public async Task<IActionResult> Index(TestNhanDangViewModel model)
        {
            if (model.AnhVao == null || model.AnhRa == null)
            {
                model.ThongBao = "Vui lòng chọn cả ảnh vào và ảnh ra";
                return View(model);
            }

            // Lưu ảnh
            string pathVao = await LuuAnh(model.AnhVao, "vao");
            string pathRa = await LuuAnh(model.AnhRa, "ra");

            // Phân tích ảnh
            var kqVao = _aiService.PhanTichAnh(pathVao);
            var kqRa = _aiService.PhanTichAnh(pathRa);

            // Đóng gói VM
            model.KetQuaVao = ChuyenSangVM(kqVao);
            model.KetQuaRa = ChuyenSangVM(kqRa);

            // Xử lý nghiệp vụ
            var ketQua = _parkingService.XuLy(kqVao, kqRa, _faceComparer);
            model.ThongBao = ketQua.ThongBao;
            model.KhopBienSo = ketQua.KhopBienSo;
            model.KhopKhuonMat = ketQua.KhopKhuonMat;
            model.DiemKhuonMat = ketQua.DiemKhuonMat;

            // TODO: nếu bạn muốn ghi vào CSDL qlbx.txt:
            // - Tạo LuotGuiXe với BienSoVao, AnhXeVao, AnhMatVao, ThoiGianVao
            // - Cập nhật BienSoRa, AnhXeRa, AnhMatRa, ThoiGianRa, KhopKhuonMat
            // - Ghi KetQuaNhanDang cho cả vào và ra
            // - Tạo CanhBao nếu KhopKhuonMat == false

            return View(model);
        }

        private KetQuaNhanDangVM ChuyenSangVM(AIService.KetQuaAI kq)
        {
            return new KetQuaNhanDangVM
            {
                BienSo = kq.BienSo,
                DoTinCayBienSo = kq.DoTinCayBienSo,
                AnhBienSoBase64 = kq.AnhBienSoBase64,
                AnhKhuonMatBase64 = kq.AnhKhuonMatBase64,
                AnhGocBase64 = kq.AnhGocBase64,
                CoKhuonMat = kq.CoKhuonMat
            };
        }

        private async Task<string> LuuAnh(IFormFile file, string prefix)
        {
            string tenFile = $"{prefix}_{DateTime.Now:yyyyMMddHHmmss}_{file.FileName}";
            string duongDan = Path.Combine(_uploadFolder, tenFile);
            using var stream = new FileStream(duongDan, FileMode.Create);
            await file.CopyToAsync(stream);
            return duongDan;
        }
    }
}