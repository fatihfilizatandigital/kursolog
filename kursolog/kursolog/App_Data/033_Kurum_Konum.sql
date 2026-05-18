-- Kurum varsayilan konumu (ilanlarda tek tusla) + Kurs ilan konumu (008 ile ayni; idempotent).
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KonumSehir')
    ALTER TABLE dbo.Kurs ADD KonumSehir NVARCHAR(120) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KonumIlce')
    ALTER TABLE dbo.Kurs ADD KonumIlce NVARCHAR(120) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KonumAdres')
    ALTER TABLE dbo.Kurs ADD KonumAdres NVARCHAR(500) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KonumEnlem')
    ALTER TABLE dbo.Kurs ADD KonumEnlem DECIMAL(10, 7) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurs') AND name = N'KonumBoylam')
    ALTER TABLE dbo.Kurs ADD KonumBoylam DECIMAL(10, 7) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'HazirKursKonumSehir')
    ALTER TABLE dbo.Kurum ADD HazirKursKonumSehir NVARCHAR(120) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'HazirKursKonumIlce')
    ALTER TABLE dbo.Kurum ADD HazirKursKonumIlce NVARCHAR(120) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'HazirKursKonumAdres')
    ALTER TABLE dbo.Kurum ADD HazirKursKonumAdres NVARCHAR(500) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'HazirKursKonumEnlem')
    ALTER TABLE dbo.Kurum ADD HazirKursKonumEnlem DECIMAL(10, 7) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'HazirKursKonumBoylam')
    ALTER TABLE dbo.Kurum ADD HazirKursKonumBoylam DECIMAL(10, 7) NULL;
