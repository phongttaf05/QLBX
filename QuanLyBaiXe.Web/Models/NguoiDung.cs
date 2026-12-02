using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class NguoiDung
{
    public int MaNguoiDung { get; set; }

    public string? TenDangNhap { get; set; }

    public string? MatKhauMaHoa { get; set; }

    public string? HoTen { get; set; }

    public string? Email { get; set; }

    public string? SoDienThoai { get; set; }

    public int? MaQuyen { get; set; }

    public int? MaCuDan { get; set; }

    public string? TrangThai { get; set; }

    public DateTime? NgayTao { get; set; }

    public virtual ICollection<CanhBao> CanhBaos { get; set; } = new List<CanhBao>();

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaBaoVeRaNavigations { get; set; } = new List<LuotGuiXe>();

    public virtual ICollection<LuotGuiXe> LuotGuiXeMaBaoVeVaoNavigations { get; set; } = new List<LuotGuiXe>();

    public virtual CuDan? MaCuDanNavigation { get; set; }

    public virtual PhanQuyen? MaQuyenNavigation { get; set; }

    public virtual ICollection<NhatKyHeThong> NhatKyHeThongs { get; set; } = new List<NhatKyHeThong>();

    public virtual ICollection<ThanhToan> ThanhToans { get; set; } = new List<ThanhToan>();
}
