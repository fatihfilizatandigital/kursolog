-- E-posta degisikliginde cift dogrulama icin bekleyen degisiklik kolonlari.

IF COL_LENGTH(N'dbo.Kullanici', N'BekleyenEmail') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD BekleyenEmail NVARCHAR(256) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimEskiTokenHash') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimEskiTokenHash NVARCHAR(200) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimYeniTokenHash') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimYeniTokenHash NVARCHAR(200) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimEskiOnaylandi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimEskiOnaylandi BIT NOT NULL CONSTRAINT DF_Kullanici_EmailDegisimEskiOnaylandi DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimYeniOnaylandi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimYeniOnaylandi BIT NOT NULL CONSTRAINT DF_Kullanici_EmailDegisimYeniOnaylandi DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimSonGecerlilik') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimSonGecerlilik DATETIME NULL;
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimTalepTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD EmailDegisimTalepTarihi DATETIME NULL;
END
GO
