-- Personel: ilk atama / admin sifirlama sonrasi zorunlu sifre degisimi.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Kullanici', N'SifreDegistirmeZorunlu') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici ADD SifreDegistirmeZorunlu BIT NOT NULL CONSTRAINT DF_Kullanici_SifreDegistirmeZorunlu DEFAULT 0 WITH VALUES;
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

DECLARE @PersonelModulId INT = (SELECT Id FROM dbo.PanelModul WHERE Kod = N'personeller');
IF @PersonelModulId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.YetkiKodu WHERE Kod = N'personeller.sifre.yonet')
BEGIN
    INSERT INTO dbo.YetkiKodu (ModulId, Kod, Ad, Aciklama, OzelAksiyon, Aktif)
    VALUES (@PersonelModulId, N'personeller.sifre.yonet', N'Personel sifre yonet', N'Alt personelin sifresini sifirlayabilir', 1, 1);
END
GO

DECLARE @AdminRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
IF @AdminRoleId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @AdminRoleId AND YetkiKodu = N'personeller.sifre.yonet')
    INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@AdminRoleId, N'personeller.sifre.yonet');

DECLARE @PersonelYonRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'personel_yoneticisi');
IF @PersonelYonRoleId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId = @PersonelYonRoleId AND YetkiKodu = N'personeller.sifre.yonet')
    INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@PersonelYonRoleId, N'personeller.sifre.yonet');
GO
