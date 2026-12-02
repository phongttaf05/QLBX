using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class CauHinhGiaVeBuoi
{
    public int MaCauHinh { get; set; }

    public int? MaLoaiXe { get; set; }

    public string? TenKhungGio { get; set; }

    public TimeOnly? GioBatDau { get; set; }

    public TimeOnly? GioKetThuc { get; set; }

    public decimal? GiaTien { get; set; }

    public DateOnly? NgayApDung { get; set; }

    public DateOnly? NgayKetThuc { get; set; }

    public string? MoTa { get; set; }

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaCauHinhRaNavigations { get; set; } = new List<LuotGuiXe>();

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaCauHinhVaoNavigations { get; set; } = new List<LuotGuiXe>();

    public virtual LoaiXe? MaLoaiXeNavigation { get; set; }
}
