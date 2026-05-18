-- Kurum ↔ öğrenci kurs içi mesajlaşma (KursOgrenciMesaj).
-- Uygulama: SSMS veya sqlcmd ile bu dosyayı çalıştırın.

IF OBJECT_ID(N'dbo.KursOgrenciMesaj', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursOgrenciMesaj (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId              INT NOT NULL,
        GonderenKullaniciId INT NOT NULL,
        AliciKullaniciId    INT NOT NULL,
        Icerik              NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        Okundu              BIT NOT NULL DEFAULT 0,
        CONSTRAINT FK_KursOgrenciMesaj_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursOgrenciMesaj_Gonderen FOREIGN KEY (GonderenKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KursOgrenciMesaj_Alici FOREIGN KEY (AliciKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KursOgrenciMesaj_Kurs_Tarih ON dbo.KursOgrenciMesaj(KursId, OlusturmaTarihi);
END
GO
