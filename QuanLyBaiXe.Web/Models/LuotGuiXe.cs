using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class LuotGuiXe
{
    public int MaLuotGui { get; set; }

    public int? MaThe { get; set; }

    public int? MaPhuongTien { get; set; }

    public int? MaLoaiXe { get; set; }

    public string? LoaiVe { get; set; }

    public string? BienSoVao { get; set; }

    public string? AnhXeVao { get; set; }

    public string? AnhMatVao { get; set; }

    public DateTime? ThoiGianVao { get; set; }

    public string? BienSoRa { get; set; }

    public string? AnhXeRa { get; set; }

    public string? AnhMatRa { get; set; }

    public DateTime? ThoiGianRa { get; set; }

    public int? MaBaoVeVao { get; set; }

    public int? MaBaoVeRa { get; set; }

    public int? MaCameraVao { get; set; }

    public int? MaCameraRa { get; set; }

    public int? MaLanVao { get; set; }
    public int? MaLanRa { get; set; }
    public virtual LanXe? LanVao { get; set; }
    public virtual LanXe? LanRa { get; set; }

    public string? PhuongThucXacThucVao { get; set; }

    public string? PhuongThucXacThucRa { get; set; }

    public bool? KhopKhuonMat { get; set; }

    public string? LyDoMoTay { get; set; }

    public decimal? TienThanhToan { get; set; }

    public string? TrangThaiThanhToan { get; set; }

    public string? TrangThaiLuot { get; set; }

    public int? MaCauHinhVao { get; set; }

    public int? MaCauHinhRa { get; set; }

    public virtual ICollection<CanhBao> CanhBaos { get; set; } = new List<CanhBao>();

    public virtual ICollection<KetQuaNhanDang> KetQuaNhanDangs { get; set; } = new List<KetQuaNhanDang>();

    public virtual NguoiDung? MaBaoVeRaNavigation { get; set; }

    public virtual NguoiDung? MaBaoVeVaoNavigation { get; set; }

    public virtual Camera? MaCameraRaNavigation { get; set; }

    public virtual Camera? MaCameraVaoNavigation { get; set; }

    public virtual CauHinhGiaVeBuoi? MaCauHinhRaNavigation { get; set; }

    public virtual CauHinhGiaVeBuoi? MaCauHinhVaoNavigation { get; set; }

    public virtual LoaiXe? MaLoaiXeNavigation { get; set; }

    public virtual PhuongTien? MaPhuongTienNavigation { get; set; }

    public virtual TheXeThang? MaTheNavigation { get; set; }

    public virtual ICollection<ThanhToan> ThanhToans { get; set; } = new List<ThanhToan>();
}
