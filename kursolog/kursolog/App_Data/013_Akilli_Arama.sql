-- Akilli arama yardimci tablolari ve baslangic verileri.
-- Kursolog'a sor aramasinda typo toleransi, synonym ve intent yorumlama icin kullanilir.

IF OBJECT_ID(N'dbo.SearchStopWord', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SearchStopWord (
        TermNormalized NVARCHAR(100) NOT NULL PRIMARY KEY,
        Aciklama NVARCHAR(200) NULL,
        Aktif BIT NOT NULL CONSTRAINT DF_SearchStopWord_Aktif DEFAULT 1
    );
END
GO

IF OBJECT_ID(N'dbo.SearchSynonym', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SearchSynonym (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        SourceTermNormalized NVARCHAR(100) NOT NULL,
        TargetTermNormalized NVARCHAR(100) NOT NULL,
        MatchTipi NVARCHAR(30) NOT NULL CONSTRAINT DF_SearchSynonym_MatchTipi DEFAULT N'synonym',
        ScoreBoost DECIMAL(6,2) NOT NULL CONSTRAINT DF_SearchSynonym_ScoreBoost DEFAULT 0.25,
        Aktif BIT NOT NULL CONSTRAINT DF_SearchSynonym_Aktif DEFAULT 1
    );

    CREATE INDEX IX_SearchSynonym_SourceTermNormalized
        ON dbo.SearchSynonym(SourceTermNormalized, Aktif);
END
GO

IF OBJECT_ID(N'dbo.SearchIntentRule', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SearchIntentRule (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TermNormalized NVARCHAR(100) NOT NULL,
        IntentType NVARCHAR(50) NOT NULL,
        IntentValue NVARCHAR(100) NULL,
        ScoreBoost DECIMAL(6,2) NOT NULL CONSTRAINT DF_SearchIntentRule_ScoreBoost DEFAULT 0,
        Aktif BIT NOT NULL CONSTRAINT DF_SearchIntentRule_Aktif DEFAULT 1
    );

    CREATE INDEX IX_SearchIntentRule_TermNormalized
        ON dbo.SearchIntentRule(TermNormalized, Aktif);
END
GO

MERGE dbo.SearchStopWord AS target
USING (VALUES
    (N've', N'baglac'),
    (N'ile', N'baglac'),
    (N'icin', N'edat'),
    (N'bir', N'belirsiz artikel'),
    (N'bu', N'isaret zamiri'),
    (N'su', N'isaret zamiri'),
    (N'en', N'ustunluk zarfi'),
    (N'gibi', N'baglac'),
    (N'olan', N'sifat-fiil'),
    (N'kurs', N'genel kelime'),
    (N'kurslar', N'genel kelime'),
    (N'ders', N'genel kelime'),
    (N'dersler', N'genel kelime'),
    (N'egitim', N'genel kelime'),
    (N'egitimler', N'genel kelime')
) AS src(TermNormalized, Aciklama)
ON target.TermNormalized = src.TermNormalized
WHEN MATCHED THEN
    UPDATE SET target.Aciklama = src.Aciklama, target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (TermNormalized, Aciklama, Aktif)
    VALUES (src.TermNormalized, src.Aciklama, 1);
GO

MERGE dbo.SearchSynonym AS target
USING (VALUES
    (N'yuzyuze', N'orgun', N'intent', 0.45),
    (N'yuzyuze', N'yuz yuze', N'synonym', 0.20),
    (N'yuzyüze', N'orgun', N'intent', 0.45),
    (N'yuz yuze', N'orgun', N'intent', 0.45),
    (N'sinif', N'orgun', N'intent', 0.30),
    (N'yuz yüze', N'orgun', N'intent', 0.45),
    (N'online', N'uzaktan', N'synonym', 0.20),
    (N'uzaktan', N'online', N'synonym', 0.20),
    (N'canli', N'online', N'synonym', 0.15),
    (N'kaliteli', N'guzel', N'synonym', 0.20),
    (N'iyi', N'guzel', N'synonym', 0.15),
    (N'uygun', N'ucuz', N'synonym', 0.15),
    (N'ekonomik', N'ucuz', N'synonym', 0.20),
    (N'hesapli', N'ucuz', N'synonym', 0.20),
    (N'indirimli', N'ucuz', N'synonym', 0.20),
    (N'ingilice', N'ingilizce', N'typo', 0.45),
    (N'ingilizcee', N'ingilizce', N'typo', 0.45),
    (N'matamatik', N'matematik', N'typo', 0.45),
    (N'yazilm', N'yazilim', N'typo', 0.45),
    (N'pyhton', N'python', N'typo', 0.45),
    (N'fotoğraf', N'fotograf', N'synonym', 0.15),
    (N'muhasebe', N'on muhasebe', N'synonym', 0.15)
) AS src(SourceTermNormalized, TargetTermNormalized, MatchTipi, ScoreBoost)
ON target.SourceTermNormalized = src.SourceTermNormalized
   AND target.TargetTermNormalized = src.TargetTermNormalized
WHEN MATCHED THEN
    UPDATE SET target.MatchTipi = src.MatchTipi, target.ScoreBoost = src.ScoreBoost, target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (SourceTermNormalized, TargetTermNormalized, MatchTipi, ScoreBoost, Aktif)
    VALUES (src.SourceTermNormalized, src.TargetTermNormalized, src.MatchTipi, src.ScoreBoost, 1);
GO

MERGE dbo.SearchIntentRule AS target
USING (VALUES
    (N'online', N'education', N'online', 0.60),
    (N'uzaktan', N'education', N'online', 0.60),
    (N'canli', N'education', N'online', 0.30),
    (N'orgun', N'education', N'orgun', 0.60),
    (N'yuzyuze', N'education', N'orgun', 0.60),
    (N'yuz yuze', N'education', N'orgun', 0.60),
    (N'guzel', N'quality', N'high', 0.75),
    (N'iyi', N'quality', N'high', 0.65),
    (N'kaliteli', N'quality', N'high', 0.75),
    (N'tavsiye', N'quality', N'high', 0.55),
    (N'populer', N'quality', N'high', 0.50),
    (N'uygun', N'price', N'low', 0.65),
    (N'ucuz', N'price', N'low', 0.75),
    (N'hesapli', N'price', N'low', 0.70),
    (N'ekonomik', N'price', N'low', 0.70),
    (N'indirimli', N'price', N'low', 0.60)
) AS src(TermNormalized, IntentType, IntentValue, ScoreBoost)
ON target.TermNormalized = src.TermNormalized
   AND target.IntentType = src.IntentType
   AND ISNULL(target.IntentValue, N'') = ISNULL(src.IntentValue, N'')
WHEN MATCHED THEN
    UPDATE SET target.ScoreBoost = src.ScoreBoost, target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (TermNormalized, IntentType, IntentValue, ScoreBoost, Aktif)
    VALUES (src.TermNormalized, src.IntentType, src.IntentValue, src.ScoreBoost, 1);
GO
