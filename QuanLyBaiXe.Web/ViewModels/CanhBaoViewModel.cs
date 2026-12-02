using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    // Model tiếp nhận tham số lọc tìm kiếm
    public class CanhBaoFilterViewModel
    {
        public string? LoaiCanhBao { get; set; } // GIAN_LUAN, MAT_KET_NOI_CAMERA, SAI_BIEN_SO, KHUON_MAT_KHONG_KHOP
        public string? MucDo { get; set; } // CAO, TRUNG_BINH, THAP
        public string? TrangThai { get; set; } // MOI, DA_PHAN_CONG, DANG_XU_LY, DA_XU_LY, HUY_BO
        public int? MaNguoiDungXuLy { get; set; }

        [DataType(DataType.Date)]
        public DateTime? TuNgay { get; set; }

        [DataType(DataType.Date)]
        public DateTime? DenNgay { get; set; }
    }

    // Model dùng cho thao tác Phân công sự cố (Gán MaNguoiDungXuLy)
    public class PhanCongCanhBaoViewModel
    {
        [Required(ErrorMessage = "Mã cảnh báo không hợp lệ.")]
        public int MaCanhBao { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn người dùng/bảo vệ xử lý.")]
        [Display(Name = "Người xử lý")]
        public int MaNguoiDungXuLy { get; set; }

        [StringLength(255, ErrorMessage = "Ghi chú không vượt quá 255 ký tự.")]
        [Display(Name = "Ghi chú giao việc")]
        public string? GhiChuPhanCong { get; set; }
    }

    // Model dùng cho thao tác Cập nhật / Xử lý sự cố
    public class XuLyCanhBaoViewModel
    {
        [Required(ErrorMessage = "Mã cảnh báo không hợp lệ.")]
        public int MaCanhBao { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn trạng thái xử lý.")]
        [Display(Name = "Trạng thái mới")]
        public string TrangThaiMoi { get; set; } = "DA_XU_LY"; // DANG_XU_LY, DA_XU_LY, HUY_BO

        [Required(ErrorMessage = "Vui lòng nhập kết quả xử lý.")]
        [StringLength(500, ErrorMessage = "Kết quả xử lý không vượt quá 500 ký tự.")]
        [Display(Name = "Kết quả xử lý")]
        public string KetQuaXuLy { get; set; } = string.Empty;
    }
}