using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class KetQuaNhanDang
{
    public int MaNhanDang { get; set; }

    public int? MaLuotGui { get; set; }

    public int? MaCamera { get; set; }

    public string? LoaiNhanDang { get; set; }

    public string? GiaTriNhanDang { get; set; }

    public double? DoTinCay { get; set; }

    public string? DuongDanAnh { get; set; }

    public string? KetQuaXacThuc { get; set; }

    public DateTime? ThoiGianNhanDang { get; set; }

    public virtual ICollection<CanhBao> CanhBaos { get; set; } = new List<CanhBao>();

    public virtual Camera? MaCameraNavigation { get; set; }

    public virtual LuotGuiXe? MaLuotGuiNavigation { get; set; }
}
