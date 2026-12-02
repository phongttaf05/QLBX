using System;
using System.Collections.Generic;

namespace QuanLyBaiXe.Web.Models;

public partial class PhanQuyen
{
    public int MaQuyen { get; set; }

    public string? TenQuyen { get; set; }

    public string? MoTa { get; set; }

    public virtual ICollection<NguoiDung> NguoiDungs { get; set; } = new List<NguoiDung>();
}
