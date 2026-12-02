SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.LoaiXe', N'NhomGiamSat') IS NULL
    ALTER TABLE dbo.LoaiXe ADD NhomGiamSat nvarchar(10) NULL;
IF COL_LENGTH(N'dbo.LoaiXe', N'SoChoToiDa') IS NULL
    ALTER TABLE dbo.LoaiXe ADD SoChoToiDa int NULL;

EXEC sys.sp_executesql N'
IF NOT EXISTS (SELECT 1 FROM dbo.LoaiXe WHERE NhomGiamSat = N''OTO'')
BEGIN
    UPDATE dbo.LoaiXe SET NhomGiamSat = N''OTO'', SoChoToiDa = 10
    WHERE LTRIM(RTRIM(TenLoaiXe)) COLLATE Latin1_General_100_CI_AI IN (N''Ô tô'', N''Xe ô tô'');
    IF @@ROWCOUNT <> 1 THROW 50004, N''Cần đúng một loại ô tô để cấu hình sức chứa.'', 1;
END;
IF NOT EXISTS (SELECT 1 FROM dbo.LoaiXe WHERE NhomGiamSat = N''XE_MAY'')
BEGIN
    UPDATE dbo.LoaiXe SET NhomGiamSat = N''XE_MAY''
    WHERE LTRIM(RTRIM(TenLoaiXe)) COLLATE Latin1_General_100_CI_AI IN (N''Xe máy'', N''Xe mô tô'');
    IF @@ROWCOUNT <> 1 THROW 50005, N''Cần đúng một loại xe máy để đếm lượt đang gửi.'', 1;
END;

IF OBJECT_ID(N''dbo.CK_LoaiXe_NhomVaSucChua'', N''C'') IS NULL
    ALTER TABLE dbo.LoaiXe ADD CONSTRAINT CK_LoaiXe_NhomVaSucChua CHECK (
        (NhomGiamSat IS NULL AND SoChoToiDa IS NULL) OR
        (NhomGiamSat IS NOT NULL AND NhomGiamSat = N''XE_MAY'' AND SoChoToiDa IS NULL) OR
        (NhomGiamSat IS NOT NULL AND NhomGiamSat = N''OTO'' AND SoChoToiDa IS NOT NULL AND SoChoToiDa >= 0)
    );
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N''dbo.LoaiXe'') AND name = N''UX_LoaiXe_NhomGiamSat'')
    CREATE UNIQUE INDEX UX_LoaiXe_NhomGiamSat ON dbo.LoaiXe(NhomGiamSat) WHERE NhomGiamSat IS NOT NULL;
';

COMMIT TRANSACTION;
