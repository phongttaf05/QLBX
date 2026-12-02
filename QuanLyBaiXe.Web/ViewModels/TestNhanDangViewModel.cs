// ViewModels/TestNhanDangViewModel.cs
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;

namespace QuanLyBaiXe.ViewModels
{
    public class TestNhanDangViewModel
    {
        public IFormFile? AnhVao { get; set; }
        public IFormFile? AnhRa { get; set; }
        public KetQuaNhanDangVM? KetQuaVao { get; set; }
        public KetQuaNhanDangVM? KetQuaRa { get; set; }
        public string? ThongBao { get; set; }
        public bool? KhopBienSo { get; set; }
        public bool? KhopKhuonMat { get; set; }
        public double? DiemKhuonMat { get; set; }
    }

    public class KetQuaNhanDangVM
    {
        public string? BienSo { get; set; }
        public float DoTinCayBienSo { get; set; }
        public string? AnhBienSoBase64 { get; set; }
        public string? AnhKhuonMatBase64 { get; set; }
        public string? AnhGocBase64 { get; set; }
        public bool CoKhuonMat { get; set; }
    }
}