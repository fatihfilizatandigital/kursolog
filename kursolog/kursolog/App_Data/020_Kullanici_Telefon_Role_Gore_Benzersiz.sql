SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Kullanici')
      AND name = N'IX_Kullanici_Rol_TelefonNormalized'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Kullanici_Rol_TelefonNormalized
        ON dbo.Kullanici(Rol, TelefonNormalized)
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
            SELECT
                i.Rol,
                dbo.NormalizeTelefon(i.Telefon) AS TelefonNormalized
            FROM inserted i
        ) AS InsertedNormalized
        WHERE TelefonNormalized IS NOT NULL
        GROUP BY Rol, TelefonNormalized
        HAVING COUNT(1) > 1
    )
    BEGIN
        THROW 51000, N'Ayni rol icin ayni telefon numarasi ile birden fazla hesap olusturulamaz.', 1;
    END;

    IF EXISTS (
        SELECT 1
        FROM (
            SELECT
                i.Id,
                i.Rol,
                dbo.NormalizeTelefon(i.Telefon) AS TelefonNormalized
            FROM inserted i
        ) AS i
        INNER JOIN dbo.Kullanici k
            ON k.TelefonNormalized = i.TelefonNormalized
           AND k.Rol = i.Rol
           AND k.Id <> i.Id
        WHERE i.TelefonNormalized IS NOT NULL
    )
    BEGIN
        THROW 51000, N'Bu telefon numarasi ayni hesap turunde baska bir hesapta kullaniliyor.', 1;
    END;
END
GO
