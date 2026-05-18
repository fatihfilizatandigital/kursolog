SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.KurumUrun', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumUrun
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_KurumUrun PRIMARY KEY,
        KurumId INT NOT NULL,
        Ad NVARCHAR(300) NOT NULL,
        Slug NVARCHAR(120) NULL,
        KisaAciklama NVARCHAR(500) NULL,
        Aciklama NVARCHAR(MAX) NULL,
        Fiyat DECIMAL(18,2) NULL,
        KategoriId INT NULL,
        Online BIT NOT NULL CONSTRAINT DF_KurumUrun_Online DEFAULT (1),
        KapakGorsel NVARCHAR(500) NULL,
        KonumSehir NVARCHAR(120) NULL,
        KonumIlce NVARCHAR(120) NULL,
        KonumAdres NVARCHAR(500) NULL,
        KonumEnlem DECIMAL(10,7) NULL,
        KonumBoylam DECIMAL(10,7) NULL,
        Aktif BIT NOT NULL CONSTRAINT DF_KurumUrun_Aktif DEFAULT (1),
        OlusturmaTarihi DATETIME NOT NULL CONSTRAINT DF_KurumUrun_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME NULL
    );

    ALTER TABLE dbo.KurumUrun
        ADD CONSTRAINT FK_KurumUrun_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id);

    IF OBJECT_ID(N'dbo.Kategori', N'U') IS NOT NULL
    BEGIN
        ALTER TABLE dbo.KurumUrun
            ADD CONSTRAINT FK_KurumUrun_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id);
    END

    CREATE INDEX IX_KurumUrun_KurumId ON dbo.KurumUrun(KurumId);
END
GO

IF COL_LENGTH(N'dbo.Kurs', N'UrunId') IS NULL
    ALTER TABLE dbo.Kurs ADD UrunId INT NULL;
GO

IF COL_LENGTH(N'dbo.Kurs', N'Kontenjan') IS NULL
    ALTER TABLE dbo.Kurs ADD Kontenjan INT NULL;
GO

IF COL_LENGTH(N'dbo.Kurs', N'IlanBaslangicTarihi') IS NULL
    ALTER TABLE dbo.Kurs ADD IlanBaslangicTarihi DATETIME NULL;
GO

IF COL_LENGTH(N'dbo.Kurs', N'IlanBitisTarihi') IS NULL
    ALTER TABLE dbo.Kurs ADD IlanBitisTarihi DATETIME NULL;
GO

IF COL_LENGTH(N'dbo.Kurs', N'IlanEkAciklama') IS NULL
    ALTER TABLE dbo.Kurs ADD IlanEkAciklama NVARCHAR(MAX) NULL;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_Kurs_KurumUrun'
)
AND OBJECT_ID(N'dbo.KurumUrun', N'U') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Kurs WITH NOCHECK
        ADD CONSTRAINT FK_Kurs_KurumUrun FOREIGN KEY (UrunId) REFERENCES dbo.KurumUrun(Id);
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Kurs_UrunId'
      AND object_id = OBJECT_ID(N'dbo.Kurs')
)
BEGIN
    CREATE INDEX IX_Kurs_UrunId ON dbo.Kurs(UrunId);
END
GO

PRINT N'022_Kurum_Urun_Ilan.sql tamamlandi.';
