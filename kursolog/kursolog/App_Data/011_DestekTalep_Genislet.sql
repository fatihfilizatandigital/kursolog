IF COL_LENGTH(N'dbo.DestekTalep', N'GonderenRol') IS NULL
BEGIN
    ALTER TABLE dbo.DestekTalep ADD GonderenRol TINYINT NULL;
END
GO

IF COL_LENGTH(N'dbo.DestekTalep', N'TalepKategori') IS NULL
BEGIN
    ALTER TABLE dbo.DestekTalep ADD TalepKategori NVARCHAR(80) NULL;
END
GO

IF COL_LENGTH(N'dbo.DestekTalep', N'HazirBaslik') IS NULL
BEGIN
    ALTER TABLE dbo.DestekTalep ADD HazirBaslik NVARCHAR(200) NULL;
END
GO

IF COL_LENGTH(N'dbo.DestekTalep', N'KaynakUrl') IS NULL
BEGIN
    ALTER TABLE dbo.DestekTalep ADD KaynakUrl NVARCHAR(1000) NULL;
END
GO

UPDATE d
SET d.GonderenRol = u.Rol
FROM dbo.DestekTalep d
INNER JOIN dbo.Kullanici u ON u.Id = d.AcanKullaniciId
WHERE d.GonderenRol IS NULL;
GO

UPDATE dbo.DestekTalep
SET TalepKategori = N'ic_operasyon'
WHERE TalepKategori IS NULL AND AtananKullaniciId IS NOT NULL;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_DestekTalep_GonderenRol_Durum'
      AND object_id = OBJECT_ID(N'dbo.DestekTalep')
)
BEGIN
    CREATE INDEX IX_DestekTalep_GonderenRol_Durum
        ON dbo.DestekTalep(GonderenRol, Durum, OlusturmaTarihi DESC);
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_DestekTalep_TalepKategori'
      AND object_id = OBJECT_ID(N'dbo.DestekTalep')
)
BEGIN
    CREATE INDEX IX_DestekTalep_TalepKategori
        ON dbo.DestekTalep(TalepKategori);
END
GO
