IF OBJECT_ID(N'dbo.GeriBildirimTalep', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.GeriBildirimTalep (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Tip                 TINYINT NOT NULL,
        Baslik              NVARCHAR(200) NOT NULL,
        Icerik              NVARCHAR(4000) NOT NULL,
        GonderenKullaniciId INT NULL,
        GonderenRol         TINYINT NULL,
        GonderenAdSoyad     NVARCHAR(200) NULL,
        GonderenEmail       NVARCHAR(256) NULL,
        GonderenTelefon     NVARCHAR(30) NULL,
        KaynakSayfa         NVARCHAR(250) NULL,
        KaynakUrl           NVARCHAR(1000) NULL,
        Durum               TINYINT NOT NULL CONSTRAINT DF_GeriBildirimTalep_Durum DEFAULT 0,
        Oncelik             TINYINT NULL,
        AtananPersonelId    INT NULL,
        PersonelNotu        NVARCHAR(MAX) NULL,
        Cevap               NVARCHAR(MAX) NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_GeriBildirimTalep_OlusturmaTarihi DEFAULT GETUTCDATE(),
        GuncellemeTarihi    DATETIME2 NULL,
        CONSTRAINT FK_GeriBildirimTalep_Gonderen FOREIGN KEY (GonderenKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_GeriBildirimTalep_AtananPersonel FOREIGN KEY (AtananPersonelId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT CK_GeriBildirimTalep_Tip CHECK (Tip IN (1, 2, 3, 4)),
        CONSTRAINT CK_GeriBildirimTalep_Durum CHECK (Durum IN (0, 1, 2, 3)),
        CONSTRAINT CK_GeriBildirimTalep_Oncelik CHECK (Oncelik IS NULL OR Oncelik IN (1, 2, 3)),
        CONSTRAINT CK_GeriBildirimTalep_GonderenRol CHECK (GonderenRol IS NULL OR GonderenRol IN (0, 1, 2, 3, 9))
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_GeriBildirimTalep_Durum_Olusturma'
      AND object_id = OBJECT_ID(N'dbo.GeriBildirimTalep')
)
BEGIN
    CREATE INDEX IX_GeriBildirimTalep_Durum_Olusturma
        ON dbo.GeriBildirimTalep(Durum, OlusturmaTarihi DESC);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_GeriBildirimTalep_Tip'
      AND object_id = OBJECT_ID(N'dbo.GeriBildirimTalep')
)
BEGIN
    CREATE INDEX IX_GeriBildirimTalep_Tip
        ON dbo.GeriBildirimTalep(Tip);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_GeriBildirimTalep_AtananPersonelId'
      AND object_id = OBJECT_ID(N'dbo.GeriBildirimTalep')
)
BEGIN
    CREATE INDEX IX_GeriBildirimTalep_AtananPersonelId
        ON dbo.GeriBildirimTalep(AtananPersonelId);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_GeriBildirimTalep_GonderenKullaniciId'
      AND object_id = OBJECT_ID(N'dbo.GeriBildirimTalep')
)
BEGIN
    CREATE INDEX IX_GeriBildirimTalep_GonderenKullaniciId
        ON dbo.GeriBildirimTalep(GonderenKullaniciId);
END
GO
