SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 042_Kurum_Profil_Detay.sql
-- dbo.Kurum'a kapak gorseli, sosyal medya, calisma saatleri ve gorunurluk bayraklari ekler.
-- Ayrica halka acik iletisim formu mesajlari icin dbo.KurumIletisimMesaj tablosu olusturur.

IF OBJECT_ID(N'dbo.Kurum', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Kurum', N'KapakGorselUrl') IS NULL
        ALTER TABLE dbo.Kurum ADD KapakGorselUrl NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'WebSitesi') IS NULL
        ALTER TABLE dbo.Kurum ADD WebSitesi NVARCHAR(300) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'WhatsappNumara') IS NULL
        ALTER TABLE dbo.Kurum ADD WhatsappNumara NVARCHAR(30) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'Instagram') IS NULL
        ALTER TABLE dbo.Kurum ADD Instagram NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'Facebook') IS NULL
        ALTER TABLE dbo.Kurum ADD Facebook NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'Youtube') IS NULL
        ALTER TABLE dbo.Kurum ADD Youtube NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'LinkedIn') IS NULL
        ALTER TABLE dbo.Kurum ADD LinkedIn NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.Kurum', N'CalismaSaatleriJson') IS NULL
        ALTER TABLE dbo.Kurum ADD CalismaSaatleriJson NVARCHAR(MAX) NULL;

    IF COL_LENGTH(N'dbo.Kurum', N'EmailGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD EmailGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_EmailGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'TelefonGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD TelefonGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_TelefonGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'WhatsappGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD WhatsappGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_WhatsappGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'AdresGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD AdresGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_AdresGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'KonumGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD KonumGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_KonumGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'WebGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD WebGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_WebGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'SosyalGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD SosyalGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_SosyalGoster DEFAULT 1;
    IF COL_LENGTH(N'dbo.Kurum', N'CalismaSaatleriGosterilsinMi') IS NULL
        ALTER TABLE dbo.Kurum ADD CalismaSaatleriGosterilsinMi BIT NOT NULL CONSTRAINT DF_Kurum_CalismaGoster DEFAULT 1;
END
GO

IF OBJECT_ID(N'dbo.KurumIletisimMesaj', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumIletisimMesaj (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId             INT NOT NULL,
        GonderenKullaniciId INT NULL,
        AdSoyad             NVARCHAR(150) NOT NULL,
        Email               NVARCHAR(256) NULL,
        Telefon             NVARCHAR(30) NULL,
        Konu                NVARCHAR(200) NULL,
        Mesaj               NVARCHAR(MAX) NOT NULL,
        OkundumMi           BIT NOT NULL CONSTRAINT DF_KurumIletisimMesaj_Okundu DEFAULT 0,
        IpAdresi            NVARCHAR(60) NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_KurumIletisimMesaj_Olusturma DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KurumIletisimMesaj_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KurumIletisimMesaj_Kullanici FOREIGN KEY (GonderenKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KurumIletisimMesaj_Kurum' AND object_id = OBJECT_ID(N'dbo.KurumIletisimMesaj'))
    CREATE INDEX IX_KurumIletisimMesaj_Kurum ON dbo.KurumIletisimMesaj(KurumId, OlusturmaTarihi DESC);
GO

PRINT N'042 kurum profil detay alanlari hazirlandi.';
GO
