using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class CanHoViewModel
    {
        public int MaCanHo { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập số căn hộ (ví dụ: A101, B205).")]
        [StringLength(50, ErrorMessage = "Số căn hộ không vượt quá 50 ký tự.")]
        [Display(Name = "Số căn hộ")]
        public string SoCanHo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên tòa nhà.")]
        [StringLength(100, ErrorMessage = "Tên tòa nhà không vượt quá 100 ký tự.")]
        [Display(Name = "Tòa nhà")]
        public string ToaNha { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số tầng.")]
        [Range(1, 150, ErrorMessage = "Số tầng phải là số nguyên lớn hơn 0.")]
        [Display(Name = "Tầng")]
        public int? Tang { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên chủ hộ.")]
        [StringLength(150, ErrorMessage = "Tên chủ hộ không vượt quá 150 ký tự.")]
        [Display(Name = "Tên chủ hộ")]
        public string TenChuHo { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Số điện thoại không đúng định dạng.")]
        [StringLength(20, ErrorMessage = "Số điện thoại không vượt quá 20 ký tự.")]
        [Display(Name = "Số điện thoại chủ hộ")]
        public string? SoDienThoai { get; set; }
    }
}