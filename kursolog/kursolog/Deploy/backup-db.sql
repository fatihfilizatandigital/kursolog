USE [master];
GO

-- Production yedegi (parametreleri ortaminiza gore guncelleyin)
DECLARE @DbName NVARCHAR(128) = N'Kursolog';
DECLARE @BackupFile NVARCHAR(4000) = N'D:\SqlBackups\Kursolog_FULL.bak';

BACKUP DATABASE [Kursolog]
TO DISK = @BackupFile
WITH FORMAT, INIT, COMPRESSION, STATS = 10;
GO

