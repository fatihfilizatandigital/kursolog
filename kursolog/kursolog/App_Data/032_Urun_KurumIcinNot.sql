SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* 032 — Personelin tanimladigi, yalnizca kurum ilan acarken gorecegi ic not (genel ilanda yer almaz). */
IF COL_LENGTH(N'dbo.Urun', N'KurumIcinNot') IS NULL
BEGIN
    ALTER TABLE dbo.Urun ADD KurumIcinNot NVARCHAR(MAX) NULL;
END
GO
