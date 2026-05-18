-- ============================================================
-- Kurs: Kapak görseli, çoklu kategori (KursKategori), galeri (KursGorsel)
-- ============================================================

-- 1) Kurs tablosuna kapak görseli alanı
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KapakGorsel')
BEGIN
    ALTER TABLE dbo.Kurs ADD KapakGorsel NVARCHAR(500) NULL;
    PRINT N'Kurs.KapakGorsel eklendi.';
END
GO

-- 2) Kurs-Kategori çoklu ilişki (bir kursa birden fazla kategori atanabilir)
IF OBJECT_ID(N'dbo.KursKategori', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursKategori (
        KursId    INT NOT NULL,
        KategoriId INT NOT NULL,
        PRIMARY KEY (KursId, KategoriId),
        CONSTRAINT FK_KursKategori_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursKategori_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id)
    );
    CREATE INDEX IX_KursKategori_KategoriId ON dbo.KursKategori(KategoriId);
    PRINT N'KursKategori tablosu oluşturuldu.';
END
GO

-- 3) Kurs galeri görselleri (detay sayfası için, en fazla 5 adet)
IF OBJECT_ID(N'dbo.KursGorsel', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursGorsel (
        Id        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId    INT NOT NULL,
        GorselUrl NVARCHAR(500) NOT NULL,
        Sira      INT NOT NULL DEFAULT 0,
        CONSTRAINT FK_KursGorsel_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_KursGorsel_KursId ON dbo.KursGorsel(KursId);
    PRINT N'KursGorsel tablosu oluşturuldu.';
END
GO
