-- ============================================================
-- Kursolog - Detaylı Kategori ve Alt Kategoriler
-- Mevcut veritabanına ek kategoriler ekler. İlk kurulumda
-- Kursolog_CreateTables.sql çalıştırıldıktan sonra bu script'i çalıştırın.
-- ============================================================
USE [Kursolog];
GO

-- Üst kategoriler (Id 1-7 zaten var; yeni üst kategoriler ekleniyor)
IF NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Spor ve Fitness')
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES (N'Spor ve Fitness', NULL, 8);
IF NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Müzik')
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES (N'Müzik', NULL, 9);
IF NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Sağlık ve Yaşam')
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES (N'Sağlık ve Yaşam', NULL, 10);
IF NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İş ve Yönetim')
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES (N'İş ve Yönetim', NULL, 11);
GO

-- Alt kategoriler: Bilişim ve Teknoloji (UstKategoriId = 1)
DECLARE @Bilisim INT = 1;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Programlama', @Bilisim, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Programlama' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Grafik Tasarım', @Bilisim, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Grafik Tasarım' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Siber Güvenlik', @Bilisim, 12 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Siber Güvenlik' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Yapay Zeka', @Bilisim, 13 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Yapay Zeka' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ofis Programları', @Bilisim, 14 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ofis Programları' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'CAD / Teknik Çizim', @Bilisim, 15 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'CAD / Teknik Çizim' AND UstKategoriId = @Bilisim);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Bilgisayar Okuryazarlığı', @Bilisim, 16 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Bilgisayar Okuryazarlığı' AND UstKategoriId = @Bilisim);
GO

-- Dini Eğitimler (2)
DECLARE @Dini INT = 2;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Siyer', @Dini, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Siyer' AND UstKategoriId = @Dini);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Tefsir', @Dini, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Tefsir' AND UstKategoriId = @Dini);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Hadis', @Dini, 12 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Hadis' AND UstKategoriId = @Dini);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Fıkıh', @Dini, 13 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Fıkıh' AND UstKategoriId = @Dini);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Tecvid', @Dini, 14 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Tecvid' AND UstKategoriId = @Dini);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Arapça (Dini)', @Dini, 15 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Arapça (Dini)' AND UstKategoriId = @Dini);
GO

-- Ehliyet (3)
DECLARE @Ehliyet INT = 3;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ehliyet B', @Ehliyet, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ehliyet B' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ehliyet C', @Ehliyet, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ehliyet C' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ehliyet D', @Ehliyet, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ehliyet D' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ehliyet E', @Ehliyet, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ehliyet E' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ehliyet A / A1 / A2', @Ehliyet, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ehliyet A / A1 / A2' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Trafik Eğitimi', @Ehliyet, 6 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Trafik Eğitimi' AND UstKategoriId = @Ehliyet);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İlk Yardım', @Ehliyet, 7 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İlk Yardım' AND UstKategoriId = @Ehliyet);
GO

-- Hobi ve El Sanatları (4)
DECLARE @Hobi INT = 4;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Seramik', @Hobi, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Seramik' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Takı Tasarım', @Hobi, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Takı Tasarım' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Dikiş ve Nakış', @Hobi, 12 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Dikiş ve Nakış' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Örgü ve Tığ', @Hobi, 13 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Örgü ve Tığ' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ahşap Boyama', @Hobi, 14 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ahşap Boyama' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Fotoğrafçılık', @Hobi, 15 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Fotoğrafçılık' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Kaligrafi', @Hobi, 16 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Kaligrafi' AND UstKategoriId = @Hobi);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Ebru', @Hobi, 17 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Ebru' AND UstKategoriId = @Hobi);
GO

-- Kişisel Gelişim (5)
DECLARE @Kisisel INT = 5;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Diksiyon', @Kisisel, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Diksiyon' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Stres Yönetimi', @Kisisel, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Stres Yönetimi' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Motivasyon', @Kisisel, 12 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Motivasyon' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Kariyer Planlama', @Kisisel, 13 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Kariyer Planlama' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Sunum Teknikleri', @Kisisel, 14 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Sunum Teknikleri' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Müzakere', @Kisisel, 15 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Müzakere' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Özgüven', @Kisisel, 16 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Özgüven' AND UstKategoriId = @Kisisel);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Hızlı Okuma', @Kisisel, 17 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Hızlı Okuma' AND UstKategoriId = @Kisisel);
GO

-- Yabancı Dil (6)
DECLARE @Dil INT = 6;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İngilizce', @Dil, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İngilizce' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Almanca', @Dil, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Almanca' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Fransızca', @Dil, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Fransızca' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İspanyolca', @Dil, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İspanyolca' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Arapça', @Dil, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Arapça' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Rusça', @Dil, 6 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Rusça' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Çince', @Dil, 7 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Çince' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İtalyanca', @Dil, 8 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İtalyanca' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Japonca', @Dil, 9 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Japonca' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İş İngilizcesi', @Dil, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İş İngilizcesi' AND UstKategoriId = @Dil);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'YDS / YÖKDİL Hazırlık', @Dil, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'YDS / YÖKDİL Hazırlık' AND UstKategoriId = @Dil);
GO

-- Eğitim ve Sınav (7)
DECLARE @Sinav INT = 7;
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'LGS Hazırlık', @Sinav, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'LGS Hazırlık' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'YKS / TYT / AYT', @Sinav, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'YKS / TYT / AYT' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'KPSS', @Sinav, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'KPSS' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'ALES', @Sinav, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'ALES' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'DGS', @Sinav, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'DGS' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'TUS', @Sinav, 6 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'TUS' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Matematik', @Sinav, 7 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Matematik' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Fizik', @Sinav, 8 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Fizik' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Kimya', @Sinav, 9 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Kimya' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Biyoloji', @Sinav, 10 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Biyoloji' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Tarih', @Sinav, 11 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Tarih' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Coğrafya', @Sinav, 12 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Coğrafya' AND UstKategoriId = @Sinav);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Türkçe / Edebiyat', @Sinav, 13 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Türkçe / Edebiyat' AND UstKategoriId = @Sinav);
GO

-- Spor ve Fitness (yeni üst kategori - Id 8 olacak)
DECLARE @SporId INT = (SELECT Id FROM dbo.Kategori WHERE Ad = N'Spor ve Fitness' AND UstKategoriId IS NULL);
IF @SporId IS NOT NULL
BEGIN
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Fitness', @SporId, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Fitness' AND UstKategoriId = @SporId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Yoga', @SporId, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Yoga' AND UstKategoriId = @SporId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Pilates', @SporId, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Pilates' AND UstKategoriId = @SporId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Yüzme', @SporId, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Yüzme' AND UstKategoriId = @SporId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Dans', @SporId, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Dans' AND UstKategoriId = @SporId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Savunma Sporları', @SporId, 6 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Savunma Sporları' AND UstKategoriId = @SporId);
END
GO

-- Müzik (yeni üst kategori)
DECLARE @MuzikId INT = (SELECT Id FROM dbo.Kategori WHERE Ad = N'Müzik' AND UstKategoriId IS NULL);
IF @MuzikId IS NOT NULL
BEGIN
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Gitar', @MuzikId, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Gitar' AND UstKategoriId = @MuzikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Piyano', @MuzikId, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Piyano' AND UstKategoriId = @MuzikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Keman', @MuzikId, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Keman' AND UstKategoriId = @MuzikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Bağlama', @MuzikId, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Bağlama' AND UstKategoriId = @MuzikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Şan / Ses', @MuzikId, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Şan / Ses' AND UstKategoriId = @MuzikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Müzik Teorisi', @MuzikId, 6 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Müzik Teorisi' AND UstKategoriId = @MuzikId);
END
GO

-- Sağlık ve Yaşam (yeni üst kategori)
DECLARE @SaglikId INT = (SELECT Id FROM dbo.Kategori WHERE Ad = N'Sağlık ve Yaşam' AND UstKategoriId IS NULL);
IF @SaglikId IS NOT NULL
BEGIN
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Beslenme', @SaglikId, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Beslenme' AND UstKategoriId = @SaglikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İlk Yardım (Sertifika)', @SaglikId, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İlk Yardım (Sertifika)' AND UstKategoriId = @SaglikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Çocuk Gelişimi', @SaglikId, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Çocuk Gelişimi' AND UstKategoriId = @SaglikId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Yaşam Koçluğu', @SaglikId, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Yaşam Koçluğu' AND UstKategoriId = @SaglikId);
END
GO

-- İş ve Yönetim (yeni üst kategori)
DECLARE @IsId INT = (SELECT Id FROM dbo.Kategori WHERE Ad = N'İş ve Yönetim' AND UstKategoriId IS NULL);
IF @IsId IS NOT NULL
BEGIN
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Proje Yönetimi', @IsId, 1 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Proje Yönetimi' AND UstKategoriId = @IsId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Pazarlama', @IsId, 2 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Pazarlama' AND UstKategoriId = @IsId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'İnsan Kaynakları', @IsId, 3 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'İnsan Kaynakları' AND UstKategoriId = @IsId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Muhasebe', @IsId, 4 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Muhasebe' AND UstKategoriId = @IsId);
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira)
SELECT N'Girişimcilik', @IsId, 5 WHERE NOT EXISTS (SELECT 1 FROM dbo.Kategori WHERE Ad = N'Girişimcilik' AND UstKategoriId = @IsId);
END
GO

PRINT N'Detaylı kategoriler eklendi.';
GO
