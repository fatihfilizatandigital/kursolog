-- Kurum vitrin sayfasi (Home/KurumDetay): uzun aciklama + galeri JSON dizisi.
IF COL_LENGTH(N'dbo.Kurum', N'VitrinAciklama') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum ADD VitrinAciklama NVARCHAR(MAX) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kurum', N'VitrinGaleriJson') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum ADD VitrinGaleriJson NVARCHAR(MAX) NULL;
END
GO
