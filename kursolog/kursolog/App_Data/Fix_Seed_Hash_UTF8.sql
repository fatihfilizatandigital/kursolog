USE [Kursolog];
GO

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

BEGIN TRY
    BEGIN TRAN;

    -- Uygulama SifreHelper: SHA256(UTF8(password)) -> Base64
    -- ASCII sifrelerde HASHBYTES icin varchar kullanimi UTF8 ile ayni byte sonucunu verir.
    ;WITH UserSeed AS
    (
        SELECT N'ali.ogrenci@kursolog.com' AS Email, HASHBYTES('SHA2_256', 'Test123!') AS H
        UNION ALL SELECT N'ayse.ogrenci@kursolog.com', HASHBYTES('SHA2_256', 'Test123!')
        UNION ALL SELECT N'mehmet.ogrenci@kursolog.com', HASHBYTES('SHA2_256', 'Test123!')
        UNION ALL SELECT N'kurum.tech@kursolog.com', HASHBYTES('SHA2_256', 'Kurum123!')
        UNION ALL SELECT N'kurum.dil@kursolog.com', HASHBYTES('SHA2_256', 'Kurum123!')
        UNION ALL SELECT N'kurum.peak@kursolog.com', HASHBYTES('SHA2_256', 'Kurum123!')
        UNION ALL SELECT N'personel@kursolog.com', HASHBYTES('SHA2_256', 'Personel123!')
        UNION ALL SELECT N'admin@kursolog.com', HASHBYTES('SHA2_256', 'Admin123!')
    )
    UPDATE k
    SET k.SifreHash = CAST(N'' AS xml).value('xs:base64Binary(sql:column("s.H"))', 'varchar(88)')
    FROM dbo.Kullanici k
    INNER JOIN UserSeed s ON s.Email = k.Email;

    ;WITH KurumSeed AS
    (
        SELECT N'iletisim@techakademi.com' AS Email, HASHBYTES('SHA2_256', 'Kurum123!') AS H
        UNION ALL SELECT N'destek@globaldil.com', HASHBYTES('SHA2_256', 'Kurum123!')
        UNION ALL SELECT N'info@peakperformans.com', HASHBYTES('SHA2_256', 'Kurum123!')
    )
    UPDATE k
    SET k.SifreHash = CAST(N'' AS xml).value('xs:base64Binary(sql:column("s.H"))', 'varchar(88)')
    FROM dbo.Kurum k
    INNER JOIN KurumSeed s ON s.Email = k.Email;

    COMMIT TRAN;
    PRINT N'Seed kullanici/kurum hashleri UTF8-SHA256 base64 formatina duzeltildi.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    THROW;
END CATCH;
GO

