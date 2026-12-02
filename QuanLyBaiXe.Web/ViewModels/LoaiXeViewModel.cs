using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class LoaiXeViewModel
    {
        public int MaLoaiXe { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên loại xe.")]
        [StringLength(100, ErrorMessage = "Tên loại xe không vượt quá 100 ký tự.")]
        [Display(Name = "Tên loại xe")]
        public string TenLoaiXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập giá cơ bản.")]
        [Range(0, 1000000000, ErrorMessage = "Giá cơ bản không được nhỏ hơn 0.")]
        [Display(Name = "Giá cơ bản (VNĐ)")]
        public decimal? GiaCoBan { get; set; }

        [StringLength(255, ErrorMessage = "Mô tả không vượt quá 255 ký tự.")]
        [Display(Name = "Mô tả")]
        public string? MoTa { get; set; }
    }
}