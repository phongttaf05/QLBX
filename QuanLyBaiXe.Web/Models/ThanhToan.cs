using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class ThanhToan
{
    public int MaThanhToan { get; set; }

    public int? MaLuotGui { get; set; }

    public int? MaNguoiDung { get; set; }

    public decimal? SoTien { get; set; }

    public string? PhuongThucThanhToan { get; set; }

    public DateTime? ThoiGianThanhToan { get; set; }

    public string? MaGiaoDich { get; set; }

    public string? TrangThaiThanhToan { get; set; }

    public string? GhiChu { get; set; }

    public virtual LuotGuiXe? MaLuotGuiNavigation { get; set; }

    public virtual NguoiDung? MaNguoiDungNavigation { get; set; }
}
