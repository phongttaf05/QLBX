using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class CanhBao
{
    public int MaCanhBao { get; set; }

    public int? MaLuotGui { get; set; }

    public int? MaNhanDang { get; set; }

    public int? MaNguoiDungXuLy { get; set; }

    public string? LoaiCanhBao { get; set; }

    public string? NoiDung { get; set; }

    public string? MucDo { get; set; }

    public string? TrangThai { get; set; }

    public DateTime? ThoiGianTao { get; set; }

    public DateTime? ThoiGianXuLy { get; set; }

    public string? KetQuaXuLy { get; set; }

    public virtual LuotGuiXe? MaLuotGuiNavigation { get; set; }

    public virtual NguoiDung? MaNguoiDungXuLyNavigation { get; set; }

    public virtual KetQuaNhanDang? MaNhanDangNavigation { get; set; }
}
