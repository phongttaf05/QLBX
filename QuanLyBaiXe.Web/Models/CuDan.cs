using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class CuDan
{
    public int MaCuDan { get; set; }

    public int? MaCanHo { get; set; }

    public string? HoTen { get; set; }

    public string? SoCccd { get; set; }

    public string? SoDienThoai { get; set; }

    public string? Email { get; set; }

    public string? DuongDanKhuonMat { get; set; }

    public bool? LaChuHo { get; set; }

    public string? TrangThai { get; set; }

    public virtual ICollection<CuDanPhuongTien> CuDanPhuongTiens { get; set; } = new List<CuDanPhuongTien>();

    public virtual CanHo? MaCanHoNavigation { get; set; }

    public virtual ICollection<NguoiDung> NguoiDungs { get; set; } = new List<NguoiDung>();
}
