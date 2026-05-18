-- Kurum basvurulari icin e-posta dogrulama bekleme tablosu.

IF OBJECT_ID(N'dbo.KurumBasvuruDogrulama', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumBasvuruDogrulama
    (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumAdi NVARCHAR(200) NOT NULL,
        VergiNo NVARCHAR(20) NULL,
        Email NVARCHAR(256) NOT NULL,
        Telefon NVARCHAR(30) NULL,
        Adres NVARCHAR(500) NULL,
        Aciklama NVARCHAR(MAX) NULL,
        SifreHash NVARCHAR(256) NOT NULL,
        EmailDogrulamaTokenHash NVARCHAR(200) NULL,
        EmailDogrulamaTokenSonGecerlilik DATETIME NULL,
        EmailDogrulamaGonderimTarihi DATETIME NULL,
        DogrulamaTarihi DATETIME NULL,
        OlusturmaTarihi DATETIME2 NOT NULL CONSTRAINT DF_KurumBasvuruDogrulama_OlusturmaTarihi DEFAULT GETUTCDATE(),
        GuncellemeTarihi DATETIME2 NULL
    );
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.KurumBasvuruDogrulama')
      AND name = N'UX_KurumBasvuruDogrulama_Email'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_KurumBasvuruDogrulama_Email
        ON dbo.KurumBasvuruDogrulama(Email);
END
GO
