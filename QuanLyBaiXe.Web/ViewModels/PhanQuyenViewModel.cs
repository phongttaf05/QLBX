using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class PhanQuyenViewModel
    {
        public int MaQuyen { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên vai trò.")]
        [StringLength(100, ErrorMessage = "Tên vai trò không vượt quá 100 ký tự.")]
        [Display(Name = "Tên vai trò")]
        public string TenQuyen { get; set; } = string.Empty;

        [StringLength(255, ErrorMessage = "Mô tả không vượt quá 255 ký tự.")]
        [Display(Name = "Mô tả")]
        public string? MoTa { get; set; }
    }
}