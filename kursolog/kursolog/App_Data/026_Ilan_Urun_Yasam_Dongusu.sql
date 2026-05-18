SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* Ilan: taslak / soft-delete; Urun: soft-delete */
IF COL_LENGTH(N'dbo.Ilan', N'TaslakMi') IS NULL
    ALTER TABLE dbo.Ilan ADD TaslakMi BIT NOT NULL CONSTRAINT DF_Ilan_TaslakMi DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.Ilan', N'SilindiMi') IS NULL
    ALTER TABLE dbo.Ilan ADD SilindiMi BIT NOT NULL CONSTRAINT DF_Ilan_SilindiMi DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.Ilan', N'SilinmeTarihi') IS NULL
    ALTER TABLE dbo.Ilan ADD SilinmeTarihi DATETIME2 NULL;
GO

IF COL_LENGTH(N'dbo.Urun', N'SilindiMi') IS NULL
    ALTER TABLE dbo.Urun ADD SilindiMi BIT NOT NULL CONSTRAINT DF_Urun_SilindiMi DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.Urun', N'SilinmeTarihi') IS NULL
    ALTER TABLE dbo.Urun ADD SilinmeTarihi DATETIME2 NULL;
GO

PRINT N'026 ilan/urun yasam dongusu kolonlari hazirlandi.';
GO
