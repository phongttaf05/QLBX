using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace QuanLyBaiXe.Web.Models;

public partial class QuanLyBaiXeContext : DbContext
{
    public QuanLyBaiXeContext()
    {
    }

    public QuanLyBaiXeContext(DbContextOptions<QuanLyBaiXeContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Camera> Cameras { get; set; }

    public virtual DbSet<CanHo> CanHos { get; set; }

    public virtual DbSet<CanhBao> CanhBaos { get; set; }

    public virtual DbSet<CauHinhGiaVeBuoi> CauHinhGiaVeBuois { get; set; }

    public virtual DbSet<CuDan> CuDans { get; set; }

    public virtual DbSet<CuDanPhuongTien> CuDanPhuongTiens { get; set; }

    public virtual DbSet<KetQuaNhanDang> KetQuaNhanDangs { get; set; }

    public virtual DbSet<LoaiXe> LoaiXes { get; set; }

    public virtual DbSet<LanXe> LanXes { get; set; }

    public virtual DbSet<LuotGuiXe> LuotGuiXes { get; set; }

    public virtual DbSet<NguoiDung> NguoiDungs { get; set; }

    public virtual DbSet<NhatKyHeThong> NhatKyHeThongs { get; set; }

    public virtual DbSet<PhanQuyen> PhanQuyens { get; set; }

    public virtual DbSet<PhuongTien> PhuongTiens { get; set; }

    public virtual DbSet<ThanhToan> ThanhToans { get; set; }

    public virtual DbSet<TheXeThang> TheXeThangs { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
    {
        if (!optionsBuilder.IsConfigured)
            optionsBuilder.UseSqlServer("Server=localhost;Database=QuanLyBaiXe;User ID=sa;Password=123456;TrustServerCertificate=True;");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LanXe>(entity =>
        {
            entity.ToTable("LanXe");
            entity.HasKey(e => e.MaLan);
            entity.Property(e => e.MaLan).ValueGeneratedNever();
            entity.Property(e => e.TenLan).HasMaxLength(100);
            entity.Property(e => e.Huong).HasMaxLength(20);
            entity.HasIndex(e => new { e.Huong, e.MaLoaiXe }).IsUnique().HasFilter(null);
            entity.HasOne<LoaiXe>().WithMany().HasForeignKey(e => e.MaLoaiXe).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Camera>(entity =>
        {
            entity.HasKey(e => e.MaCamera).HasName("PK__Camera__C7F02A389DD9C12D");

            entity.ToTable("Camera");

            entity.Property(e => e.DiaChiIp)
                .HasMaxLength(100)
                .HasColumnName("DiaChiIp");
            entity.Property(e => e.LoaiCamera).HasMaxLength(50);
            entity.Property(e => e.TenCamera).HasMaxLength(150);
            entity.Property(e => e.TrangThai).HasMaxLength(50);
            entity.Property(e => e.ViTri).HasMaxLength(255);
            entity.HasOne(e => e.Lan).WithMany().HasForeignKey(e => e.MaLan);
        });

        modelBuilder.Entity<CanHo>(entity =>
        {
            entity.HasKey(e => e.MaCanHo).HasName("PK__CanHo__400495C594257FB5");

            entity.ToTable("CanHo");

            entity.Property(e => e.SoCanHo).HasMaxLength(50);
            entity.Property(e => e.SoDienThoai).HasMaxLength(20);
            entity.Property(e => e.TenChuHo).HasMaxLength(150);
            entity.Property(e => e.ToaNha).HasMaxLength(100);
        });

        modelBuilder.Entity<CanhBao>(entity =>
        {
            entity.HasKey(e => e.MaCanhBao).HasName("PK__CanhBao__73C23D93CB3E53DE");

            entity.ToTable("CanhBao");

            entity.Property(e => e.LoaiCanhBao).HasMaxLength(100);
            entity.Property(e => e.MucDo).HasMaxLength(50);
            entity.Property(e => e.TrangThai).HasMaxLength(50);

            entity.HasOne(d => d.MaLuotGuiNavigation).WithMany(p => p.CanhBaos)
                .HasForeignKey(d => d.MaLuotGui)
                .HasConstraintName("FK__CanhBao__MaLuotG__534D60F1");

            entity.HasOne(d => d.MaNguoiDungXuLyNavigation).WithMany(p => p.CanhBaos)
                .HasForeignKey(d => d.MaNguoiDungXuLy)
                .HasConstraintName("FK__CanhBao__MaNguoi__5535A963");

            entity.HasOne(d => d.MaNhanDangNavigation).WithMany(p => p.CanhBaos)
                .HasForeignKey(d => d.MaNhanDang)
                .HasConstraintName("FK__CanhBao__MaNhanD__5441852A");
        });

        modelBuilder.Entity<CauHinhGiaVeBuoi>(entity =>
        {
            entity.HasKey(e => e.MaCauHinh).HasName("PK__CauHinhG__F0685B7D2AC78CFE");

            entity.ToTable("CauHinhGiaVeBuoi");

            entity.Property(e => e.GiaTien).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.MoTa).HasMaxLength(255);
            entity.Property(e => e.TenKhungGio).HasMaxLength(100);

            entity.HasOne(d => d.MaLoaiXeNavigation).WithMany(p => p.CauHinhGiaVeBuois)
                .HasForeignKey(d => d.MaLoaiXe)
                .HasConstraintName("FK__CauHinhGi__MaLoa__3E52440B");
        });

        modelBuilder.Entity<CuDan>(entity =>
        {
            entity.HasKey(e => e.MaCuDan).HasName("PK__CuDan__080D9BC6E737862F");

            entity.ToTable("CuDan");

            entity.Property(e => e.DuongDanKhuonMat).HasMaxLength(500);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.HoTen).HasMaxLength(150);
            entity.Property(e => e.SoCccd)
                .HasMaxLength(20)
                .HasColumnName("SoCccd");
            entity.Property(e => e.SoDienThoai).HasMaxLength(20);
            entity.Property(e => e.TrangThai).HasMaxLength(50);

            entity.HasOne(d => d.MaCanHoNavigation).WithMany(p => p.CuDans)
                .HasForeignKey(d => d.MaCanHo)
                .HasConstraintName("FK__CuDan__MaCanHo__2E1BDC42");
        });

        modelBuilder.Entity<CuDanPhuongTien>(entity =>
        {
            entity.HasKey(e => e.MaCuDanPhuongTien).HasName("PK__CuDan_Ph__ABE101D8252E5242");

            entity.ToTable("CuDan_PhuongTien");

            entity.Property(e => e.MoiQuanHe).HasMaxLength(100);

            entity.HasOne(d => d.MaCuDanNavigation).WithMany(p => p.CuDanPhuongTiens)
                .HasForeignKey(d => d.MaCuDan)
                .HasConstraintName("FK__CuDan_Phu__MaCuD__36B12243");

            entity.HasOne(d => d.MaPhuongTienNavigation).WithMany(p => p.CuDanPhuongTiens)
                .HasForeignKey(d => d.MaPhuongTien)
                .HasConstraintName("FK__CuDan_Phu__MaPhu__37A5467C");
        });

        modelBuilder.Entity<KetQuaNhanDang>(entity =>
        {
            entity.HasKey(e => e.MaNhanDang).HasName("PK__KetQuaNh__BE38B40E1B55C187");

            entity.ToTable("KetQuaNhanDang");

            entity.Property(e => e.DuongDanAnh).HasMaxLength(500);
            entity.Property(e => e.GiaTriNhanDang).HasMaxLength(255);
            entity.Property(e => e.KetQuaXacThuc).HasMaxLength(100);
            entity.Property(e => e.LoaiNhanDang).HasMaxLength(50);

            entity.HasOne(d => d.MaCameraNavigation).WithMany(p => p.KetQuaNhanDangs)
                .HasForeignKey(d => d.MaCamera)
                .HasConstraintName("FK__KetQuaNha__MaCam__4CA06362");

            entity.HasOne(d => d.MaLuotGuiNavigation).WithMany(p => p.KetQuaNhanDangs)
                .HasForeignKey(d => d.MaLuotGui)
                .HasConstraintName("FK__KetQuaNha__MaLuo__4BAC3F29");
        });

        modelBuilder.Entity<LoaiXe>(entity =>
        {
            entity.HasKey(e => e.MaLoaiXe).HasName("PK__LoaiXe__122512B514330655");

            entity.ToTable("LoaiXe");

            entity.Property(e => e.GiaCoBan).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.GiaVeThang).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.MoTa).HasMaxLength(255);
            entity.Property(e => e.TenLoaiXe).HasMaxLength(100);
            entity.Property(e => e.NhomGiamSat).HasMaxLength(10);
            entity.HasIndex(e => e.NhomGiamSat, "UX_LoaiXe_NhomGiamSat")
                .IsUnique().HasFilter("[NhomGiamSat] IS NOT NULL");
        });

        modelBuilder.Entity<LuotGuiXe>(entity =>
        {
            entity.HasKey(e => e.MaLuotGui).HasName("PK__LuotGuiX__C99FAC5C70C693AB");

            entity.ToTable("LuotGuiXe");
            entity.HasIndex(e => e.BienSoVao, "UX_LuotGuiXe_BienSoTrongBai")
                .IsUnique()
                .HasFilter("[TrangThaiLuot] = N'TRONG_BAI' AND [BienSoVao] IS NOT NULL");

            entity.Property(e => e.AnhMatRa).HasMaxLength(500);
            entity.Property(e => e.AnhMatVao).HasMaxLength(500);
            entity.Property(e => e.AnhXeRa).HasMaxLength(500);
            entity.Property(e => e.AnhXeVao).HasMaxLength(500);
            entity.Property(e => e.BienSoRa).HasMaxLength(30);
            entity.Property(e => e.BienSoVao).HasMaxLength(30);
            entity.Property(e => e.LoaiVe).HasMaxLength(50);
            entity.Property(e => e.PhuongThucXacThucRa).HasMaxLength(100);
            entity.Property(e => e.PhuongThucXacThucVao).HasMaxLength(100);
            entity.Property(e => e.TienThanhToan).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TrangThaiLuot).HasMaxLength(50);
            entity.Property(e => e.TrangThaiThanhToan).HasMaxLength(50).IsConcurrencyToken();
            entity.Property(e => e.TrangThaiLuot).IsConcurrencyToken();
            entity.HasOne(e => e.LanVao).WithMany().HasForeignKey(e => e.MaLanVao);
            entity.HasOne(e => e.LanRa).WithMany().HasForeignKey(e => e.MaLanRa);

            entity.HasOne(d => d.MaBaoVeRaNavigation).WithMany(p => p.LuotGuiXeMaBaoVeRaNavigations)
                .HasForeignKey(d => d.MaBaoVeRa)
                .HasConstraintName("FK__LuotGuiXe__MaBao__46E78A0C");

            entity.HasOne(d => d.MaBaoVeVaoNavigation).WithMany(p => p.LuotGuiXeMaBaoVeVaoNavigations)
                .HasForeignKey(d => d.MaBaoVeVao)
                .HasConstraintName("FK__LuotGuiXe__MaBao__45F365D3");

            entity.HasOne(d => d.MaCameraRaNavigation).WithMany(p => p.LuotGuiXeMaCameraRaNavigations)
                .HasForeignKey(d => d.MaCameraRa)
                .HasConstraintName("FK__LuotGuiXe__MaCam__48CFD27E");

            entity.HasOne(d => d.MaCameraVaoNavigation).WithMany(p => p.LuotGuiXeMaCameraVaoNavigations)
                .HasForeignKey(d => d.MaCameraVao)
                .HasConstraintName("FK__LuotGuiXe__MaCam__47DBAE45");

            entity.HasOne(d => d.MaCauHinhRaNavigation).WithMany(p => p.LuotGuiXeMaCauHinhRaNavigations)
                .HasForeignKey(d => d.MaCauHinhRa)
                .HasConstraintName("FK__LuotGuiXe__MaCau__571DF1D5");

            entity.HasOne(d => d.MaCauHinhVaoNavigation).WithMany(p => p.LuotGuiXeMaCauHinhVaoNavigations)
                .HasForeignKey(d => d.MaCauHinhVao)
                .HasConstraintName("FK__LuotGuiXe__MaCau__5629CD9C");

            entity.HasOne(d => d.MaLoaiXeNavigation).WithMany(p => p.LuotGuiXes)
                .HasForeignKey(d => d.MaLoaiXe)
                .HasConstraintName("FK__LuotGuiXe__MaLoa__44FF419A");

            entity.HasOne(d => d.MaPhuongTienNavigation).WithMany(p => p.LuotGuiXes)
                .HasForeignKey(d => d.MaPhuongTien)
                .HasConstraintName("FK__LuotGuiXe__MaPhu__440B1D61");

            entity.HasOne(d => d.MaTheNavigation).WithMany(p => p.LuotGuiXes)
                .HasForeignKey(d => d.MaThe)
                .HasConstraintName("FK__LuotGuiXe__MaThe__4316F928");
        });

        modelBuilder.Entity<NguoiDung>(entity =>
        {
            entity.HasKey(e => e.MaNguoiDung).HasName("PK__NguoiDun__C539D76249E837AE");

            entity.ToTable("NguoiDung");

            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.HoTen).HasMaxLength(150);
            entity.Property(e => e.MatKhauMaHoa).HasMaxLength(255);
            entity.Property(e => e.SoDienThoai).HasMaxLength(20);
            entity.Property(e => e.TenDangNhap).HasMaxLength(100);
            entity.Property(e => e.TrangThai).HasMaxLength(50);

            entity.HasOne(d => d.MaCuDanNavigation).WithMany(p => p.NguoiDungs)
                .HasForeignKey(d => d.MaCuDan)
                .HasConstraintName("FK__NguoiDung__MaCuD__2F10007B");

            entity.HasOne(d => d.MaQuyenNavigation).WithMany(p => p.NguoiDungs)
                .HasForeignKey(d => d.MaQuyen)
                .HasConstraintName("FK__NguoiDung__MaQuy__267ABA7A");
        });

        modelBuilder.Entity<NhatKyHeThong>(entity =>
        {
            entity.HasKey(e => e.MaNhatKy).HasName("PK__NhatKyHe__E42EF42E70AFC93F");

            entity.ToTable("NhatKyHeThong");

            entity.Property(e => e.HanhDong).HasMaxLength(100);

            entity.HasOne(d => d.MaNguoiDungNavigation).WithMany(p => p.NhatKyHeThongs)
                .HasForeignKey(d => d.MaNguoiDung)
                .HasConstraintName("FK__NhatKyHeT__MaNgu__29572725");
        });

        modelBuilder.Entity<PhanQuyen>(entity =>
        {
            entity.HasKey(e => e.MaQuyen).HasName("PK__PhanQuye__1D4B7ED4ED0C4A5D");

            entity.ToTable("PhanQuyen");

            entity.Property(e => e.MoTa).HasMaxLength(255);
            entity.Property(e => e.TenQuyen).HasMaxLength(100);
        });

        modelBuilder.Entity<PhuongTien>(entity =>
        {
            entity.HasKey(e => e.MaPhuongTien).HasName("PK__PhuongTi__35B6C8B0D4053EED");

            entity.ToTable("PhuongTien");

            entity.Property(e => e.AnhPhuongTien).HasMaxLength(500);
            entity.Property(e => e.BienSo).HasMaxLength(30);
            entity.Property(e => e.HangXe).HasMaxLength(100);
            entity.Property(e => e.MauXe).HasMaxLength(50);
            entity.Property(e => e.TrangThai).HasMaxLength(50);

            entity.HasOne(d => d.MaLoaiXeNavigation).WithMany(p => p.PhuongTiens)
                .HasForeignKey(d => d.MaLoaiXe)
                .HasConstraintName("FK__PhuongTie__MaLoa__33D4B598");
        });

        modelBuilder.Entity<ThanhToan>(entity =>
        {
            entity.HasKey(e => e.MaThanhToan).HasName("PK__ThanhToa__D4B25844254939EB");

            entity.ToTable("ThanhToan");

            entity.Property(e => e.GhiChu).HasMaxLength(500);
            entity.Property(e => e.MaGiaoDich).HasMaxLength(100);
            entity.Property(e => e.PhuongThucThanhToan).HasMaxLength(100);
            entity.Property(e => e.SoTien).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TrangThaiThanhToan).HasMaxLength(50);

            entity.HasOne(d => d.MaLuotGuiNavigation).WithMany(p => p.ThanhToans)
                .HasForeignKey(d => d.MaLuotGui)
                .HasConstraintName("FK__ThanhToan__MaLuo__4F7CD00D");

            entity.HasOne(d => d.MaNguoiDungNavigation).WithMany(p => p.ThanhToans)
                .HasForeignKey(d => d.MaNguoiDung)
                .HasConstraintName("FK__ThanhToan__MaNgu__5070F446");
        });

        modelBuilder.Entity<TheXeThang>(entity =>
        {
            entity.HasKey(e => e.MaThe).HasName("PK__TheXeTha__314EEAAF8F8603D2");

            entity.ToTable("TheXeThang");
            entity.Property(e => e.GiaMoiThang).HasColumnType("decimal(18, 2)");
            entity.HasIndex(e => new { e.MaPhuongTien, e.NgayBatDau, e.NgayHetHan }, "IX_TheXeThang_PhuongTien_Ky");

            entity.Property(e => e.GhiChu).HasMaxLength(500);
            entity.Property(e => e.TrangThai).HasMaxLength(50).IsConcurrencyToken();
            entity.Property(e => e.LyDoTuChoi).HasMaxLength(500);
            entity.Property(e => e.ThoiGianXuLy).HasPrecision(0);
            entity.HasOne(e => e.NguoiGuiYeuCau).WithMany().HasForeignKey(e => e.MaCuDanYeuCau).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.NguoiXuLy).WithMany().HasForeignKey(e => e.MaNguoiDungXuLy).OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(d => d.MaCanHoNavigation).WithMany(p => p.TheXeThangs)
                .HasForeignKey(d => d.MaCanHo)
                .HasConstraintName("FK__TheXeThan__MaCan__3A81B327");

            entity.HasOne(d => d.MaPhuongTienNavigation).WithMany(p => p.TheXeThangs)
                .HasForeignKey(d => d.MaPhuongTien)
                .HasConstraintName("FK__TheXeThan__MaPhu__3B75D760");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
