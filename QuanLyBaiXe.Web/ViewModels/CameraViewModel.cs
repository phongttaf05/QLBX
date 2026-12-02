using System.ComponentModel.DataAnnotations;

namespace QuanLyBaiXe.Web.ViewModels
{
    public class CameraViewModel
    {
        public int MaCamera { get; set; }

        public int? MaLan { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên camera.")]
        [StringLength(150, ErrorMessage = "Tên camera không vượt quá 150 ký tự.")]
        [Display(Name = "Tên camera")]
        public string TenCamera { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn loại camera.")]
        [Display(Name = "Loại camera")]
        public string LoaiCamera { get; set; } = "CONG_VAO"; // CONG_VAO, CONG_RA

        [StringLength(255, ErrorMessage = "Vị trí không vượt quá 255 ký tự.")]
        [Display(Name = "Vị trí lắp đặt")]
        public string? ViTri { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ IP.")]
        [StringLength(100, ErrorMessage = "Địa chỉ IP không vượt quá 100 ký tự.")]
        [Display(Name = "Địa chỉ IP")]
        public string DiaChiIp { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập cổng kết nối.")]
        [Range(1, 65535, ErrorMessage = "Cổng kết nối (Port) phải từ 1 đến 65535.")]
        [Display(Name = "Cổng kết nối (Port)")]
        public int? CongKetNoi { get; set; } = 8080;

        [Display(Name = "Trạng thái")]
        public string TrangThai { get; set; } = "HOAT_DONG"; // HOAT_DONG, MAT_KET_NOI, BAO_TRI
    }
}