using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class Camera
{
    public int MaCamera { get; set; }

    public string? TenCamera { get; set; }

    public string? LoaiCamera { get; set; }

    public int? MaLan { get; set; }
    public virtual LanXe? Lan { get; set; }

    public string? ViTri { get; set; }

    public string? DiaChiIp { get; set; }

    public int? CongKetNoi { get; set; }

    public string? TrangThai { get; set; }

    public DateTime? NgayTao { get; set; }

    public virtual ICollection<KetQuaNhanDang> KetQuaNhanDangs { get; set; } = new List<KetQuaNhanDang>();

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaCameraRaNavigations { get; set; } = new List<LuotGuiXe>();

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaCameraVaoNavigations { get; set; } = new List<LuotGuiXe>();
}
