/* Marketplace checkout (premium ilan): site icinden odeme/sepet acik mi?
   Varsayilan 1 = mevcut davranis (geri uyumlu). */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
IF COL_LENGTH(N'dbo.Ilan', N'MarketplaceCheckoutIzni') IS NULL
BEGIN
    ALTER TABLE dbo.Ilan ADD MarketplaceCheckoutIzni BIT NOT NULL
        CONSTRAINT DF_Ilan_MarketplaceCheckoutIzni DEFAULT (1);
END

IF COL_LENGTH(N'dbo.Kurs', N'MarketplaceCheckoutIzni') IS NULL
BEGIN
    ALTER TABLE dbo.Kurs ADD MarketplaceCheckoutIzni BIT NOT NULL
        CONSTRAINT DF_Kurs_MarketplaceCheckoutIzni DEFAULT (1);
END
