using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    // ViewModel phục vụ bộ lọc tìm kiếm lượt gửi xe
    public class LuotGuiXeFilterViewModel
    {
        public string? BienSo { get; set; }
        public string? LoaiVe { get; set; } // VE_THANG, VE_LUOT
        public string? TrangThaiLuot { get; set; } // TRONG_BAI, DA_RA, CANH_BAO_GIAN_LUAN, HUY
        public int? MaLoaiXe { get; set; }

        [DataType(DataType.Date)]
        public DateTime? TuNgay { get; set; }

        [DataType(DataType.Date)]
        public DateTime? DenNgay { get; set; }
    }

    // ViewModel hiển thị chi tiết 1 lượt gửi xe trong Modal đối chiếu
    public class LuotGuiXeChiTietViewModel
    {
        public int MaLuotGui { get; set; }
        public int? MaThe { get; set; }
        public string? TenLoaiXe { get; set; }
        public string LoaiVe { get; set; } = string.Empty;

        // Thông tin Cổng Vào
        public string? BienSoVao { get; set; }
        public string? AnhXeVao { get; set; }
        public string? AnhMatVao { get; set; }
        public DateTime? ThoiGianVao { get; set; }
        public string? TenBaoVeVao { get; set; }
        public string? TenCameraVao { get; set; }
        public string? PhuongThucXacThucVao { get; set; }

        // Thông tin Cổng Ra
        public string? BienSoRa { get; set; }
        public string? AnhXeRa { get; set; }
        public string? AnhMatRa { get; set; }
        public DateTime? ThoiGianRa { get; set; }
        public string? TenBaoVeRa { get; set; }
        public string? TenCameraRa { get; set; }
        public string? PhuongThucXacThucRa { get; set; }

        // Xác thực & Thanh toán
        public bool? KhopKhuonMat { get; set; }
        public string? LyDoMoTay { get; set; }
        public decimal? TienThanhToan { get; set; }
        public string? TrangThaiThanhToan { get; set; }
        public string? TrangThaiLuot { get; set; }

        // Thông tin Vé tháng & Căn hộ (nếu là vé tháng)
        public string? SoCanHo { get; set; }
        public string? TenChuHo { get; set; }

        // Danh sách kết quả AI nhận dạng đối chiếu
        public List<KetQuaAIItem> DanhSachKetQuaAI { get; set; } = new();

        // Danh sách giao dịch thanh toán
        public List<GiaoDichThanhToanItem> DanhSachThanhToan { get; set; } = new();
    }

    public class KetQuaAIItem
    {
        public string LoaiNhanDang { get; set; } = string.Empty; // BIEN_SO, KHUON_MAT
        public string GiaTriNhanDang { get; set; } = string.Empty;
        public double? DoTinCay { get; set; }
        public string? DuongDanAnh { get; set; }
        public string? KetQuaXacThuc { get; set; }
        public DateTime? ThoiGianNhanDang { get; set; }
        public string? TenCamera { get; set; }
    }

    public class GiaoDichThanhToanItem
    {
        public decimal? SoTien { get; set; }
        public string? PhuongThucThanhToan { get; set; }
        public DateTime? ThoiGianThanhToan { get; set; }
        public string? MaGiaoDich { get; set; }
        public string? TrangThaiThanhToan { get; set; }
    }
}