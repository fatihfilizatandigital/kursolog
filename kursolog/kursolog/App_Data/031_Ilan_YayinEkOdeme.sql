-- İlan yayın paketi: ücretli seçenekler sonrası ödeme bekletme ve vitrin talebi bayrakları
IF COL_LENGTH(N'dbo.Ilan', N'YayinEkUcretOdendiMi') IS NULL
BEGIN
    ALTER TABLE dbo.Ilan ADD YayinEkUcretToplamTry DECIMAL(18,2) NULL;
    ALTER TABLE dbo.Ilan ADD YayinEkUcretOdendiMi BIT NOT NULL CONSTRAINT DF_Ilan_YayinEkUcretOdendiMi DEFAULT (1);
    ALTER TABLE dbo.Ilan ADD YayinBekleyenSliderHero BIT NOT NULL CONSTRAINT DF_Ilan_YayinBekleyenSliderHero DEFAULT (0);
    ALTER TABLE dbo.Ilan ADD YayinSonrasiTaslakMi BIT NOT NULL CONSTRAINT DF_Ilan_YayinSonrasiTaslakMi DEFAULT (1);
    ALTER TABLE dbo.Ilan ADD YayinSonrasiAktif BIT NOT NULL CONSTRAINT DF_Ilan_YayinSonrasiAktif DEFAULT (0);
END
GO
