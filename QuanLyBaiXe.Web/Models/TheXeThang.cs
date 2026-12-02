using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class TheXeThang
{
    public int MaThe { get; set; }

    public int? MaCanHo { get; set; }

    public int? MaPhuongTien { get; set; }

    public DateOnly? NgayDangKy { get; set; }

    public DateOnly? NgayBatDau { get; set; }

    public DateOnly? NgayHetHan { get; set; }

    public decimal? GiaMoiThang { get; set; }

    public int? SoThangTinhPhi { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public decimal? TongTienVe => GiaMoiThang * SoThangTinhPhi;

    public bool? VuotDinhMuc { get; set; }

    public string? TrangThai { get; set; }

    public string? GhiChu { get; set; }

    public int? MaCuDanYeuCau { get; set; }
    public int? MaNguoiDungXuLy { get; set; }
    public DateTime? ThoiGianXuLy { get; set; }
    public string? LyDoTuChoi { get; set; }
    public CuDan? NguoiGuiYeuCau { get; set; }
    public NguoiDung? NguoiXuLy { get; set; }

    public virtual ICollection<LuotGuiXe> LuotGuiXes { get; set; } = new List<LuotGuiXe>();

    public virtual CanHo? MaCanHoNavigation { get; set; }

    public virtual PhuongTien? MaPhuongTienNavigation { get; set; }
}
