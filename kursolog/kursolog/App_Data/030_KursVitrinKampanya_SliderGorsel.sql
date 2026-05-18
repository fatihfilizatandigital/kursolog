/* Ana sayfa hero slider vitrininde ilana ozel slider goruntu URL'i (null ise kurs kapagi kullanilir). */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
IF COL_LENGTH(N'dbo.KursVitrinKampanya', N'SliderGorselUrl') IS NULL
BEGIN
    ALTER TABLE dbo.KursVitrinKampanya ADD SliderGorselUrl NVARCHAR(500) NULL;
END
