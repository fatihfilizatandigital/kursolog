USE [Kursolog];
GO

SET NOCOUNT ON;

-- Bu script kategori adlarini encoding bagimsiz sekilde NCHAR ile duzeltir.
-- Id'ler DB_Reset_ve_Guclu_TestVerisi.sql sonrasindaki siraya gore guncellenir.

UPDATE dbo.Kategori SET Ad = N'Bili' + NCHAR(0x015F) + N'im ve Teknoloji' WHERE Id = 1;
UPDATE dbo.Kategori SET Ad = N'Ki' + NCHAR(0x015F) + N'isel Geli' + NCHAR(0x015F) + N'im' WHERE Id = 2;
UPDATE dbo.Kategori SET Ad = N'Yabanc' + NCHAR(0x0131) + N' Dil' WHERE Id = 3;
UPDATE dbo.Kategori SET Ad = N'E' + NCHAR(0x011F) + N'itim ve S' + NCHAR(0x0131) + N'nav' WHERE Id = 4;
UPDATE dbo.Kategori SET Ad = NCHAR(0x0130) + NCHAR(0x015F) + N' ve Y' + NCHAR(0x00F6) + N'netim' WHERE Id = 5;
UPDATE dbo.Kategori SET Ad = N'Spor ve Fitness' WHERE Id = 6;

UPDATE dbo.Kategori SET Ad = N'Web Geli' + NCHAR(0x015F) + N'tirme' WHERE Id = 7;
UPDATE dbo.Kategori SET Ad = N'Mobil Uygulama' WHERE Id = 8;
UPDATE dbo.Kategori SET Ad = N'Veri Bilimi' WHERE Id = 9;
UPDATE dbo.Kategori SET Ad = N'Siber G' + NCHAR(0x00FC) + N'venlik' WHERE Id = 10;
UPDATE dbo.Kategori SET Ad = N'Yapay Zeka' WHERE Id = 11;

UPDATE dbo.Kategori SET Ad = N'Liderlik' WHERE Id = 12;
UPDATE dbo.Kategori SET Ad = NCHAR(0x0130) + N'leti' + NCHAR(0x015F) + N'im' WHERE Id = 13;
UPDATE dbo.Kategori SET Ad = N'Sunum Teknikleri' WHERE Id = 14;

UPDATE dbo.Kategori SET Ad = NCHAR(0x0130) + N'ngilizce' WHERE Id = 15;
UPDATE dbo.Kategori SET Ad = N'Almanca' WHERE Id = 16;
UPDATE dbo.Kategori SET Ad = NCHAR(0x0130) + NCHAR(0x015F) + N' ' + NCHAR(0x0130) + N'ngilizcesi' WHERE Id = 17;

UPDATE dbo.Kategori SET Ad = N'YKS / TYT / AYT' WHERE Id = 18;
UPDATE dbo.Kategori SET Ad = N'KPSS' WHERE Id = 19;
UPDATE dbo.Kategori SET Ad = N'LGS Haz' + NCHAR(0x0131) + N'rl' + NCHAR(0x0131) + N'k' WHERE Id = 20;

UPDATE dbo.Kategori SET Ad = N'Proje Y' + NCHAR(0x00F6) + N'netimi' WHERE Id = 21;
UPDATE dbo.Kategori SET Ad = N'Pazarlama' WHERE Id = 22;
UPDATE dbo.Kategori SET Ad = N'Giri' + NCHAR(0x015F) + N'imcilik' WHERE Id = 23;

UPDATE dbo.Kategori SET Ad = N'Fitness' WHERE Id = 24;
UPDATE dbo.Kategori SET Ad = N'Yoga' WHERE Id = 25;
UPDATE dbo.Kategori SET Ad = N'Pilates' WHERE Id = 26;

PRINT N'Kategori adlari NCHAR ile duzeltildi.';
GO
