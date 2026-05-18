-- Kurum tablosuna şifre hash sütunu (kurum başvurusunda şifre almak için)
-- USE Kursolog;
-- GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'SifreHash')
BEGIN
    ALTER TABLE dbo.Kurum ADD SifreHash NVARCHAR(256) NULL;
    PRINT N'Kurum.SifreHash sütunu eklendi.';
END
ELSE
    PRINT N'Kurum.SifreHash zaten mevcut.';
GO
