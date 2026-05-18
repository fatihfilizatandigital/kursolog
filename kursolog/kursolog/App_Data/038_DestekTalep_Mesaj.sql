-- Destek talebi mesaj thread'i (acik taleplerde sohbet akisi).
IF OBJECT_ID(N'dbo.DestekTalepMesaj', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DestekTalepMesaj (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        DestekTalepId       INT NOT NULL,
        GonderenKullaniciId INT NOT NULL,
        Icerik              NVARCHAR(MAX) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_DestekTalepMesaj_Olusturma DEFAULT GETUTCDATE(),
        CONSTRAINT FK_DestekTalepMesaj_Talep FOREIGN KEY (DestekTalepId) REFERENCES dbo.DestekTalep(Id) ON DELETE CASCADE,
        CONSTRAINT FK_DestekTalepMesaj_Gonderen FOREIGN KEY (GonderenKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_DestekTalepMesaj_Talep_Tarih ON dbo.DestekTalepMesaj(DestekTalepId, OlusturmaTarihi ASC);
END
GO

-- Mevcut Icerik / Cevap alanlarini ilk mesajlara tasir (tek seferlik).
IF OBJECT_ID(N'dbo.DestekTalepMesaj', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.DestekTalepMesaj (DestekTalepId, GonderenKullaniciId, Icerik, OlusturmaTarihi)
    SELECT d.Id, d.AcanKullaniciId, d.Icerik, d.OlusturmaTarihi
    FROM dbo.DestekTalep d
    WHERE d.AcanKullaniciId IS NOT NULL
      AND LEN(LTRIM(RTRIM(ISNULL(d.Icerik, N'')))) > 0
      AND NOT EXISTS (
          SELECT 1 FROM dbo.DestekTalepMesaj m WHERE m.DestekTalepId = d.Id
      );

    INSERT INTO dbo.DestekTalepMesaj (DestekTalepId, GonderenKullaniciId, Icerik, OlusturmaTarihi)
    SELECT d.Id,
           COALESCE(d.AtananKullaniciId, (
               SELECT TOP 1 k.Id FROM dbo.Kullanici k WHERE k.Rol >= 2 ORDER BY k.Id
           )),
           d.Cevap,
           COALESCE(d.GuncellemeTarihi, d.OlusturmaTarihi)
    FROM dbo.DestekTalep d
    WHERE LEN(LTRIM(RTRIM(ISNULL(d.Cevap, N'')))) > 0
      AND NOT EXISTS (
          SELECT 1 FROM dbo.DestekTalepMesaj m
          WHERE m.DestekTalepId = d.Id
            AND m.GonderenKullaniciId <> d.AcanKullaniciId
      )
      AND COALESCE(d.AtananKullaniciId, (
          SELECT TOP 1 k.Id FROM dbo.Kullanici k WHERE k.Rol >= 2 ORDER BY k.Id
      )) IS NOT NULL;
END
GO
