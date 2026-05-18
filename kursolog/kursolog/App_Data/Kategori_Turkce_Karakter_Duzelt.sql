-- ============================================================
-- Kategori.Ad icindeki Turkce karakter bozulmalarini duzeltir.
-- HEDEF KARAKTERLER NCHAR() ile yazildi - script dosya encoding'i
-- ne olursa olsun dogru Unicode kaydedilir.
-- Mojibake: UTF-8'in Latin-1 gibi okunmasi (ÅŸ->s, Ã§->c, vb.)
-- ============================================================
USE [Kursolog];
GO

-- Yanlis (mojibake) -> Dogru (Unicode NCHAR ile)
-- s = U+015F, c = U+00E7, g = U+011F, o = U+00F6, u = U+00FC
-- i (noktali) = U+0131, I (noktali buyuk) = U+0130
-- Buyuk: S = U+015E, G = U+011E, O = U+00D6, U = U+00DC

UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C5) + NCHAR(0x0178), NCHAR(0x015F));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C3) + NCHAR(0x00A7), NCHAR(0x00E7));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C4) + NCHAR(0x0178), NCHAR(0x011F));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C3) + NCHAR(0x00B6), NCHAR(0x00F6));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C3) + NCHAR(0x00BC), NCHAR(0x00FC));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C4) + NCHAR(0x00B1), NCHAR(0x0131));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C4) + NCHAR(0x00B0), NCHAR(0x0130));

UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C5) + NCHAR(0x9E), NCHAR(0x015E));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C4) + NCHAR(0x9E), NCHAR(0x011E));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C3) + NCHAR(0x96), NCHAR(0x00D6));
UPDATE dbo.Kategori SET Ad = REPLACE(Ad, NCHAR(0x00C3) + NCHAR(0x9C), NCHAR(0x00DC));

PRINT 'Kategori Turkce karakter duzeltmeleri uygulandi.';
GO
