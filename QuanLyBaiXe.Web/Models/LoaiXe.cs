using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class LoaiXe
{
    public const string NhomOTo = "OTO";
    public const string NhomXeMay = "XE_MAY";

    public int MaLoaiXe { get; set; }

    public string? TenLoaiXe { get; set; }

    public decimal? GiaCoBan { get; set; }

    public decimal? GiaVeThang { get; set; }

    public string? MoTa { get; set; }
    public string? NhomGiamSat { get; set; }
    public int? SoChoToiDa { get; set; }

    public virtual ICollection<CauHinhGiaVeBuoi> CauHinhGiaVeBuois { get; set; } = new List<CauHinhGiaVeBuoi>();

    public virtual ICollection<LuotGuiXe> LuotGuiXes { get; set; } = new List<LuotGuiXe>();

    public virtual ICollection<PhuongTien> PhuongTiens { get; set; } = new List<PhuongTien>();
}
