namespace QuanLyBaiXe.Web.Services
{
    public class ParkingFeeResult
    {
        public decimal TotalFee { get; set; }
        public string RuleDescription { get; set; } = string.Empty;
        public int? MatchedConfigId { get; set; }
        public double TotalHours { get; set; }
    }

    public interface IPricingService
    {
        Task<ParkingFeeResult?> CalculateFeeAsync(int maLoaiXe, DateTime thoiGianVao, DateTime thoiGianRa);
    }
}
