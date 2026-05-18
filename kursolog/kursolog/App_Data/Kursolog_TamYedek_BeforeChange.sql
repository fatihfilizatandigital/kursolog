/* ============================================================================
   KURSOLOG - TAM VERITABANI YEDEGI (SQL Server .bak)
   
   Ne yapar: [Kursolog] veritabanini tek bir .bak dosyasina yedekler; tum tablolar,
   veriler, indeksler, prosedurler, ayarlar bu dosyada toplanir.
   
   Nerede olusur: Yedek dosyasi, veritabani data dosyasinin (mdf) oldugu
   sunucu klasorune, zaman damgali bir dosya adi ile yazilir.
   (Bazi hostingler farkli izin ister; hata alirsaniz alttaki @BackupFile satirina
   hosting panelinden ogrendiginiz tam yolu yazin: N'D:\MSSQL\Backup\Kursolog.bak' gibi.)
   
   Calistirma (yerel/CI):
     sqlcmd -S SUNUCU -U kullanici -d master -i Kursolog_TamYedek_BeforeChange.sql
   veya SSMS: Bu dosyayi acip F5.
   
   GERI YUKLEME (once diger sessionlari kesin, tek kullanici modu gerekir):
     USE master;
     ALTER DATABASE [Kursolog] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
     RESTORE DATABASE [Kursolog] FROM DISK = N'...tam_yol\dosya.bak' WITH REPLACE;
     ALTER DATABASE [Kursolog] SET MULTI_USER;
   ============================================================================ */

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

USE master;
GO

DECLARE @DataPath NVARCHAR(500);
DECLARE @Dir NVARCHAR(500);
DECLARE @BackupFile NVARCHAR(500);

SELECT @DataPath = f.physical_name
FROM master.sys.databases d
INNER JOIN master.sys.master_files f ON f.database_id = d.database_id
WHERE d.name = N'Kursolog' AND f.type = 0;

IF @DataPath IS NULL
BEGIN
    RAISERROR(N'Kursolog veritabani bu sunucuda bulunamadi. Sunucu adini / baglantiyi kontrol edin.', 16, 1);
    RETURN;
END;

-- mdf yolundan klasor (son \ oncesi)
SET @Dir = LEFT(RTRIM(@DataPath), LEN(RTRIM(@DataPath)) - CHARINDEX(N'\', REVERSE(RTRIM(@DataPath))));

SET @BackupFile = @Dir + N'\Kursolog_TAMYEDEK_'
    + CONVERT(NVARCHAR(8), GETDATE(), 112) + N'_'
    + REPLACE(CONVERT(NVARCHAR(8), GETDATE(), 108), N':', N'')
    + N'.bak';

-- Isterseniz sabit yol vererek sunucu yolunu elle belirtebilirsiniz (satiri acin):
-- SET @BackupFile = N'D:\MSSQL\Backup\Kursolog_TAMYEDEK_2026.bak';

PRINT N'Yedek dosyasi: ' + @BackupFile;
PRINT N'Basliyor: BACKUP DATABASE [Kursolog] ...';

BACKUP DATABASE [Kursolog]
    TO DISK = @BackupFile
    WITH
        COPY_ONLY,
        CHECKSUM,
        STATS = 5,
        NAME = N'Kursolog tam yedek - before change',
        DESCRIPTION = N'Kursolog tum veritabani; geri yukleme icin .bak';

PRINT N'Tamam. Sunucu uzerinde .bak olustu. Uzak sunucuda ise dosyayi panel veya FTP ile indirmeyi unutmayin.';
GO
