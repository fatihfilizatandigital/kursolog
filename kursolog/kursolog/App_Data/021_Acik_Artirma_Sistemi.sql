USE [Kursolog];
GO

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Kurs', N'SatisTipi') IS NULL
BEGIN
    ALTER TABLE dbo.Kurs ADD SatisTipi TINYINT NOT NULL CONSTRAINT DF_Kurs_SatisTipi DEFAULT (0);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Kurs_SatisTipi')
BEGIN
    ALTER TABLE dbo.Kurs WITH NOCHECK
    ADD CONSTRAINT CK_Kurs_SatisTipi CHECK (SatisTipi IN (0, 1));
END
GO

IF COL_LENGTH(N'dbo.Siparis', N'SiparisTuru') IS NULL
BEGIN
    ALTER TABLE dbo.Siparis ADD SiparisTuru TINYINT NOT NULL CONSTRAINT DF_Siparis_SiparisTuru DEFAULT (0);
END
GO

IF COL_LENGTH(N'dbo.Siparis', N'ReferansTipi') IS NULL
BEGIN
    ALTER TABLE dbo.Siparis ADD ReferansTipi NVARCHAR(40) NULL;
END
GO

IF COL_LENGTH(N'dbo.Siparis', N'ReferansId') IS NULL
BEGIN
    ALTER TABLE dbo.Siparis ADD ReferansId INT NULL;
END
GO

IF COL_LENGTH(N'dbo.SiparisKalem', N'KalemTipi') IS NULL
BEGIN
    ALTER TABLE dbo.SiparisKalem ADD KalemTipi TINYINT NOT NULL CONSTRAINT DF_SiparisKalem_KalemTipi DEFAULT (0);
END
GO

IF COL_LENGTH(N'dbo.SiparisKalem', N'Aciklama') IS NULL
BEGIN
    ALTER TABLE dbo.SiparisKalem ADD Aciklama NVARCHAR(200) NULL;
END
GO

IF OBJECT_ID(N'dbo.AcikArtirma', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AcikArtirma
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AcikArtirma PRIMARY KEY,
        KursId INT NOT NULL,
        Slug NVARCHAR(140) NOT NULL,
        Durum TINYINT NOT NULL CONSTRAINT DF_AcikArtirma_Durum DEFAULT (0),
        BaslangicTarihi DATETIME2 NOT NULL,
        BitisTarihi DATETIME2 NOT NULL,
        AciklanmaTarihi DATETIME2 NULL,
        BaslangicTeklifTutari DECIMAL(18,2) NOT NULL,
        MinimumArtisTutari DECIMAL(18,2) NOT NULL,
        DepozitoTutari DECIMAL(18,2) NOT NULL,
        KazananSayisi INT NOT NULL CONSTRAINT DF_AcikArtirma_KazananSayisi DEFAULT (1),
        SonDakikaPenceresiDakika INT NOT NULL CONSTRAINT DF_AcikArtirma_SonDakika DEFAULT (5),
        UzatmaDakika INT NOT NULL CONSTRAINT DF_AcikArtirma_UzatmaDakika DEFAULT (5),
        MaksimumUzatmaSayisi INT NOT NULL CONSTRAINT DF_AcikArtirma_MaksUzatma DEFAULT (3),
        UygulananUzatmaSayisi INT NOT NULL CONSTRAINT DF_AcikArtirma_UygulananUzatma DEFAULT (0),
        SonGecerliTeklifTutari DECIMAL(18,2) NULL,
        SonTeklifTarihi DATETIME2 NULL,
        SonTeklifKullaniciId INT NULL,
        Aktif BIT NOT NULL CONSTRAINT DF_AcikArtirma_Aktif DEFAULT (1),
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_AcikArtirma_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_AcikArtirma_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id),
        CONSTRAINT FK_AcikArtirma_SonTeklifKullanici FOREIGN KEY (SonTeklifKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT UQ_AcikArtirma_Kurs UNIQUE (KursId),
        CONSTRAINT CK_AcikArtirma_Durum CHECK (Durum IN (0,1,2,3,4,5)),
        CONSTRAINT CK_AcikArtirma_Tutarlar CHECK (BaslangicTeklifTutari >= 0 AND MinimumArtisTutari > 0 AND DepozitoTutari >= 0),
        CONSTRAINT CK_AcikArtirma_KazananSayisi CHECK (KazananSayisi >= 1),
        CONSTRAINT CK_AcikArtirma_Tarihler CHECK (BitisTarihi > BaslangicTarihi)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AcikArtirma_Slug' AND object_id = OBJECT_ID(N'dbo.AcikArtirma'))
BEGIN
    CREATE UNIQUE INDEX UX_AcikArtirma_Slug ON dbo.AcikArtirma(Slug);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcikArtirma_Durum_BitisTarihi' AND object_id = OBJECT_ID(N'dbo.AcikArtirma'))
BEGIN
    CREATE INDEX IX_AcikArtirma_Durum_BitisTarihi ON dbo.AcikArtirma(Durum, BitisTarihi DESC);
END
GO

IF OBJECT_ID(N'dbo.AcikArtirmaKatilim', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AcikArtirmaKatilim
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AcikArtirmaKatilim PRIMARY KEY,
        AcikArtirmaId INT NOT NULL,
        KullaniciId INT NOT NULL,
        SiparisId INT NULL,
        Durum TINYINT NOT NULL CONSTRAINT DF_AcikArtirmaKatilim_Durum DEFAULT (0),
        DepozitoOdendiMi BIT NOT NULL CONSTRAINT DF_AcikArtirmaKatilim_Depozito DEFAULT (0),
        DepozitoOdemeTarihi DATETIME2 NULL,
        IadeDurumu TINYINT NOT NULL CONSTRAINT DF_AcikArtirmaKatilim_Iade DEFAULT (0),
        IadeNotu NVARCHAR(500) NULL,
        IadeIslemTarihi DATETIME2 NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_AcikArtirmaKatilim_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_AcikArtirmaKatilim_AcikArtirma FOREIGN KEY (AcikArtirmaId) REFERENCES dbo.AcikArtirma(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AcikArtirmaKatilim_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_AcikArtirmaKatilim_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id),
        CONSTRAINT UQ_AcikArtirmaKatilim UNIQUE (AcikArtirmaId, KullaniciId),
        CONSTRAINT CK_AcikArtirmaKatilim_Durum CHECK (Durum IN (0,1,2,3,4)),
        CONSTRAINT CK_AcikArtirmaKatilim_Iade CHECK (IadeDurumu IN (0,1,2,3))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcikArtirmaKatilim_AcikArtirma_Durum' AND object_id = OBJECT_ID(N'dbo.AcikArtirmaKatilim'))
BEGIN
    CREATE INDEX IX_AcikArtirmaKatilim_AcikArtirma_Durum ON dbo.AcikArtirmaKatilim(AcikArtirmaId, Durum, IadeDurumu);
END
GO

IF OBJECT_ID(N'dbo.AcikArtirmaTeklif', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AcikArtirmaTeklif
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AcikArtirmaTeklif PRIMARY KEY,
        AcikArtirmaId INT NOT NULL,
        KullaniciId INT NOT NULL,
        KatilimId INT NULL,
        Tutar DECIMAL(18,2) NOT NULL,
        Durum TINYINT NOT NULL CONSTRAINT DF_AcikArtirmaTeklif_Durum DEFAULT (1),
        Aciklama NVARCHAR(300) NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_AcikArtirmaTeklif_Olusturma DEFAULT (GETUTCDATE()),
        CONSTRAINT FK_AcikArtirmaTeklif_AcikArtirma FOREIGN KEY (AcikArtirmaId) REFERENCES dbo.AcikArtirma(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AcikArtirmaTeklif_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_AcikArtirmaTeklif_Katilim FOREIGN KEY (KatilimId) REFERENCES dbo.AcikArtirmaKatilim(Id),
        CONSTRAINT CK_AcikArtirmaTeklif_Durum CHECK (Durum IN (0,1,2)),
        CONSTRAINT CK_AcikArtirmaTeklif_Tutar CHECK (Tutar >= 0)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcikArtirmaTeklif_AcikArtirma_Tarih' AND object_id = OBJECT_ID(N'dbo.AcikArtirmaTeklif'))
BEGIN
    CREATE INDEX IX_AcikArtirmaTeklif_AcikArtirma_Tarih ON dbo.AcikArtirmaTeklif(AcikArtirmaId, OlusturmaTarihi DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcikArtirmaTeklif_AcikArtirma_Kullanici' AND object_id = OBJECT_ID(N'dbo.AcikArtirmaTeklif'))
BEGIN
    CREATE INDEX IX_AcikArtirmaTeklif_AcikArtirma_Kullanici ON dbo.AcikArtirmaTeklif(AcikArtirmaId, KullaniciId, Tutar DESC);
END
GO

IF OBJECT_ID(N'dbo.AcikArtirmaKazanan', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AcikArtirmaKazanan
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AcikArtirmaKazanan PRIMARY KEY,
        AcikArtirmaId INT NOT NULL,
        KullaniciId INT NOT NULL,
        KatilimId INT NULL,
        TeklifId INT NULL,
        SiraNo INT NOT NULL,
        KazananTutar DECIMAL(18,2) NOT NULL,
        Durum TINYINT NOT NULL CONSTRAINT DF_AcikArtirmaKazanan_Durum DEFAULT (0),
        DepozitoMahsupEdildi BIT NOT NULL CONSTRAINT DF_AcikArtirmaKazanan_Mahsup DEFAULT (0),
        EkOdemeTutari DECIMAL(18,2) NOT NULL CONSTRAINT DF_AcikArtirmaKazanan_EkOdeme DEFAULT (0),
        Notlar NVARCHAR(500) NULL,
        KesinlesmeTarihi DATETIME2 NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_AcikArtirmaKazanan_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_AcikArtirmaKazanan_AcikArtirma FOREIGN KEY (AcikArtirmaId) REFERENCES dbo.AcikArtirma(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AcikArtirmaKazanan_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_AcikArtirmaKazanan_Katilim FOREIGN KEY (KatilimId) REFERENCES dbo.AcikArtirmaKatilim(Id),
        CONSTRAINT FK_AcikArtirmaKazanan_Teklif FOREIGN KEY (TeklifId) REFERENCES dbo.AcikArtirmaTeklif(Id),
        CONSTRAINT UQ_AcikArtirmaKazanan_Sira UNIQUE (AcikArtirmaId, SiraNo),
        CONSTRAINT UQ_AcikArtirmaKazanan_Kullanici UNIQUE (AcikArtirmaId, KullaniciId),
        CONSTRAINT CK_AcikArtirmaKazanan_Durum CHECK (Durum IN (0,1,2))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcikArtirmaKazanan_AcikArtirma' AND object_id = OBJECT_ID(N'dbo.AcikArtirmaKazanan'))
BEGIN
    CREATE INDEX IX_AcikArtirmaKazanan_AcikArtirma ON dbo.AcikArtirmaKazanan(AcikArtirmaId, Durum);
END
GO

IF OBJECT_ID(N'dbo.AcikArtirmaLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AcikArtirmaLog
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AcikArtirmaLog PRIMARY KEY,
        AcikArtirmaId INT NOT NULL,
        KullaniciId INT NULL,
        OlayTipi NVARCHAR(50) NOT NULL,
        Aciklama NVARCHAR(MAX) NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_AcikArtirmaLog_Olusturma DEFAULT (GETUTCDATE()),
        CONSTRAINT FK_AcikArtirmaLog_AcikArtirma FOREIGN KEY (AcikArtirmaId) REFERENCES dbo.AcikArtirma(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AcikArtirmaLog_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

IF OBJECT_ID(N'dbo.PanelModul', N'U') IS NOT NULL
BEGIN
    MERGE dbo.PanelModul AS target
    USING (SELECT N'acikArtirmalar' AS Kod, N'Acik Artirmalar' AS Ad, N'Canli teklif, kazanan ve iade yonetimi' AS Aciklama, 85 AS Sira) AS source
    ON target.Kod = source.Kod
    WHEN MATCHED THEN
        UPDATE SET target.Ad = source.Ad, target.Aciklama = source.Aciklama, target.Sira = source.Sira, target.Aktif = 1
    WHEN NOT MATCHED THEN
        INSERT (Kod, Ad, Aciklama, Sira, Aktif) VALUES (source.Kod, source.Ad, source.Aciklama, source.Sira, 1);
END
GO

IF OBJECT_ID(N'dbo.YetkiKodu', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.PanelModul', N'U') IS NOT NULL
BEGIN
    DECLARE @AuctionModulId INT = (SELECT Id FROM dbo.PanelModul WHERE Kod = N'acikArtirmalar');

    IF @AuctionModulId IS NOT NULL
    BEGIN
        MERGE dbo.YetkiKodu AS target
        USING
        (
            SELECT @AuctionModulId AS ModulId, N'acikArtirmalar.goruntule' AS Kod, N'Acik artirmalari goruntule' AS Ad, N'Acik artirma listesi ve detaylarini gorebilir' AS Aciklama, CAST(0 AS BIT) AS OzelAksiyon
            UNION ALL
            SELECT @AuctionModulId, N'acikArtirmalar.yonet', N'Acik artirmalari yonet', N'Kazanan, iade ve iptal aksiyonlarini kullanabilir', CAST(1 AS BIT)
        ) AS source
        ON target.Kod = source.Kod
        WHEN MATCHED THEN
            UPDATE SET target.ModulId = source.ModulId, target.Ad = source.Ad, target.Aciklama = source.Aciklama, target.OzelAksiyon = source.OzelAksiyon, target.Aktif = 1
        WHEN NOT MATCHED THEN
            INSERT (ModulId, Kod, Ad, Aciklama, OzelAksiyon, Aktif) VALUES (source.ModulId, source.Kod, source.Ad, source.Aciklama, source.OzelAksiyon, 1);
    END
END
GO

IF OBJECT_ID(N'dbo.Rol', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.RolYetki', N'U') IS NOT NULL
BEGIN
    DECLARE @AdminRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
    DECLARE @FinansRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'finans_izleme');
    DECLARE @KursModRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurs_moderatoru');

    IF @AdminRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @AdminRoleId AND YetkiKodu = N'acikArtirmalar.goruntule')
        INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@AdminRoleId, N'acikArtirmalar.goruntule');

    IF @AdminRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @AdminRoleId AND YetkiKodu = N'acikArtirmalar.yonet')
        INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@AdminRoleId, N'acikArtirmalar.yonet');

    IF @FinansRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @FinansRoleId AND YetkiKodu = N'acikArtirmalar.goruntule')
        INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@FinansRoleId, N'acikArtirmalar.goruntule');

    IF @KursModRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @KursModRoleId AND YetkiKodu = N'acikArtirmalar.goruntule')
        INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@KursModRoleId, N'acikArtirmalar.goruntule');
END
GO

PRINT N'Acik artirma altyapisi hazirlandi.';
GO
