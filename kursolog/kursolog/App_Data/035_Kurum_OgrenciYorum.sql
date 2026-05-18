-- Kurum genel puani ve yorumlari (bu kurumdan en az bir ilan satin alan ogrenciler yazabilir).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.KurumOgrenciYorum', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumOgrenciYorum (
        Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId             INT NOT NULL,
        KullaniciId         INT NOT NULL,
        Puan                TINYINT NOT NULL,
        Yorum               NVARCHAR(2000) NOT NULL,
        OlusturmaTarihi     DATETIME2 NOT NULL CONSTRAINT DF_KurumOgrenciYorum_Olusturma DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KurumOgrenciYorum_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KurumOgrenciYorum_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT CK_KurumOgrenciYorum_Puan CHECK (Puan >= 1 AND Puan <= 5)
    );
    CREATE INDEX IX_KurumOgrenciYorum_KurumId ON dbo.KurumOgrenciYorum(KurumId);
    CREATE INDEX IX_KurumOgrenciYorum_KullaniciId ON dbo.KurumOgrenciYorum(KullaniciId);
    CREATE UNIQUE INDEX IX_KurumOgrenciYorum_KurumKullanici ON dbo.KurumOgrenciYorum(KurumId, KullaniciId);
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Kurum', N'OrtalamaPuan') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum ADD OrtalamaPuan DECIMAL(3,2) NULL;
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Kurum', N'DegerlendirmeSayisi') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum ADD DegerlendirmeSayisi INT NOT NULL CONSTRAINT DF_Kurum_DegerlendirmeSayisi DEFAULT 0 WITH VALUES;
END
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.KurumOgrenciYorum', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Kurum', N'DegerlendirmeSayisi') IS NOT NULL
BEGIN
    UPDATE ku
    SET OrtalamaPuan = src.OrtalamaPuan,
        DegerlendirmeSayisi = src.DegerlendirmeSayisi
    FROM dbo.Kurum ku
    INNER JOIN (
        SELECT KurumId,
               CAST(AVG(CAST(Puan AS DECIMAL(10,2))) AS DECIMAL(3,2)) AS OrtalamaPuan,
               COUNT(1) AS DegerlendirmeSayisi
        FROM dbo.KurumOgrenciYorum
        GROUP BY KurumId
    ) src ON src.KurumId = ku.Id;

    UPDATE dbo.Kurum
    SET OrtalamaPuan = NULL, DegerlendirmeSayisi = 0
    WHERE Id NOT IN (SELECT DISTINCT KurumId FROM dbo.KurumOgrenciYorum);
END
GO
