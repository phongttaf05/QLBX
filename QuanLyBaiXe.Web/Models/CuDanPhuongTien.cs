using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class CuDanPhuongTien
{
    public int MaCuDanPhuongTien { get; set; }

    public int? MaCuDan { get; set; }

    public int? MaPhuongTien { get; set; }

    public string? MoiQuanHe { get; set; }

    public DateTime? NgayDangKy { get; set; }

    public virtual CuDan? MaCuDanNavigation { get; set; }

    public virtual PhuongTien? MaPhuongTienNavigation { get; set; }
}
