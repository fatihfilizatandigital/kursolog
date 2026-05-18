/* Sponsorlu / vitrin kampanyalari (ana sayfa hero & populer bloklari). */
IF OBJECT_ID(N'dbo.KursVitrinKampanya', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursVitrinKampanya (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId INT NOT NULL,
        Alan TINYINT NOT NULL,
        BaslangicUtc DATETIME2 NOT NULL,
        BitisUtc DATETIME2 NOT NULL,
        OdendiMi BIT NOT NULL CONSTRAINT DF_KursVitrinKampanya_OdendiMi DEFAULT (0),
        Tutar DECIMAL(18, 2) NULL,
        Durum TINYINT NOT NULL CONSTRAINT DF_KursVitrinKampanya_Durum DEFAULT (1),
        OlusturanKullaniciId INT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_KursVitrinKampanya_Olusturma DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT FK_KursVitrinKampanya_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id)
    );
    CREATE INDEX IX_KursVitrinKampanya_Alan_Aktif ON dbo.KursVitrinKampanya (Alan, BitisUtc DESC)
        INCLUDE (KursId, Durum, OdendiMi);
END
