SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.LoaiXe', N'GiaVeThang') IS NULL
    ALTER TABLE dbo.LoaiXe ADD GiaVeThang decimal(18, 2) NULL;

IF COL_LENGTH(N'dbo.TheXeThang', N'GiaMoiThang') IS NULL
    ALTER TABLE dbo.TheXeThang ADD GiaMoiThang decimal(18, 2) NULL;

IF COL_LENGTH(N'dbo.TheXeThang', N'SoThangTinhPhi') IS NULL
    ALTER TABLE dbo.TheXeThang ADD SoThangTinhPhi int NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.TheXeThang') AND name = N'IX_TheXeThang_PhuongTien_Ky')
    CREATE INDEX IX_TheXeThang_PhuongTien_Ky ON dbo.TheXeThang (MaPhuongTien, NgayBatDau, NgayHetHan);

COMMIT TRANSACTION;
