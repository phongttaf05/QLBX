using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace QuanLyBaiXe.Web.ViewModels.CuDan
{
    public class PhuongTienCuDanViewModel
    {
        public int MaPhuongTien { get; set; }
        public int? MaLoaiXe { get; set; }
        public string? TenLoaiXe { get; set; }
        public string? BienSo { get; set; }
        public string? HangXe { get; set; }
        public string? MauXe { get; set; }
        public string? AnhPhuongTien { get; set; }
        public string? TrangThai { get; set; } // CHO_DUYET, HOAT_DONG, BI_KHOA

        // Thông tin liên kết với cư dân
        public int MaCuDanPhuongTien { get; set; }
        public string? MoiQuanHe { get; set; } // CHU_SO_HUU, NGUOI_SU_DUNG, DUOC_UY_QUYEN
        public DateTime? NgayDangKy { get; set; }

        // Thông tin vé tháng nếu có
        public bool CoVeThang { get; set; }
        public string? TrangThaiVeThang { get; set; }
        public decimal? GiaVeThang { get; set; }
        public DateOnly? NgayHetHanVeThang { get; set; }
    }

    public class DangKyPhuongTienViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn loại xe")]
        [Display(Name = "Loại xe")]
        public int MaLoaiXe { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập biển số xe")]
        [StringLength(30, ErrorMessage = "Biển số xe không quá 30 ký tự")]
        [Display(Name = "Biển số xe")]
        public string BienSo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập hãng xe")]
        [StringLength(100, ErrorMessage = "Hãng xe không quá 100 ký tự")]
        [Display(Name = "Hãng xe / Nhãn hiệu")]
        public string HangXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập màu xe")]
        [StringLength(50, ErrorMessage = "Màu xe không quá 50 ký tự")]
        [Display(Name = "Màu sắc")]
        public string MauXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn vai trò quan hệ với xe")]
        [Display(Name = "Vai trò")]
        public string MoiQuanHe { get; set; } = "CHU_SO_HUU"; // CHU_SO_HUU, NGUOI_SU_DUNG, DUOC_UY_QUYEN

        [Display(Name = "Ảnh chụp phương tiện / Giấy tờ")]
        public IFormFile? FileAnh { get; set; }
    }

    public class CapNhatPhuongTienViewModel
    {
        [Required]
        public int MaPhuongTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn loại xe")]
        [Display(Name = "Loại xe")]
        public int MaLoaiXe { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập biển số xe")]
        [StringLength(30, ErrorMessage = "Biển số xe không quá 30 ký tự")]
        [Display(Name = "Biển số xe")]
        public string BienSo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập hãng xe")]
        [StringLength(100, ErrorMessage = "Hãng xe không quá 100 ký tự")]
        [Display(Name = "Hãng xe / Nhãn hiệu")]
        public string HangXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập màu xe")]
        [StringLength(50, ErrorMessage = "Màu xe không quá 50 ký tự")]
        [Display(Name = "Màu sắc")]
        public string MauXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn vai trò")]
        [Display(Name = "Vai trò")]
        public string MoiQuanHe { get; set; } = "CHU_SO_HUU";

        public string? AnhHienTai { get; set; }

        [Display(Name = "Ảnh chụp mới (nếu muốn thay đổi)")]
        public IFormFile? FileAnhMoi { get; set; }
    }
}
