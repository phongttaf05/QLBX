namespace QuanLyBaiXe.Web.ViewModels.CuDan
{
    public class LuotGuiXeCuDanViewModel
    {
        public int MaLuotGui { get; set; }
        public int? MaPhuongTien { get; set; }
        public string? BienSoVao { get; set; }
        public string? BienSoRa { get; set; }
        public string? TenLoaiXe { get; set; }
        public string? LoaiVe { get; set; } // VE_THANG, VE_LUOT

        public DateTime? ThoiGianVao { get; set; }
        public DateTime? ThoiGianRa { get; set; }

        public string? AnhXeVao { get; set; }
        public string? AnhXeRa { get; set; }

        public decimal? TienThanhToan { get; set; }
        public string? TrangThaiThanhToan { get; set; }
        public string? TrangThaiLuot { get; set; } // TRONG_BAI, DA_RA, CANH_BAO_GIAN_LUAN
    }

    public class ThanhToanCuDanViewModel
    {
        public int MaThanhToan { get; set; }
        public int? MaLuotGui { get; set; }
        public string? BienSo { get; set; }
        public decimal? SoTien { get; set; }
        public string? PhuongThucThanhToan { get; set; }
        public DateTime? ThoiGianThanhToan { get; set; }
        public string? MaGiaoDich { get; set; }
        public string? TrangThaiThanhToan { get; set; }
        public string? GhiChu { get; set; }
    }

    public class LichSuTongHopCuDanViewModel
    {
        public List<LuotGuiXeCuDanViewModel> DanhSachLuotGui { get; set; } = new();
        public List<ThanhToanCuDanViewModel> DanhSachThanhToan { get; set; } = new();
    }
}
