using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class NhatKyHeThong
{
    public int MaNhatKy { get; set; }

    public int? MaNguoiDung { get; set; }

    public string? HanhDong { get; set; }

    public string? MoTaChiTiet { get; set; }

    public DateTime? ThoiGianTao { get; set; }

    public virtual NguoiDung? MaNguoiDungNavigation { get; set; }
}
