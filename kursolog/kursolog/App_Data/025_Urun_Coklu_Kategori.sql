SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.UrunKategori', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UrunKategori
    (
        UrunId INT NOT NULL,
        KategoriId INT NOT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_UrunKategori_Olusturma DEFAULT (GETUTCDATE()),
        CONSTRAINT PK_UrunKategori PRIMARY KEY (UrunId, KategoriId),
        CONSTRAINT FK_UrunKategori_Urun FOREIGN KEY (UrunId) REFERENCES dbo.Urun(Id) ON DELETE CASCADE,
        CONSTRAINT FK_UrunKategori_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.UrunKategori') AND name = N'IX_UrunKategori_KategoriId')
    CREATE INDEX IX_UrunKategori_KategoriId ON dbo.UrunKategori(KategoriId, UrunId);
GO

IF OBJECT_ID(N'dbo.Urun', N'U') IS NOT NULL
BEGIN
    INSERT INTO dbo.UrunKategori (UrunId, KategoriId)
    SELECT u.Id, u.KategoriId
    FROM dbo.Urun u
    WHERE u.KategoriId IS NOT NULL
      AND NOT EXISTS (
            SELECT 1
            FROM dbo.UrunKategori uk
            WHERE uk.UrunId = u.Id AND uk.KategoriId = u.KategoriId
      );
END
GO

PRINT N'025 urun coklu kategori tablosu hazirlandi.';
GO
