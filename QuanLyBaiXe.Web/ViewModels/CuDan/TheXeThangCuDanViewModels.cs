using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels.CuDan
{
    public class TheXeThangCuDanViewModel
    {
        public int MaThe { get; set; }
        public int? MaCanHo { get; set; }
        public string? SoCanHo { get; set; }
        public string? ToaNha { get; set; }

        public int? MaPhuongTien { get; set; }
        public string? BienSo { get; set; }
        public string? HangXe { get; set; }
        public string? MauXe { get; set; }
        public string? TenLoaiXe { get; set; }

        public decimal? GiaMoiThang { get; set; }
        public decimal? TongTienVe { get; set; }
        public DateTime? ThoiGianXuLy { get; set; }
        public string? LyDoTuChoi { get; set; }
        public DateOnly? NgayDangKy { get; set; }
        public DateOnly? NgayBatDau { get; set; }
        public DateOnly? NgayHetHan { get; set; }
        public bool? VuotDinhMuc { get; set; }
        public string? TrangThai { get; set; } // CHO_DUYET, CHUA_HIEU_LUC, DANG_HIEU_LUC, HET_HAN, TAM_KHOA, HUY
        public string? GhiChu { get; set; }

        public bool CoTheGiaHan => TrangThai == "DANG_HIEU_LUC" || TrangThai == "HET_HAN";
    }

    public class DangKyTheXeThangViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn phương tiện")]
        [Display(Name = "Phương tiện")]
        public int MaPhuongTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời hạn đăng ký")]
        [Range(1, 12, ErrorMessage = "Thời hạn đăng ký từ 1 đến 12 tháng")]
        [Display(Name = "Thời hạn (số tháng)")]
        public int SoThang { get; set; } = 1;

        [Display(Name = "Ngày bắt đầu")]
        [DataType(DataType.Date)]
        public DateOnly? NgayBatDau { get; set; }

        [Display(Name = "Ghi chú")]
        [StringLength(500, ErrorMessage = "Ghi chú không quá 500 ký tự")]
        public string? GhiChu { get; set; }
    }

    public class GiaHanTheXeThangViewModel
    {
        [Required]
        public int MaThe { get; set; }

        public string? BienSo { get; set; }
        public string? TenLoaiXe { get; set; }
        public DateOnly? NgayHetHanHienTai { get; set; }
        public decimal? GiaMoiThang { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn số tháng gia hạn")]
        [Range(1, 12, ErrorMessage = "Số tháng gia hạn từ 1 đến 12 tháng")]
        [Display(Name = "Số tháng gia hạn")]
        public int SoThangGiaHan { get; set; } = 1;

        [Display(Name = "Ghi chú")]
        [StringLength(500, ErrorMessage = "Ghi chú không quá 500 ký tự")]
        public string? GhiChu { get; set; }
    }
}
