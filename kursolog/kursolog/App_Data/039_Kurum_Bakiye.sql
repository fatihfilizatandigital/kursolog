-- Kurum cüzdan bakiyesi ve hareket defteri.
IF OBJECT_ID(N'dbo.KurumBakiye', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumBakiye (
        KurumId         INT NOT NULL PRIMARY KEY,
        Bakiye          DECIMAL(18,2) NOT NULL CONSTRAINT DF_KurumBakiye_Bakiye DEFAULT 0,
        GuncellemeTarihi DATETIME2 NOT NULL CONSTRAINT DF_KurumBakiye_Guncelleme DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KurumBakiye_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id)
    );
END
GO

IF OBJECT_ID(N'dbo.KurumBakiyeHareket', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumBakiyeHareket (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId             INT NOT NULL,
        Tutar               DECIMAL(18,2) NOT NULL,
        BakiyeSonrasi       DECIMAL(18,2) NOT NULL,
        HareketTipi         TINYINT NOT NULL,
        ReferansTipi        NVARCHAR(30) NULL,
        ReferansId          INT NULL,
        Aciklama            NVARCHAR(500) NULL,
        OlusturanKullaniciId INT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_KurumBakiyeHareket_Olusturma DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KurumBakiyeHareket_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_KurumBakiyeHareket_Kullanici FOREIGN KEY (OlusturanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KurumBakiyeHareket_Kurum_Tarih ON dbo.KurumBakiyeHareket(KurumId, OlusturmaTarihi DESC);
END
GO
