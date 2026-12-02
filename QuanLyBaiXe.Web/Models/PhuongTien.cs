using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class PhuongTien
{
    public int MaPhuongTien { get; set; }

    public int? MaLoaiXe { get; set; }

    public string? BienSo { get; set; }

    public string? HangXe { get; set; }

    public string? MauXe { get; set; }

    public string? AnhPhuongTien { get; set; }

    public string? TrangThai { get; set; }

    public virtual ICollection<CuDanPhuongTien> CuDanPhuongTiens { get; set; } = new List<CuDanPhuongTien>();

    public virtual ICollection<LuotGuiXe> LuotGuiXes { get; set; } = new List<LuotGuiXe>();

    public virtual LoaiXe? MaLoaiXeNavigation { get; set; }

    public virtual ICollection<TheXeThang> TheXeThangs { get; set; } = new List<TheXeThang>();
}
