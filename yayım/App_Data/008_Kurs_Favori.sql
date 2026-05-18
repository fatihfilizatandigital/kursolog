IF OBJECT_ID(N'dbo.KursFavori', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursFavori (
        Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId          INT NOT NULL,
        KullaniciId     INT NOT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_KursFavori_OlusturmaTarihi DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KursFavori_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursFavori_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_KursFavori_KullaniciKurs'
      AND object_id = OBJECT_ID(N'dbo.KursFavori')
)
BEGIN
    CREATE UNIQUE INDEX IX_KursFavori_KullaniciKurs ON dbo.KursFavori(KullaniciId, KursId);
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_KursFavori_KursId'
      AND object_id = OBJECT_ID(N'dbo.KursFavori')
)
BEGIN
    CREATE INDEX IX_KursFavori_KursId ON dbo.KursFavori(KursId);
END
GO
