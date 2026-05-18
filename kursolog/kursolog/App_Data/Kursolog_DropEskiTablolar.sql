-- ============================================================
-- Kursolog - Bizim şemada OLMAYAN eski tabloları sil
-- Korunan tablolar: Kurum, Kategori, Kullanici, Kurs, KursMufredat,
--   KursDegerlendirme, Sepet, SepetKalem, Siparis, SiparisKalem,
--   OgrenciKurs, Sertifika, PersonelYetki
-- ============================================================

USE [Kursolog];
GO

SET NOCOUNT ON;

-- Silinecek tablolar (bizim şemada olmayan)
DECLARE @SilinecekTablolar TABLE (TabloAdi NVARCHAR(128));
INSERT INTO @SilinecekTablolar (TabloAdi) VALUES
(N'KullaniciClaimleri'),
(N'KullaniciLoginleri'),
(N'KullaniciRolleri'),
(N'RolClaimleri'),
(N'Kullanicilar'),
(N'Roller'),
(N'Kategoriler'),
(N'Kurslar'),
(N'Kurumlar');

-- 1) Bu tablolara ait FK'leri kaldır (hem referans eden hem edilen)
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql = @sql + N'ALTER TABLE [dbo].[' + OBJECT_NAME(fk.parent_object_id) + N'] DROP CONSTRAINT [' + fk.name + N'];' + CHAR(13)
FROM sys.foreign_keys AS fk
WHERE (OBJECT_NAME(fk.referenced_object_id) IN (SELECT TabloAdi FROM @SilinecekTablolar)
   OR OBJECT_NAME(fk.parent_object_id) IN (SELECT TabloAdi FROM @SilinecekTablolar))
  AND OBJECT_NAME(fk.referenced_object_id) <> OBJECT_NAME(fk.parent_object_id);

IF LEN(@sql) > 0
BEGIN
  EXEC sp_executesql @sql;
  PRINT N'FK kısıtlamaları kaldırıldı.';
END

-- 2) Tabloları sil (child -> parent sırasına göre)
DECLARE @tablo NVARCHAR(128);
DECLARE @dropSql NVARCHAR(500);

DECLARE cr CURSOR LOCAL FAST_FORWARD FOR SELECT TabloAdi FROM @SilinecekTablolar;
OPEN cr;
FETCH NEXT FROM cr INTO @tablo;
WHILE @@FETCH_STATUS = 0
BEGIN
  IF OBJECT_ID(N'dbo.' + QUOTENAME(@tablo), N'U') IS NOT NULL
  BEGIN
    SET @dropSql = N'DROP TABLE [dbo].' + QUOTENAME(@tablo) + N';';
    EXEC sp_executesql @dropSql;
    PRINT N'Dropped: ' + @tablo;
  END
  FETCH NEXT FROM cr INTO @tablo;
END
CLOSE cr;
DEALLOCATE cr;

PRINT N'Eski tablolar temizlendi.';
GO
