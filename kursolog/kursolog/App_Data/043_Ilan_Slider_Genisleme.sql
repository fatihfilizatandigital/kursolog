SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 043_Ilan_Slider_Genisleme.sql
-- Ilan moderasyon kolonlari, KursVitrinKampanya genisletmeleri (konum kapsami + personel slider'i).

------------------------------------------------------------
-- dbo.Ilan: onay durumu ve kritik alan hash
------------------------------------------------------------
IF OBJECT_ID(N'dbo.Ilan', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Ilan', N'OnayDurumu') IS NULL
        ALTER TABLE dbo.Ilan ADD OnayDurumu TINYINT NOT NULL CONSTRAINT DF_Ilan_OnayDurumu DEFAULT 1;
    IF COL_LENGTH(N'dbo.Ilan', N'OnayNotu') IS NULL
        ALTER TABLE dbo.Ilan ADD OnayNotu NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Ilan', N'SonOnayTarihi') IS NULL
        ALTER TABLE dbo.Ilan ADD SonOnayTarihi DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.Ilan', N'SonOnaylayanKullaniciId') IS NULL
        ALTER TABLE dbo.Ilan ADD SonOnaylayanKullaniciId INT NULL;
    IF COL_LENGTH(N'dbo.Ilan', N'KritikAlanHash') IS NULL
        ALTER TABLE dbo.Ilan ADD KritikAlanHash NVARCHAR(64) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Ilan_OnayDurumu' AND object_id = OBJECT_ID(N'dbo.Ilan'))
    CREATE INDEX IX_Ilan_OnayDurumu ON dbo.Ilan(OnayDurumu);
GO

------------------------------------------------------------
-- dbo.KursVitrinKampanya: konum kapsami + personel slider'i
------------------------------------------------------------
IF OBJECT_ID(N'dbo.KursVitrinKampanya', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'HedefTip') IS NULL
        ALTER TABLE dbo.KursVitrinKampanya ADD HedefTip TINYINT NOT NULL CONSTRAINT DF_KursVitrinKampanya_HedefTip DEFAULT 1;
    IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'HedefKodlarJson') IS NULL
        ALTER TABLE dbo.KursVitrinKampanya ADD HedefKodlarJson NVARCHAR(MAX) NULL;
    IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'OlusturanRol') IS NULL
        ALTER TABLE dbo.KursVitrinKampanya ADD OlusturanRol TINYINT NOT NULL CONSTRAINT DF_KursVitrinKampanya_OlusturanRol DEFAULT 1;
    IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'YonlendirmeUrl') IS NULL
        ALTER TABLE dbo.KursVitrinKampanya ADD YonlendirmeUrl NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'Baslik') IS NULL
        ALTER TABLE dbo.KursVitrinKampanya ADD Baslik NVARCHAR(200) NULL;
END
GO

-- KursId'yi NULL'a izin verecek sekilde guncelle (personel slider'inda kurs zorunlu degil).
-- FK varsa once kaldir, ALTER COLUMN, FK'yi NOCHECK ile geri ekle.
IF EXISTS (SELECT 1 FROM sys.columns c
           WHERE c.object_id = OBJECT_ID(N'dbo.KursVitrinKampanya') AND c.name = N'KursId' AND c.is_nullable = 0)
BEGIN
    DECLARE @fkName SYSNAME;
    SELECT @fkName = fk.name
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'dbo.KursVitrinKampanya')
      AND EXISTS (SELECT 1 FROM sys.foreign_key_columns fkc
                  WHERE fkc.constraint_object_id = fk.object_id
                    AND fkc.parent_column_id = (SELECT column_id FROM sys.columns
                                                 WHERE object_id = OBJECT_ID(N'dbo.KursVitrinKampanya') AND name = N'KursId'));
    IF @fkName IS NOT NULL
        EXEC ('ALTER TABLE dbo.KursVitrinKampanya DROP CONSTRAINT ' + @fkName);

    ALTER TABLE dbo.KursVitrinKampanya ALTER COLUMN KursId INT NULL;

    -- FK yeniden olustur (sadece yoksa)
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                   WHERE parent_object_id = OBJECT_ID(N'dbo.KursVitrinKampanya')
                     AND referenced_object_id = OBJECT_ID(N'dbo.Kurs'))
    BEGIN
        ALTER TABLE dbo.KursVitrinKampanya
            ADD CONSTRAINT FK_KursVitrinKampanya_Kurs
            FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id);
    END
END
GO

PRINT N'043 ilan onay + slider genisletme hazirlandi.';
GO
