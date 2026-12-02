-- Chạy trên cơ sở dữ liệu QuanLyBaiXe hiện có trước khi khởi động bản web mới.
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.LanXe', N'U') IS NULL
BEGIN
    -- Nếu danh mục dùng tên khác, điền mã từ bảng dbo.LoaiXe vào hai biến này.
    DECLARE @OTo int = NULL, @XeMay int = NULL;

    IF @OTo IS NULL
        SELECT @OTo = CASE WHEN COUNT(*) = 1 THEN MIN(MaLoaiXe) END
        FROM dbo.LoaiXe
        WHERE LTRIM(RTRIM(TenLoaiXe)) COLLATE Latin1_General_100_CI_AI IN (N'Ô tô', N'Xe ô tô');

    IF @XeMay IS NULL
        SELECT @XeMay = CASE WHEN COUNT(*) = 1 THEN MIN(MaLoaiXe) END
        FROM dbo.LoaiXe
        WHERE LTRIM(RTRIM(TenLoaiXe)) COLLATE Latin1_General_100_CI_AI IN (N'Xe máy', N'Xe mô tô');

    IF @OTo IS NULL OR @XeMay IS NULL OR @OTo = @XeMay
        THROW 50001, N'Cần xác định mã loại ô tô và xe máy trong bảng LoaiXe.', 1;

    CREATE TABLE dbo.LanXe (
        MaLan int NOT NULL CONSTRAINT PK_LanXe PRIMARY KEY,
        TenLan nvarchar(100) NOT NULL,
        Huong nvarchar(20) NOT NULL CONSTRAINT CK_LanXe_Huong CHECK (Huong IN (N'CONG_VAO', N'CONG_RA')),
        MaLoaiXe int NOT NULL CONSTRAINT FK_LanXe_LoaiXe REFERENCES dbo.LoaiXe(MaLoaiXe),
        CONSTRAINT UQ_LanXe_Huong_LoaiXe UNIQUE (Huong, MaLoaiXe)
    );

    INSERT INTO dbo.LanXe (MaLan, TenLan, Huong, MaLoaiXe)
    VALUES (1, N'Làn ô tô', N'CONG_VAO', @OTo),
           (2, N'Làn xe máy', N'CONG_VAO', @XeMay),
           (3, N'Làn ô tô', N'CONG_RA', @OTo),
           (4, N'Làn xe máy', N'CONG_RA', @XeMay);
END;

IF COL_LENGTH(N'dbo.Camera', N'MaLan') IS NULL
    ALTER TABLE dbo.Camera ADD MaLan int NULL CONSTRAINT FK_Camera_LanXe REFERENCES dbo.LanXe(MaLan);

IF COL_LENGTH(N'dbo.LuotGuiXe', N'MaLanVao') IS NULL
    ALTER TABLE dbo.LuotGuiXe ADD MaLanVao int NULL CONSTRAINT FK_LuotGuiXe_LanVao REFERENCES dbo.LanXe(MaLan);

IF COL_LENGTH(N'dbo.LuotGuiXe', N'MaLanRa') IS NULL
    ALTER TABLE dbo.LuotGuiXe ADD MaLanRa int NULL CONSTRAINT FK_LuotGuiXe_LanRa REFERENCES dbo.LanXe(MaLan);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.LuotGuiXe') AND name = N'UX_LuotGuiXe_BienSoTrongBai')
BEGIN
    IF EXISTS (
        SELECT BienSoVao FROM dbo.LuotGuiXe
        WHERE TrangThaiLuot = N'TRONG_BAI' AND BienSoVao IS NOT NULL
        GROUP BY BienSoVao HAVING COUNT(*) > 1
    )
        THROW 50002, N'Cần xử lý các lượt đang mở trùng biển số trước khi nâng cấp.', 1;

    CREATE UNIQUE INDEX UX_LuotGuiXe_BienSoTrongBai ON dbo.LuotGuiXe(BienSoVao)
        WHERE TrangThaiLuot = N'TRONG_BAI' AND BienSoVao IS NOT NULL;
END;

COMMIT TRANSACTION;
