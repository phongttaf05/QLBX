using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class PhuongTienViewModel
    {
        public int MaPhuongTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn loại xe.")]
        [Display(Name = "Loại xe")]
        public int MaLoaiXe { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập biển số xe.")]
        [StringLength(30, ErrorMessage = "Biển số xe không vượt quá 30 ký tự.")]
        [Display(Name = "Biển số xe")]
        public string BienSo { get; set; } = string.Empty;

        [StringLength(100, ErrorMessage = "Hãng xe không vượt quá 100 ký tự.")]
        [Display(Name = "Hãng xe")]
        public string? HangXe { get; set; }

        [StringLength(50, ErrorMessage = "Màu xe không vượt quá 50 ký tự.")]
        [Display(Name = "Màu xe")]
        public string? MauXe { get; set; }

        public string? AnhPhuongTien { get; set; }

        [Display(Name = "Ảnh chụp phương tiện")]
        public IFormFile? FileAnhPhuongTien { get; set; }

        [Display(Name = "Trạng thái")]
        public string TrangThai { get; set; } = "HOAT_DONG";

        // Chuỗi JSON gửi từ JS đại diện danh sách cư dân liên kết
        public string? JsonCuDanLienKet { get; set; }
    }

    public class CuDanLienKetItem
    {
        public int MaCuDan { get; set; }
        public string MoiQuanHe { get; set; } = "CHU_SO_HUU"; // CHU_SO_HUU, NGUOI_SU_DUNG, DUOC_UY_QUYEN
    }
}