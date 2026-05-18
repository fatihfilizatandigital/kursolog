MERGE dbo.PanelModul AS target
USING (
    SELECT
        N'geriBildirim' AS Kod,
        N'Geri Bildirimler' AS Ad,
        N'Kullanici, kurum ve sistem kaynakli bug, istek, oneri ve sikayet kayitlari' AS Aciklama,
        95 AS Sira
) AS source
ON target.Kod = source.Kod
WHEN MATCHED THEN
    UPDATE SET target.Ad = source.Ad, target.Aciklama = source.Aciklama, target.Sira = source.Sira, target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (Kod, Ad, Aciklama, Sira, Aktif)
    VALUES (source.Kod, source.Ad, source.Aciklama, source.Sira, 1);
GO

DECLARE @ModulId INT = (SELECT Id FROM dbo.PanelModul WHERE Kod = N'geriBildirim');

MERGE dbo.YetkiKodu AS target
USING (
    SELECT @ModulId AS ModulId, N'geriBildirim.goruntule' AS Kod, N'Geri bildirimleri goruntule' AS Ad, N'Geri bildirim listesini ve detayini gorebilir' AS Aciklama, CAST(0 AS BIT) AS OzelAksiyon
    UNION ALL
    SELECT @ModulId, N'geriBildirim.yaz', N'Geri bildirim yaz', N'Personel panelinden geri bildirim kaydi acabilir veya cevap girebilir', CAST(0 AS BIT)
    UNION ALL
    SELECT @ModulId, N'geriBildirim.yonet', N'Geri bildirim yonet', N'Atama, durum guncelleme ve ic not islemlerini yapabilir', CAST(0 AS BIT)
) AS source
ON target.Kod = source.Kod
WHEN MATCHED THEN
    UPDATE SET target.ModulId = source.ModulId, target.Ad = source.Ad, target.Aciklama = source.Aciklama, target.OzelAksiyon = source.OzelAksiyon, target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (ModulId, Kod, Ad, Aciklama, OzelAksiyon, Aktif)
    VALUES (source.ModulId, source.Kod, source.Ad, source.Aciklama, source.OzelAksiyon, 1);
GO

DECLARE @AdminRolId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
DECLARE @DestekRolId INT = (
    SELECT TOP 1 Id
    FROM dbo.Rol
    WHERE Kod IN (N'destek_temsilcisi', N'destek_temsilci')
    ORDER BY CASE WHEN Kod = N'destek_temsilcisi' THEN 0 ELSE 1 END
);

IF @AdminRolId IS NOT NULL AND NOT EXISTS (
    SELECT 1 FROM dbo.RolYetki WHERE RolId = @AdminRolId AND YetkiKodu = N'geriBildirim.goruntule'
)
BEGIN
    INSERT INTO dbo.RolYetki (RolId, YetkiKodu)
    VALUES
        (@AdminRolId, N'geriBildirim.goruntule'),
        (@AdminRolId, N'geriBildirim.yaz'),
        (@AdminRolId, N'geriBildirim.yonet');
END

IF @DestekRolId IS NOT NULL AND NOT EXISTS (
    SELECT 1 FROM dbo.RolYetki WHERE RolId = @DestekRolId AND YetkiKodu = N'geriBildirim.goruntule'
)
BEGIN
    INSERT INTO dbo.RolYetki (RolId, YetkiKodu)
    VALUES
        (@DestekRolId, N'geriBildirim.goruntule'),
        (@DestekRolId, N'geriBildirim.yaz'),
        (@DestekRolId, N'geriBildirim.yonet');
END
GO
