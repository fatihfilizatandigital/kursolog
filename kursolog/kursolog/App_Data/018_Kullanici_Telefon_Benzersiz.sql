SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

IF OBJECT_ID(N'dbo.NormalizeTelefon', N'FN') IS NULL
BEGIN
    EXEC(N'
CREATE FUNCTION dbo.NormalizeTelefon(@telefon NVARCHAR(30))
RETURNS NVARCHAR(20)
AS
BEGIN
    DECLARE @value NVARCHAR(30) = LTRIM(RTRIM(ISNULL(@telefon, N'''')));

    IF @value = N''''
        RETURN NULL;

    SET @value = REPLACE(@value, N'' '', N'''');
    SET @value = REPLACE(@value, N''-'', N'''');
    SET @value = REPLACE(@value, N''('', N'''');
    SET @value = REPLACE(@value, N'')'', N'''');
    SET @value = REPLACE(@value, N''+'', N'''');
    SET @value = REPLACE(@value, N''.'', N'''');
    SET @value = REPLACE(@value, N''/'', N'''');
    SET @value = REPLACE(@value, NCHAR(9), N'''');

    IF @value = N''''
        RETURN NULL;

    IF LEN(@value) = 12 AND LEFT(@value, 2) = N''90''
        SET @value = N''0'' + SUBSTRING(@value, 3, 10);
    ELSE IF LEN(@value) = 10 AND LEFT(@value, 1) = N''5''
        SET @value = N''0'' + @value;

    RETURN @value;
END
')
END
GO

IF COL_LENGTH(N'dbo.Kullanici', N'TelefonNormalized') IS NULL
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD TelefonNormalized NVARCHAR(20) NULL;
END
GO

UPDATE dbo.Kullanici
SET TelefonNormalized = dbo.NormalizeTelefon(Telefon)
WHERE ISNULL(TelefonNormalized, N'') <> ISNULL(dbo.NormalizeTelefon(Telefon), N'');
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Kullanici')
      AND name = N'IX_Kullanici_TelefonNormalized'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Kullanici_TelefonNormalized
        ON dbo.Kullanici(TelefonNormalized)
        WHERE TelefonNormalized IS NOT NULL;
END
GO

CREATE OR ALTER TRIGGER dbo.TR_Kullanici_Telefon_Benzersiz
ON dbo.Kullanici
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF TRIGGER_NESTLEVEL() > 1
        RETURN;

    UPDATE k
    SET TelefonNormalized = dbo.NormalizeTelefon(i.Telefon)
    FROM dbo.Kullanici k
    INNER JOIN inserted i ON i.Id = k.Id;

    IF EXISTS (
        SELECT 1
        FROM (
            SELECT dbo.NormalizeTelefon(i.Telefon) AS TelefonNormalized
            FROM inserted i
        ) AS InsertedNormalized
        WHERE TelefonNormalized IS NOT NULL
        GROUP BY TelefonNormalized
        HAVING COUNT(1) > 1
    )
    BEGIN
        THROW 51000, N'Ayni telefon numarasi ile birden fazla hesap olusturulamaz.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM (
            SELECT i.Id, dbo.NormalizeTelefon(i.Telefon) AS TelefonNormalized
            FROM inserted i
        ) AS i
        INNER JOIN dbo.Kullanici k
            ON k.TelefonNormalized = i.TelefonNormalized
           AND k.Id <> i.Id
        WHERE i.TelefonNormalized IS NOT NULL
    )
    BEGIN
        THROW 51000, N'Bu telefon numarasi baska bir hesapta kullaniliyor.', 1;
    END;
END
GO
