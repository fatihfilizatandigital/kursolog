/* ============================================================================
   KURSOLOG - .bak dosyasindan TAM GERI YUKLEME (ORNEK)
   
   DİKKAT: Uygulamayi durdurun. Bu islem [Kursolog] veritabanindaki
   MEVCUT verinin uzerine yazar.
   
   1) Asagidaki N'...' icerisine indirdiginiz .bak dosyasinin
      SUNUCU UZERINDEKI tam yolunu yazin.
   2) SSMS veya sqlcmd ile, yetkili bir hesapla calistirin.
   ============================================================================ */

USE master;
GO

-- GERCEK yolu guncelleyin:
DECLARE @Bak NVARCHAR(500) = N'D:\YOL\Kursolog_TAMYEDEK_20260422_120000.bak';

ALTER DATABASE [Kursolog] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;

RESTORE DATABASE [Kursolog]
    FROM DISK = @Bak
    WITH REPLACE, RECOVERY, CHECKSUM;

ALTER DATABASE [Kursolog] SET MULTI_USER;
GO
