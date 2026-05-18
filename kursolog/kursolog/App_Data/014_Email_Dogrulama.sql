-- Ogrenci kaydinda e-posta dogrulama kolonlari.

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulandi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDogrulandi BIT NOT NULL CONSTRAINT DF_Kullanici_EmailDogrulandi DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaTokenHash') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDogrulamaTokenHash NVARCHAR(200) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaTokenSonGecerlilik') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDogrulamaTokenSonGecerlilik DATETIME NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaGonderimTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDogrulamaGonderimTarihi DATETIME NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDogrulamaTarihi DATETIME NULL;
END
GO

UPDATE dbo.Kullanici
SET EmailDogrulandi = 1,
    EmailDogrulamaTarihi = ISNULL(EmailDogrulamaTarihi, GETUTCDATE())
WHERE Rol = 0
  AND Aktif = 1
  AND ISNULL(EmailDogrulandi, 0) = 0;
GO
