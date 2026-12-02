using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class CauHinhGiaVeViewModel
    {
        public int MaCauHinh { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn loại xe.")]
        [Display(Name = "Loại xe")]
        public int MaLoaiXe { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên khung giờ (ví dụ: Xe máy - Ban ngày).")]
        [StringLength(100, ErrorMessage = "Tên khung giờ không vượt quá 100 ký tự.")]
        [Display(Name = "Tên khung giờ")]
        public string TenKhungGio { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn giờ bắt đầu.")]
        [Display(Name = "Giờ bắt đầu")]
        public string GioBatDau { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn giờ kết thúc.")]
        [Display(Name = "Giờ kết thúc")]
        public string GioKetThuc { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập giá tiền.")]
        [Range(0, 1000000000, ErrorMessage = "Giá tiền không được nhỏ hơn 0.")]
        [Display(Name = "Giá tiền (VNĐ)")]
        public decimal GiaTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu áp dụng.")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày áp dụng")]
        public DateTime NgayApDung { get; set; } = DateTime.Today;

        [DataType(DataType.Date)]
        [Display(Name = "Ngày kết thúc")]
        public DateTime? NgayKetThuc { get; set; }

        [StringLength(255, ErrorMessage = "Mô tả không vượt quá 255 ký tự.")]
        [Display(Name = "Mô tả")]
        public string? MoTa { get; set; }
    }
}