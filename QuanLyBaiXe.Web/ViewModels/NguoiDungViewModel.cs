using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class NguoiDungViewModel
    {
        public int MaNguoiDung { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
        [StringLength(100, ErrorMessage = "Tên đăng nhập không vượt quá 100 ký tự.")]
        [Display(Name = "Tên đăng nhập")]
        public string TenDangNhap { get; set; } = string.Empty;

        // Chỉ bắt buộc nhập mật khẩu khi THÊM MỚI (MaNguoiDung == 0)
        [DataType(DataType.Password)]
        [Display(Name = "Mật khẩu")]
        public string? MatKhau { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
        [StringLength(150, ErrorMessage = "Họ tên không vượt quá 150 ký tự.")]
        [Display(Name = "Họ tên")]
        public string HoTen { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(150)]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [Phone(ErrorMessage = "Số điện thoại không đúng định dạng.")]
        [StringLength(20)]
        [Display(Name = "Số điện thoại")]
        public string? SoDienThoai { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn vai trò.")]
        [Display(Name = "Vai trò")]
        public int MaQuyen { get; set; }

        [Display(Name = "Mã Cư dân")]
        public int? MaCuDan { get; set; }

        [Display(Name = "Trạng thái")]
        public string TrangThai { get; set; } = "HOAT_DONG";
    }

    public class ResetPasswordViewModel
    {
        public int MaNguoiDung { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự.")]
        public string MatKhauMoi { get; set; } = string.Empty;
    }
}