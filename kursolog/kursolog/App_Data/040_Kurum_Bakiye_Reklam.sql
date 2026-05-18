-- Bekleyen bakiye, ilan reklam özellikleri, iade talepleri
IF COL_LENGTH(N'dbo.KurumBakiye', N'BekleyenBakiye') IS NULL
    ALTER TABLE dbo.KurumBakiye ADD BekleyenBakiye DECIMAL(18,2) NOT NULL CONSTRAINT DF_KurumBakiye_Bekleyen DEFAULT 0;
GO

IF OBJECT_ID(N'dbo.KurumBekleyenBakiye', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumBekleyenBakiye (
        Id                      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId                 INT NOT NULL,
        SiparisId               INT NULL,
        Tutar                   DECIMAL(18,2) NOT NULL,
        OlusturmaTarihi         DATETIME2 NOT NULL CONSTRAINT DF_KurumBekleyen_Olusturma DEFAULT GETUTCDATE(),
        SerbestKalmaTarihi      DATETIME2 NOT NULL,
        Durum                   TINYINT NOT NULL CONSTRAINT DF_KurumBekleyen_Durum DEFAULT 0,
        IadeTalepAciklama        NVARCHAR(500) NULL,
        IadeTalepTarihi         DATETIME2 NULL,
        PersonelIslemNotu       NVARCHAR(500) NULL,
        PersonelIslemTarihi     DATETIME2 NULL,
        PersonelKullaniciId     INT NULL,
        CONSTRAINT FK_KurumBekleyen_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_KurumBekleyen_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id),
        CONSTRAINT FK_KurumBekleyen_Personel FOREIGN KEY (PersonelKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KurumBekleyen_Kurum_Durum ON dbo.KurumBekleyenBakiye(KurumId, Durum, SerbestKalmaTarihi);
END
GO

IF OBJECT_ID(N'dbo.IlanReklamOzellik', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IlanReklamOzellik (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        IlanId              INT NOT NULL,
        OzellikKodu         NVARCHAR(20) NOT NULL,
        Aktif               BIT NOT NULL CONSTRAINT DF_IlanReklam_Aktif DEFAULT 0,
        PlanlananGun        INT NULL,
        KalanGun            INT NULL,
        BaslangicUtc        DATETIME2 NULL,
        BitisUtc            DATETIME2 NULL,
        OdemeModu           TINYINT NOT NULL CONSTRAINT DF_IlanReklam_OdemeModu DEFAULT 0,
        ToplamAnlasilanTry  DECIMAL(18,2) NOT NULL CONSTRAINT DF_IlanReklam_Toplam DEFAULT 0,
        OdenenTry           DECIMAL(18,2) NOT NULL CONSTRAINT DF_IlanReklam_Odenen DEFAULT 0,
        GunlukTry           DECIMAL(18,2) NULL,
        SonKesintiGunUtc    DATE NULL,
        ErkenSonlandiMi     BIT NOT NULL CONSTRAINT DF_IlanReklam_ErkenSon DEFAULT 0,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_IlanReklam_Olusturma DEFAULT GETUTCDATE(),
        GuncellemeTarihi    DATETIME2 NOT NULL CONSTRAINT DF_IlanReklam_Guncelleme DEFAULT GETUTCDATE(),
        CONSTRAINT FK_IlanReklam_Ilan FOREIGN KEY (IlanId) REFERENCES dbo.Ilan(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_IlanReklam_Ilan_Kod UNIQUE (IlanId, OzellikKodu)
    );
    CREATE INDEX IX_IlanReklam_Ilan_Aktif ON dbo.IlanReklamOzellik(IlanId, Aktif);
END
GO
