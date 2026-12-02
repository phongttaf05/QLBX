using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels.CuDan
{
    public class HoSoCuDanViewModel
    {
        // Thông tin tài khoản
        public int MaNguoiDung { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? SoDienThoai { get; set; }
        public string? TrangThaiTaiKhoan { get; set; }
        public DateTime? NgayTao { get; set; }

        // Thông tin cư dân
        public int? MaCuDan { get; set; }
        public string? HoTen { get; set; }
        public string? SoCccd { get; set; }
        public string? SoDienThoaiCuDan { get; set; }
        public string? EmailCuDan { get; set; }
        public bool? LaChuHo { get; set; }
        public string? TrangThaiCuDan { get; set; }
        public string? DuongDanKhuonMat { get; set; }

        // Thông tin căn hộ liên kết
        public int? MaCanHo { get; set; }
        public string? SoCanHo { get; set; }
        public string? ToaNha { get; set; }
        public int? Tang { get; set; }
        public string? TenChuHo { get; set; }
        public string? SoDienThoaiChuHo { get; set; }

        // Số liệu tổng quan
        public int TongPhuongTien { get; set; }
        public int TongVeThangHieuLuc { get; set; }
        public int TongLuotGuiDangTrongBai { get; set; }
    }

    public class DoiMatKhauCuDanViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu hiện tại")]
        public string MatKhauHienTai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu mới phải từ 6 ký tự trở lên")]
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu mới")]
        public string MatKhauMoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới")]
        [DataType(DataType.Password)]
        [Display(Name = "Xác nhận mật khẩu mới")]
        [Compare("MatKhauMoi", ErrorMessage = "Mật khẩu xác nhận không khớp")]
        public string XacNhanMatKhauMoi { get; set; } = string.Empty;
    }
}
