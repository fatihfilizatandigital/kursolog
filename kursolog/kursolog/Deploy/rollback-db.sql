USE [master];
GO

-- Dikkat: Bu script production DB restore eder. Bakim modunda calistirin.
DECLARE @BackupFile NVARCHAR(4000) = N'D:\SqlBackups\Kursolog_FULL.bak';

ALTER DATABASE [Kursolog] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
GO

RESTORE DATABASE [Kursolog]
FROM DISK = @BackupFile
WITH REPLACE, RECOVERY, STATS = 10;
GO

ALTER DATABASE [Kursolog] SET MULTI_USER;
GO

