SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.LanXe', N'U') IS NULL
    THROW 50003, N'Cần chạy 01_ThemBonLanXe.sql trước.', 1;

IF COLUMNPROPERTY(OBJECT_ID(N'dbo.LanXe'), N'MaLoaiXe', 'AllowsNull') = 0
BEGIN
    ALTER TABLE dbo.LanXe DROP CONSTRAINT UQ_LanXe_Huong_LoaiXe;
    ALTER TABLE dbo.LanXe ALTER COLUMN MaLoaiXe int NULL;
    ALTER TABLE dbo.LanXe ADD CONSTRAINT UQ_LanXe_Huong_LoaiXe UNIQUE (Huong, MaLoaiXe);
END;

DECLARE @MaLanMoi int;
SELECT @MaLanMoi = ISNULL(MAX(MaLan), 0) + 1 FROM dbo.LanXe WITH (UPDLOCK, HOLDLOCK);

IF NOT EXISTS (SELECT 1 FROM dbo.LanXe WHERE Huong = N'CONG_VAO' AND MaLoaiXe IS NULL)
    INSERT INTO dbo.LanXe (MaLan, TenLan, Huong, MaLoaiXe)
    VALUES (@MaLanMoi, N'Làn vào tổng hợp', N'CONG_VAO', NULL);

IF NOT EXISTS (SELECT 1 FROM dbo.LanXe WHERE Huong = N'CONG_RA' AND MaLoaiXe IS NULL)
    INSERT INTO dbo.LanXe (MaLan, TenLan, Huong, MaLoaiXe)
    VALUES (@MaLanMoi + 1, N'Làn ra tổng hợp', N'CONG_RA', NULL);

COMMIT TRANSACTION;
