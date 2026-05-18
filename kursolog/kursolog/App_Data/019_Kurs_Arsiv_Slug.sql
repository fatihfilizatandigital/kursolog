SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

IF COL_LENGTH(N'dbo.Kurs', N'Slug') IS NULL
BEGIN
    ALTER TABLE dbo.Kurs
    ADD Slug NVARCHAR(120) NULL;
END
GO

IF COL_LENGTH(N'dbo.Kurs', N'ArsivlendiMi') IS NULL
BEGIN
    ALTER TABLE dbo.Kurs
    ADD ArsivlendiMi BIT NOT NULL CONSTRAINT DF_Kurs_ArsivlendiMi DEFAULT ((0));
END
GO

IF COL_LENGTH(N'dbo.Kurs', N'ArsivTarihi') IS NULL
BEGIN
    ALTER TABLE dbo.Kurs
    ADD ArsivTarihi DATETIME NULL;
END
GO

DECLARE @Id INT;
DECLARE @Ad NVARCHAR(200);
DECLARE @BaseSlug NVARCHAR(120);
DECLARE @CandidateSlug NVARCHAR(120);
DECLARE @Suffix INT;

DECLARE kurs_slug_cursor CURSOR LOCAL FAST_FORWARD FOR
SELECT Id, Ad
FROM dbo.Kurs
WHERE ISNULL(LTRIM(RTRIM(Slug)), N'') = N'';

OPEN kurs_slug_cursor;
FETCH NEXT FROM kurs_slug_cursor INTO @Id, @Ad;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @BaseSlug = LOWER(LTRIM(RTRIM(ISNULL(@Ad, N''))));
    SET @BaseSlug = REPLACE(@BaseSlug, N'ç', N'c');
    SET @BaseSlug = REPLACE(@BaseSlug, N'ğ', N'g');
    SET @BaseSlug = REPLACE(@BaseSlug, N'ı', N'i');
    SET @BaseSlug = REPLACE(@BaseSlug, N'ö', N'o');
    SET @BaseSlug = REPLACE(@BaseSlug, N'ş', N's');
    SET @BaseSlug = REPLACE(@BaseSlug, N'ü', N'u');
    SET @BaseSlug = REPLACE(@BaseSlug, N'&', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'/', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'\', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'.', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N',', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N':', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N';', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'(', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N')', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'[', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N']', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'{', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'}', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'''', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'"', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'+', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'=', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'*', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'?', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'!', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'@', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'#', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'%', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'^', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'`', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'~', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'|', N' ');
    SET @BaseSlug = REPLACE(@BaseSlug, N'_', N'-');
    SET @BaseSlug = REPLACE(@BaseSlug, N' ', N'-');

    WHILE PATINDEX(N'%[^a-z0-9-]%', @BaseSlug) > 0
        SET @BaseSlug = STUFF(@BaseSlug, PATINDEX(N'%[^a-z0-9-]%', @BaseSlug), 1, N'');

    WHILE CHARINDEX(N'--', @BaseSlug) > 0
        SET @BaseSlug = REPLACE(@BaseSlug, N'--', N'-');

    SET @BaseSlug = LEFT(LTRIM(RTRIM(@BaseSlug)), 120);
    WHILE LEFT(@BaseSlug, 1) = N'-'
        SET @BaseSlug = SUBSTRING(@BaseSlug, 2, LEN(@BaseSlug));
    WHILE RIGHT(@BaseSlug, 1) = N'-'
        SET @BaseSlug = LEFT(@BaseSlug, LEN(@BaseSlug) - 1);

    IF ISNULL(@BaseSlug, N'') = N''
        SET @BaseSlug = N'kurs-' + CAST(@Id AS NVARCHAR(20));

    IF @BaseSlug IN (N'account', N'admin', N'api', N'contact', N'home', N'index', N'kategori', N'kurs', N'kurum', N'login', N'odeme', N'personel', N'register', N'search', N'signin', N'signup')
        SET @BaseSlug = LEFT(@BaseSlug + N'-' + CAST(@Id AS NVARCHAR(20)), 120);

    SET @CandidateSlug = @BaseSlug;
    SET @Suffix = 2;

    WHILE EXISTS (SELECT 1 FROM dbo.Kurs WHERE Slug = @CandidateSlug AND Id <> @Id)
    BEGIN
        SET @CandidateSlug = LEFT(@BaseSlug, 120 - LEN(CAST(@Suffix AS NVARCHAR(20))) - 1) + N'-' + CAST(@Suffix AS NVARCHAR(20));
        SET @Suffix = @Suffix + 1;
    END

    UPDATE dbo.Kurs
    SET Slug = @CandidateSlug
    WHERE Id = @Id;

    FETCH NEXT FROM kurs_slug_cursor INTO @Id, @Ad;
END

CLOSE kurs_slug_cursor;
DEALLOCATE kurs_slug_cursor;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Kurs')
      AND name = N'UX_Kurs_Slug'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_Kurs_Slug
        ON dbo.Kurs(Slug)
        WHERE Slug IS NOT NULL;
END
GO
