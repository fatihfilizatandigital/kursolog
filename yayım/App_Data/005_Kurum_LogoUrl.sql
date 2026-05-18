-- Kurum vitrin logosu (panelden yüklenebilir).
IF COL_LENGTH(N'dbo.Kurum', N'LogoUrl') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum ADD LogoUrl NVARCHAR(500) NULL;
END
GO
