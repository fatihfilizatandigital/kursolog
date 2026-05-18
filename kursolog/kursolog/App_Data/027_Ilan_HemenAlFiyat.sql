/* Opsiyonel hemen al (buy now) fiyatı — yalnızca acik artirmali ilanlarda anlamli; kontenjan ile birlikte kullanilir. */
IF COL_LENGTH(N'dbo.Ilan', N'HemenAlFiyat') IS NULL
    ALTER TABLE dbo.Ilan ADD HemenAlFiyat DECIMAL(18, 2) NULL;
