namespace QuanLyBaiXe.Web.Models;

public class LanXe
{
    public const string CongVao = "CONG_VAO";
    public const string CongRa = "CONG_RA";

    public int MaLan { get; set; }
    public string TenLan { get; set; } = string.Empty;
    public string Huong { get; set; } = string.Empty;
    public int? MaLoaiXe { get; set; }
    public bool LaLanTongHop => MaLoaiXe == null;

    public bool ChapNhanLoaiXe(int maLoaiXe) => LaLanTongHop || MaLoaiXe == maLoaiXe;
}
