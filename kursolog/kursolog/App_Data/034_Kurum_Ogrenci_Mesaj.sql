-- Kurum <-> ogrenci dogrudan mesajlasma (kayit/satin alma sarti olmadan).
-- Eski dbo.KursOgrenciMesaj kurs bazli kayitlar okunmaya devam eder; yeni yazismalar bu tabloya yazilir.

IF OBJECT_ID(N'dbo.KurumOgrenciMesaj', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumOgrenciMesaj (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId             INT NOT NULL,
        GonderenKullaniciId INT NOT NULL,
        AliciKullaniciId    INT NOT NULL,
        Icerik              NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_KurumOgrenciMesaj_Olusturma DEFAULT GETUTCDATE(),
        Okundu              BIT NOT NULL CONSTRAINT DF_KurumOgrenciMesaj_Okundu DEFAULT 0,
        KaynakKursId        INT NULL,
        CONSTRAINT FK_KurumOgrenciMesaj_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
        CONSTRAINT FK_KurumOgrenciMesaj_Gonderen FOREIGN KEY (GonderenKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KurumOgrenciMesaj_Alici FOREIGN KEY (AliciKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_KurumOgrenciMesaj_KaynakKurs FOREIGN KEY (KaynakKursId) REFERENCES dbo.Kurs(Id)
    );
    CREATE INDEX IX_KurumOgrenciMesaj_Kurum_Tarih ON dbo.KurumOgrenciMesaj(KurumId, OlusturmaTarihi DESC);
    CREATE INDEX IX_KurumOgrenciMesaj_Alici_Okundu ON dbo.KurumOgrenciMesaj(AliciKullaniciId, Okundu) INCLUDE (KurumId, GonderenKullaniciId);
END
GO
