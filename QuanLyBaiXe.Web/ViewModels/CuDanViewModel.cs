using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class CuDanViewModel
    {
        public int MaCuDan { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn căn hộ.")]
        [Display(Name = "Căn hộ")]
        public int MaCanHo { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ và tên cư dân.")]
        [StringLength(150, ErrorMessage = "Họ tên không vượt quá 150 ký tự.")]
        [Display(Name = "Họ và tên")]
        public string HoTen { get; set; } = string.Empty;

        [StringLength(20, ErrorMessage = "Số CCCD không vượt quá 20 ký tự.")]
        [Display(Name = "Số CCCD / Định danh")]
        public string? SoCccd { get; set; }

        [Phone(ErrorMessage = "Số điện thoại không đúng định dạng.")]
        [StringLength(20, ErrorMessage = "Số điện thoại không vượt quá 20 ký tự.")]
        [Display(Name = "Số điện thoại")]
        public string? SoDienThoai { get; set; }

        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(150, ErrorMessage = "Email không vượt quá 150 ký tự.")]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        public string? DuongDanKhuonMat { get; set; }

        [Display(Name = "Ảnh khuôn mặt nhận dạng")]
        public IFormFile? FileAnhKhuonMat { get; set; }

        [Display(Name = "Chủ hộ")]
        public bool LaChuHo { get; set; } = false;

        [Display(Name = "Trạng thái")]
        public string TrangThai { get; set; } = "DANG_O";
    }
}