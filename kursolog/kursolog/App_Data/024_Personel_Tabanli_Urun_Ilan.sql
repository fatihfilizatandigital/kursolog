SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* Personel tabanli urun-izin-ilan modeli */
IF OBJECT_ID(N'dbo.Urun', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Urun
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Urun PRIMARY KEY,
        Ad NVARCHAR(300) NOT NULL,
        Slug NVARCHAR(140) NULL,
        KisaAciklama NVARCHAR(500) NULL,
        Aciklama NVARCHAR(MAX) NULL,
        VarsayilanFiyat DECIMAL(18,2) NULL,
        KategoriId INT NOT NULL,
        Online BIT NOT NULL CONSTRAINT DF_Urun_Online DEFAULT (1),
        KapakGorsel NVARCHAR(500) NULL,
        Aktif BIT NOT NULL CONSTRAINT DF_Urun_Aktif DEFAULT (1),
        OlusturanKullaniciId INT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_Urun_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_Urun_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id),
        CONSTRAINT FK_Urun_Olusturan FOREIGN KEY (OlusturanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Urun') AND name = N'UX_Urun_Slug')
    CREATE UNIQUE INDEX UX_Urun_Slug ON dbo.Urun(Slug) WHERE Slug IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.KurumUrunYetki', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumUrunYetki
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_KurumUrunYetki PRIMARY KEY,
        KurumId INT NOT NULL,
        UrunId INT NOT NULL,
        Aktif BIT NOT NULL CONSTRAINT DF_KurumUrunYetki_Aktif DEFAULT (1),
        NotMetni NVARCHAR(500) NULL,
        YetkiVerenKullaniciId INT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_KurumUrunYetki_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_KurumUrunYetki_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_KurumUrunYetki_Urun FOREIGN KEY (UrunId) REFERENCES dbo.Urun(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KurumUrunYetki_YetkiVeren FOREIGN KEY (YetkiVerenKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT UQ_KurumUrunYetki UNIQUE (KurumId, UrunId)
    );
END
GO

IF OBJECT_ID(N'dbo.Ilan', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Ilan
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ilan PRIMARY KEY,
        Slug NVARCHAR(140) NULL,
        KurumId INT NOT NULL,
        UrunId INT NOT NULL,
        KursId INT NULL,
        Baslik NVARCHAR(300) NOT NULL,
        KisaAciklama NVARCHAR(500) NULL,
        Aciklama NVARCHAR(MAX) NULL,
        Fiyat DECIMAL(18,2) NOT NULL,
        Kontenjan INT NULL,
        IlanBaslangicTarihi DATETIME2 NULL,
        IlanBitisTarihi DATETIME2 NULL,
        IlanEkAciklama NVARCHAR(MAX) NULL,
        KapakGorsel NVARCHAR(500) NULL,
        Online BIT NOT NULL CONSTRAINT DF_Ilan_Online DEFAULT (1),
        Aktif BIT NOT NULL CONSTRAINT DF_Ilan_Aktif DEFAULT (1),
        SatisTipi TINYINT NOT NULL CONSTRAINT DF_Ilan_SatisTipi DEFAULT (0),
        OlusturanKullaniciId INT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_Ilan_Olusturma DEFAULT (GETUTCDATE()),
        GuncellemeTarihi DATETIME2 NULL,
        CONSTRAINT FK_Ilan_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_Ilan_Urun FOREIGN KEY (UrunId) REFERENCES dbo.Urun(Id),
        CONSTRAINT FK_Ilan_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id),
        CONSTRAINT FK_Ilan_Olusturan FOREIGN KEY (OlusturanKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT CK_Ilan_SatisTipi CHECK (SatisTipi IN (0,1))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Ilan') AND name = N'UX_Ilan_Slug')
    CREATE UNIQUE INDEX UX_Ilan_Slug ON dbo.Ilan(Slug) WHERE Slug IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Ilan') AND name = N'UX_Ilan_KursId')
    CREATE UNIQUE INDEX UX_Ilan_KursId ON dbo.Ilan(KursId) WHERE KursId IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Ilan') AND name = N'IX_Ilan_Kurum_Aktif')
    CREATE INDEX IX_Ilan_Kurum_Aktif ON dbo.Ilan(KurumId, Aktif, OlusturmaTarihi DESC);
GO

IF OBJECT_ID(N'dbo.TR_Ilan_KurumUrunYetki_Kontrol', N'TR') IS NULL
EXEC(N'
CREATE TRIGGER dbo.TR_Ilan_KurumUrunYetki_Kontrol
ON dbo.Ilan
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1
        FROM inserted i
        LEFT JOIN dbo.KurumUrunYetki ky
          ON ky.KurumId = i.KurumId AND ky.UrunId = i.UrunId AND ky.Aktif = 1
        WHERE ky.Id IS NULL
    )
    BEGIN
        THROW 51020, N''Ilan olusturmak icin kurumun ilgili urune aktif yetkisi olmali.'', 1;
    END
END
');
GO

/* Gecis: KurumUrun -> Urun + KurumUrunYetki */
IF OBJECT_ID(N'dbo.KurumUrun', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.Urun (Ad, Slug, KisaAciklama, Aciklama, VarsayilanFiyat, KategoriId, Online, KapakGorsel, Aktif)
    SELECT s.Ad, NULLIF(s.Slug, N''), s.KisaAciklama, s.Aciklama, s.Fiyat, ISNULL(s.KategoriId, 1), s.Online, s.KapakGorsel, s.Aktif
    FROM dbo.KurumUrun s
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.Urun u
        WHERE u.Ad = s.Ad AND ISNULL(u.KategoriId, 0) = ISNULL(s.KategoriId, 0) AND ISNULL(u.Online, 1) = ISNULL(s.Online, 1)
    );

    INSERT INTO dbo.KurumUrunYetki (KurumId, UrunId, Aktif, NotMetni)
    SELECT s.KurumId, u.Id, 1, N'KurumUrun gecisinden otomatik izin'
    FROM dbo.KurumUrun s
    INNER JOIN dbo.Urun u
        ON u.Ad = s.Ad
       AND ISNULL(u.KategoriId, 0) = ISNULL(s.KategoriId, 0)
       AND ISNULL(u.Online, 1) = ISNULL(s.Online, 1)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.KurumUrunYetki ky WHERE ky.KurumId = s.KurumId AND ky.UrunId = u.Id
    );
END
GO

PRINT N'024 personel tabanli urun-ilan modeli hazirlandi.';
GO
