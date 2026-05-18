-- Admin rolu yanlislikla pasife alindiginda veya RolYetki bosaldiginda kurtarma.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

UPDATE dbo.Rol SET Aktif = 1 WHERE Kod = N'admin';
GO

DECLARE @AdminRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');

IF @AdminRoleId IS NOT NULL
BEGIN
    DELETE FROM dbo.RolYetki WHERE RolId = @AdminRoleId;

    INSERT INTO dbo.RolYetki (RolId, YetkiKodu)
    SELECT @AdminRoleId, y.Kod
    FROM dbo.YetkiKodu y
    WHERE y.Aktif = 1;
END
GO
