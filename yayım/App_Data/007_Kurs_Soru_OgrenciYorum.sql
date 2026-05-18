-- Kurs detay sayfası: kuruma soru-cevap (yayınlanabilir) ve yalnızca satın alanların kurs yorumu.
IF OBJECT_ID(N'dbo.KursSoru', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursSoru (
        Id                              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId                          INT NOT NULL,
        SoranKullaniciId                INT NOT NULL,
        SoruMetni                       NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi                 DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        KurumCevapMetni                 NVARCHAR(MAX) NULL,
        KurumCevapTarihi                DATETIME2 NULL,
        KurumCevaplayanKullaniciId      INT NULL,
        Yayinlandi                      BIT NOT NULL DEFAULT 0,
        CONSTRAINT FK_KursSoru_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursSoru_Soran FOREIGN KEY (SoranKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KursSoru_Cevaplayan FOREIGN KEY (KurumCevaplayanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KursSoru_KursId ON dbo.KursSoru(KursId);
    CREATE INDEX IX_KursSoru_Soran ON dbo.KursSoru(SoranKullaniciId);
    CREATE INDEX IX_KursSoru_Yayin ON dbo.KursSoru(Yayinlandi);
END
GO

IF OBJECT_ID(N'dbo.KursOgrenciYorum', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursOgrenciYorum (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId              INT NOT NULL,
        KullaniciId         INT NOT NULL,
        Puan                TINYINT NOT NULL,
        Yorum               NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KursOgrenciYorum_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursOgrenciYorum_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT CK_KursOgrenciYorum_Puan CHECK (Puan >= 1 AND Puan <= 5)
    );
    CREATE INDEX IX_KursOgrenciYorum_KursId ON dbo.KursOgrenciYorum(KursId);
    CREATE INDEX IX_KursOgrenciYorum_KullaniciId ON dbo.KursOgrenciYorum(KullaniciId);
    CREATE UNIQUE INDEX IX_KursOgrenciYorum_KursKullanici ON dbo.KursOgrenciYorum(KursId, KullaniciId);
END
GO

IF COL_LENGTH(N'dbo.KursOgrenciYorum', N'Puan') IS NULL
BEGIN
    ALTER TABLE dbo.KursOgrenciYorum ADD Puan TINYINT NULL;
    UPDATE dbo.KursOgrenciYorum SET Puan = 5 WHERE Puan IS NULL;
    ALTER TABLE dbo.KursOgrenciYorum ALTER COLUMN Puan TINYINT NOT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_KursOgrenciYorum_Puan'
)
BEGIN
    ALTER TABLE dbo.KursOgrenciYorum
    ADD CONSTRAINT CK_KursOgrenciYorum_Puan CHECK (Puan >= 1 AND Puan <= 5);
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_KursOgrenciYorum_KursKullanici'
      AND object_id = OBJECT_ID(N'dbo.KursOgrenciYorum')
)
BEGIN
    CREATE UNIQUE INDEX IX_KursOgrenciYorum_KursKullanici ON dbo.KursOgrenciYorum(KursId, KullaniciId);
END
GO
