-- Ders (müfredat) bazlı yorumlar (yalnızca kursu satın alanlar) ve herkese açık yayınlanabilir soru-cevap.
IF OBJECT_ID(N'dbo.KursMufredatYorum', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursMufredatYorum (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursMufredatId      INT NOT NULL,
        KullaniciId         INT NOT NULL,
        Yorum               NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KursMufredatYorum_Mufredat FOREIGN KEY (KursMufredatId) REFERENCES dbo.KursMufredat(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursMufredatYorum_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KursMufredatYorum_MufredatId ON dbo.KursMufredatYorum(KursMufredatId);
    CREATE INDEX IX_KursMufredatYorum_KullaniciId ON dbo.KursMufredatYorum(KullaniciId);
END
GO

IF OBJECT_ID(N'dbo.KursMufredatSoru', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursMufredatSoru (
        Id                              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursMufredatId                  INT NOT NULL,
        SoranKullaniciId                INT NOT NULL,
        SoruMetni                       NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi                 DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        KurumCevapMetni                 NVARCHAR(MAX) NULL,
        KurumCevapTarihi                DATETIME2 NULL,
        KurumCevaplayanKullaniciId      INT NULL,
        Yayinlandi                      BIT NOT NULL DEFAULT 0,
        CONSTRAINT FK_KursMufredatSoru_Mufredat FOREIGN KEY (KursMufredatId) REFERENCES dbo.KursMufredat(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursMufredatSoru_Soran FOREIGN KEY (SoranKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KursMufredatSoru_Cevaplayan FOREIGN KEY (KurumCevaplayanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KursMufredatSoru_MufredatId ON dbo.KursMufredatSoru(KursMufredatId);
    CREATE INDEX IX_KursMufredatSoru_Soran ON dbo.KursMufredatSoru(SoranKullaniciId);
    CREATE INDEX IX_KursMufredatSoru_Yayin ON dbo.KursMufredatSoru(Yayinlandi);
END
GO
