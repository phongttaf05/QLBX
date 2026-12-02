SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.TheXeThang', N'MaCuDanYeuCau') IS NULL
    ALTER TABLE dbo.TheXeThang ADD MaCuDanYeuCau int NULL
        CONSTRAINT FK_TheXeThang_CuDanYeuCau REFERENCES dbo.CuDan(MaCuDan) ON DELETE SET NULL;
IF COL_LENGTH(N'dbo.TheXeThang', N'MaNguoiDungXuLy') IS NULL
    ALTER TABLE dbo.TheXeThang ADD MaNguoiDungXuLy int NULL
        CONSTRAINT FK_TheXeThang_NguoiDungXuLy REFERENCES dbo.NguoiDung(MaNguoiDung) ON DELETE SET NULL;
IF COL_LENGTH(N'dbo.TheXeThang', N'ThoiGianXuLy') IS NULL
    ALTER TABLE dbo.TheXeThang ADD ThoiGianXuLy datetime2(0) NULL;
IF COL_LENGTH(N'dbo.TheXeThang', N'LyDoTuChoi') IS NULL
    ALTER TABLE dbo.TheXeThang ADD LyDoTuChoi nvarchar(500) NULL;

COMMIT TRANSACTION;
