namespace QuanLyBaiXe.Web.ViewModels
{
    public class DashboardViewModel
    {
        // Các chỉ số Tổng quan KPI
        public int TongXeTrongBai { get; set; }
        public int LuotVaoHomNay { get; set; }
        public int LuotRaHomNay { get; set; }
        public decimal DoanhThuHomNay { get; set; }
        public decimal DoanhThuThangNay { get; set; }
        public int VeThangDangHiuLuc { get; set; }
        public int CanhBaoChuaXuLy { get; set; }

        // Phân loại xe đang trong bãi
        public int XeMayTrongBai { get; set; }
        public int OtoTrongBai { get; set; }

        // Thống kê Doanh thu 7 ngày gần nhất (cho Biểu đồ Chart.js)
        public List<string> ChartLabels { get; set; } = new();
        public List<decimal> ChartRevenueData { get; set; } = new();

        // Doanh thu theo Phương thức Thanh toán
        public decimal DoanhThuTienMat { get; set; }
        public decimal DoanhThuChuyenKhoan { get; set; }

        // Danh sách lượt xe vào/ra mới nhất
        public List<LuotGuiThongKeItem> LuotGuiGanDay { get; set; } = new();

        // Cảnh báo chưa xử lý gần đây
        public List<CanhBaoItem> CanhBaoMoi { get; set; } = new();
    }

    public class LuotGuiThongKeItem
    {
        public int MaLuotGui { get; set; }
        public string BienSo { get; set; } = string.Empty;
        public string LoaiXe { get; set; } = string.Empty;
        public string LoaiVe { get; set; } = string.Empty;
        public DateTime ThoiGianVao { get; set; }
        public DateTime? ThoiGianRa { get; set; }
        public string TrangThaiLuot { get; set; } = string.Empty;
    }

    public class CanhBaoItem
    {
        public int MaCanhBao { get; set; }
        public string LoaiCanhBao { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public string MucDo { get; set; } = string.Empty;
        public DateTime ThoiGianTao { get; set; }
    }
}