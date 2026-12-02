using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace QuanLyBaiXe.Web.ViewModels.BaoVe
{
    public sealed record SucChuaBaiXe(int OToDangGui, int? ChoOToToiDa, int XeMayDangGui)
    {
        public int? ChoOToConLai => ChoOToToiDa is int capacity ? Math.Max(0, capacity - OToDangGui) : null;
        public bool HetChoOTo => ChoOToConLai == 0;
    }

    public sealed record AnhNhanDang(
        string AnhGoc, string? AnhBienSo, string? BienSoOcr, double DoTinCay, string? Loi,
        int? MaLoaiXeAi = null, string? TenLoaiXeAi = null);

    public abstract class PhanTichCongViewModel
    {
        public int MaLan { get; set; }
        public int? MaCamera { get; set; }
        public int? MaLoaiXeChon { get; set; }

        [JsonIgnore]
        public IFormFile? FileAnhXe { get; set; }

        [JsonIgnore]
        public string? CaptureToken { get; set; }

        [Display(Name = "Biển số xe")]
        [StringLength(30, ErrorMessage = "Biển số không quá 30 ký tự.")]
        public string? BienSoNhap { get; set; }

        [BindNever]
        public AnhNhanDang? Anh { get; set; }
        public bool DaPhanTich { get; set; }
        public string? BienSoNhanDang { get; set; }
        public double DoTinCayBienSo { get; set; }
        public bool SaiLan { get; set; }
        public bool DuDieuKienTuDong { get; set; }
        public string? LyDoCanhBao { get; set; }
    }

    // 1. Phân tích & Giám sát Cổng Vào
    public class CongVaoViewModel : PhanTichCongViewModel
    {

        // Thông tin nhận dạng hệ thống
        public bool TimThayPhuongTien { get; set; }
        public int? MaPhuongTien { get; set; }
        public string? TenLoaiXe { get; set; }
        public string? HangXe { get; set; }
        public string? MauXe { get; set; }

        // Thông tin vé tháng
        public bool CoTheXeThang { get; set; }
        public int? MaThe { get; set; }
        public string? TrangThaiThe { get; set; }
        public DateOnly? NgayHetHanThe { get; set; }
        public string? ThongTinChuXe { get; set; }
        public string? PhongCanHo { get; set; }

        // Kiểm tra lượt mở
        public bool DangCoLuotMo { get; set; }
        public bool HetChoOTo { get; set; }
        public int? MaLuotDangMo { get; set; }

        public bool DaTaoLuotThanhCong { get; set; }
        public int? MaLuotGuiMoi { get; set; }
        public string? TrangThaiBarrier { get; set; } = "DONG"; // DONG, DANG_MO, MO
    }

    // 2. Phân tích & Giám sát Cổng Ra
    public class CongRaViewModel : PhanTichCongViewModel
    {

        // Đối chiếu lượt gửi trong bãi
        public bool TimThayLuotTrongBai { get; set; }
        public int? MaLuotGui { get; set; }
        public string? LoaiVe { get; set; }
        public string? BienSoVao { get; set; }
        public string? AnhXeVaoUrl { get; set; }
        public DateTime? ThoiGianVao { get; set; }
        public DateTime? ThoiGianRa { get; set; }
        public string? TenLoaiXe { get; set; }

        public bool KhopBienSoVaoRa { get; set; }

        // Tính toán phí
        public decimal SoTienCanThanhToan { get; set; }
        public string? ChiTietTinhTien { get; set; }
        public string? TrangThaiThanhToan { get; set; }

        public bool DaHoanTatRa { get; set; }
        public string? TrangThaiBarrier { get; set; } = "DONG";
    }

    // 3. Xác nhận thủ công & Mở cổng cưỡng bức
    public class XacNhanThuCongViewModel
    {
        public int MaLan { get; set; }
        public int? MaLoaiXeChon { get; set; }

        [Required]
        public string LoaiCong { get; set; } = "VAO"; // VAO hoặc RA

        public int? MaLuotGui { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập biển số đã xác minh")]
        [StringLength(30, ErrorMessage = "Biển số không quá 30 ký tự.")]
        [Display(Name = "Biển số xác nhận")]
        public string BienSoXacNhan { get; set; } = string.Empty;

        public string? LoaiVe { get; set; }

        public int? MaCamera { get; set; }
        [BindNever]
        public AnhNhanDang? Anh { get; set; }
        public string? CaptureToken { get; set; }

        [Required(ErrorMessage = "Bắt buộc phải ghi rõ lý do mở cổng / xác nhận thủ công")]
        [StringLength(500, ErrorMessage = "Lý do không quá 500 ký tự")]
        [Display(Name = "Lý do mở thủ công / ngoại lệ")]
        public string LyDoMoTay { get; set; } = string.Empty;
    }

    // 4. Thanh toán tại trạm
    public class ThanhToanBaoVeViewModel
    {
        public int MaLan { get; set; }

        [Required]
        public int MaLuotGui { get; set; }

        public string? CaptureToken { get; set; }

        [Display(Name = "Số tiền phải thu")]
        public decimal SoTien { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn phương thức thanh toán")]
        [Display(Name = "Phương thức")]
        public string PhuongThucThanhToan { get; set; } = "TIEN_MAT"; // TIEN_MAT, CHUYEN_KHOAN, VI_DIEN_TU

        [Display(Name = "Mã giao dịch / Mã tham chiếu")]
        public string? MaGiaoDich { get; set; }

        [Display(Name = "Ghi chú")]
        public string? GhiChu { get; set; }
    }

    // 5. Xử lý cảnh báo
    public class XuLyCanhBaoViewModel
    {
        [Required]
        public int MaCanhBao { get; set; }

        public string? LoaiCanhBao { get; set; }
        public string? NoiDung { get; set; }
        public string? MucDo { get; set; }
        public DateTime? ThoiGianTao { get; set; }
        public int? MaLuotGui { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập kết quả / ghi chú xử lý cảnh báo")]
        [StringLength(500, ErrorMessage = "Nội dung xử lý không quá 500 ký tự")]
        [Display(Name = "Kết quả xử lý")]
        public string KetQuaXuLy { get; set; } = string.Empty;
    }
}
