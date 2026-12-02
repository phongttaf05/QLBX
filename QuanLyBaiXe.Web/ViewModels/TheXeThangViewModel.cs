using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class TheXeThangViewModel
    {
        public int MaThe { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn căn hộ.")]
        [Display(Name = "Căn hộ")]
        public int MaCanHo { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn phương tiện.")]
        [Display(Name = "Phương tiện")]
        public int MaPhuongTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu.")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày bắt đầu")]
        public DateTime NgayBatDau { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Vui lòng chọn ngày hết hạn.")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày hết hạn")]
        public DateTime NgayHetHan { get; set; } = DateTime.Today.AddMonths(1).AddDays(-1);

        [Display(Name = "Vượt định mức")]
        public bool VuotDinhMuc { get; set; } = false;

        [Display(Name = "Trạng thái")]
        public string TrangThai { get; set; } = "DANG_HIEU_LUC"; // CHO_DUYET, CHUA_HIEU_LUC, DANG_HIEU_LUC, HET_HAN, TAM_KHOA, HUY

        [StringLength(500, ErrorMessage = "Ghi chú không vượt quá 500 ký tự.")]
        [Display(Name = "Ghi chú")]
        public string? GhiChu { get; set; }
    }

    public class GiaHanVeViewModel
    {
        public int MaThe { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn số tháng gia hạn.")]
        [Range(1, 36, ErrorMessage = "Số tháng gia hạn từ 1 đến 36 tháng.")]
        public int SoThangGiaHan { get; set; } = 1;

        [StringLength(400, ErrorMessage = "Ghi chú gia hạn không quá 400 ký tự.")]
        public string? GhiChuGiaHan { get; set; }
    }
}