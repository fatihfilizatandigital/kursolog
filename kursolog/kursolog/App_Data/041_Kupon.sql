SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 041_Kupon.sql - Kupon sistemi tablolari
-- Kurum/personel olusturabilir, ogrenci checkout'ta kullanir, panele alabilir.

IF OBJECT_ID(N'dbo.Kupon', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Kupon (
        Id                      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Kod                     NVARCHAR(40) NOT NULL,
        Ad                      NVARCHAR(120) NOT NULL,
        Aciklama                NVARCHAR(500) NULL,
        IndirimTipi             TINYINT NOT NULL,                  -- 1=Yuzde, 2=Tutar
        IndirimDeger            DECIMAL(18,2) NOT NULL,
        MaxIndirimTavanTry      DECIMAL(18,2) NULL,
        MinSepetTutarTry        DECIMAL(18,2) NULL,
        Finansman               TINYINT NOT NULL CONSTRAINT DF_Kupon_Finansman DEFAULT 1,  -- 1=Kurum, 2=Platform
        OlusturanKurumId        INT NULL,
        OlusturanKullaniciId    INT NULL,
        BaslangicUtc            DATETIME2 NULL,
        BitisUtc                DATETIME2 NULL,
        ToplamKullanimLimit     INT NULL,
        KullaniciBasiLimit      INT NULL CONSTRAINT DF_Kupon_KullaniciBasi DEFAULT 1,
        KullanimSayisi          INT NOT NULL CONSTRAINT DF_Kupon_KullanimSayisi DEFAULT 0,
        KullaniciAktifEdebilir  BIT NOT NULL CONSTRAINT DF_Kupon_KullaniciAktif DEFAULT 0,
        Gizli                   BIT NOT NULL CONSTRAINT DF_Kupon_Gizli DEFAULT 0,
        BannerMetin             NVARCHAR(200) NULL,
        Aktif                   BIT NOT NULL CONSTRAINT DF_Kupon_Aktif DEFAULT 1,
        SilindiMi               BIT NOT NULL CONSTRAINT DF_Kupon_Silindi DEFAULT 0,
        OlusturmaTarihi         DATETIME2 NOT NULL CONSTRAINT DF_Kupon_Olusturma DEFAULT GETUTCDATE(),
        GuncellemeTarihi        DATETIME2 NULL,
        CONSTRAINT FK_Kupon_Kurum FOREIGN KEY (OlusturanKurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_Kupon_Kullanici FOREIGN KEY (OlusturanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Kupon_Kod' AND object_id = OBJECT_ID(N'dbo.Kupon'))
    CREATE UNIQUE INDEX UX_Kupon_Kod ON dbo.Kupon(Kod) WHERE SilindiMi = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Kupon_AktifTarih' AND object_id = OBJECT_ID(N'dbo.Kupon'))
    CREATE INDEX IX_Kupon_AktifTarih ON dbo.Kupon(Aktif, BaslangicUtc, BitisUtc);
GO

IF OBJECT_ID(N'dbo.KuponHedef', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KuponHedef (
        Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KuponId     INT NOT NULL,
        HedefTip    TINYINT NOT NULL,            -- 1=Ilan, 2=Kurum, 3=Kategori
        HedefId     INT NOT NULL,
        CONSTRAINT FK_KuponHedef_Kupon FOREIGN KEY (KuponId) REFERENCES dbo.Kupon(Id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KuponHedef' AND object_id = OBJECT_ID(N'dbo.KuponHedef'))
    CREATE UNIQUE INDEX UX_KuponHedef ON dbo.KuponHedef(KuponId, HedefTip, HedefId);
GO

IF OBJECT_ID(N'dbo.KuponKullanim', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KuponKullanim (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KuponId             INT NOT NULL,
        KullaniciId         INT NOT NULL,
        SiparisId           INT NULL,
        IndirimTutarTry     DECIMAL(18,2) NOT NULL,
        KullanimTarihiUtc   DATETIME2 NOT NULL CONSTRAINT DF_KuponKullanim_Tarih DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KuponKullanim_Kupon FOREIGN KEY (KuponId) REFERENCES dbo.Kupon(Id),
        CONSTRAINT FK_KuponKullanim_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KuponKullanim_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KuponKullanim_Kupon' AND object_id = OBJECT_ID(N'dbo.KuponKullanim'))
    CREATE INDEX IX_KuponKullanim_Kupon ON dbo.KuponKullanim(KuponId, KullaniciId);
GO

IF OBJECT_ID(N'dbo.SiparisKupon', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SiparisKupon (
        SiparisId           INT NOT NULL PRIMARY KEY,
        KuponId             INT NOT NULL,
        Kod                 NVARCHAR(40) NOT NULL,
        IndirimTutarTry     DECIMAL(18,2) NOT NULL,
        Finansman           TINYINT NOT NULL,
        CONSTRAINT FK_SiparisKupon_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id) ON DELETE CASCADE,
        CONSTRAINT FK_SiparisKupon_Kupon FOREIGN KEY (KuponId) REFERENCES dbo.Kupon(Id)
    );
END
GO

IF OBJECT_ID(N'dbo.KullaniciKupon', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KullaniciKupon (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KuponId             INT NOT NULL,
        KullaniciId         INT NOT NULL,
        EklemeTarihiUtc     DATETIME2 NOT NULL CONSTRAINT DF_KullaniciKupon_Ekleme DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KullaniciKupon_Kupon FOREIGN KEY (KuponId) REFERENCES dbo.Kupon(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KullaniciKupon_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KullaniciKupon' AND object_id = OBJECT_ID(N'dbo.KullaniciKupon'))
    CREATE UNIQUE INDEX UX_KullaniciKupon ON dbo.KullaniciKupon(KuponId, KullaniciId);
GO

IF OBJECT_ID(N'dbo.Siparis', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Siparis', N'IndirimTutarTry') IS NULL
        ALTER TABLE dbo.Siparis ADD IndirimTutarTry DECIMAL(18,2) NULL;
    IF COL_LENGTH(N'dbo.Siparis', N'KuponId') IS NULL
        ALTER TABLE dbo.Siparis ADD KuponId INT NULL;
    IF COL_LENGTH(N'dbo.Siparis', N'KuponKodu') IS NULL
        ALTER TABLE dbo.Siparis ADD KuponKodu NVARCHAR(40) NULL;
END
GO

PRINT N'041 kupon tablolari hazirlandi.';
GO
