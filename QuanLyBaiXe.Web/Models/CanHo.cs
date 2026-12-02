using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class CanHo
{
    public int MaCanHo { get; set; }

    public string? SoCanHo { get; set; }

    public string? ToaNha { get; set; }

    public int? Tang { get; set; }

    public string? TenChuHo { get; set; }

    public string? SoDienThoai { get; set; }

    public virtual ICollection<CuDan> CuDans { get; set; } = new List<CuDan>();

    public virtual ICollection<TheXeThang> TheXeThangs { get; set; } = new List<TheXeThang>();
}
