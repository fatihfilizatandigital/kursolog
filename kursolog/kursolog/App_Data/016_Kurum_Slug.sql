-- Kurum public slug/kullanici adi destegi.

IF COL_LENGTH(N'dbo.Kurum', N'Slug') IS NULL
BEGIN
    ALTER TABLE dbo.Kurum
    ADD Slug NVARCHAR(80) NULL;
END
GO

DECLARE @Id INT;
DECLARE @Ad NVARCHAR(200);
DECLARE @BaseSlug NVARCHAR(80);
DECLARE @CandidateSlug NVARCHAR(80);
DECLARE @Suffix INT;

DECLARE kurum_slug_cursor CURSOR LOCAL FAST_FORWARD FOR
SELECT Id, Ad
FROM dbo.Kurum
WHERE ISNULL(LTRIM(RTRIM(Slug)), N'') = N'';

OPEN kurum_slug_cursor;
FETCH NEXT FROM kurum_slug_cursor INTO @Id, @Ad;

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

    SET @BaseSlug = LEFT(LTRIM(RTRIM(@BaseSlug)), 80);
    WHILE LEFT(@BaseSlug, 1) = N'-'
        SET @BaseSlug = SUBSTRING(@BaseSlug, 2, LEN(@BaseSlug));
    WHILE RIGHT(@BaseSlug, 1) = N'-'
        SET @BaseSlug = LEFT(@BaseSlug, LEN(@BaseSlug) - 1);

    IF ISNULL(@BaseSlug, N'') = N''
        SET @BaseSlug = N'kurum-' + CAST(@Id AS NVARCHAR(20));

    IF @BaseSlug IN (N'account', N'admin', N'api', N'contact', N'home', N'index', N'kategori', N'kurs', N'kurum', N'login', N'odeme', N'personel', N'register', N'search', N'signin', N'signup')
        SET @BaseSlug = LEFT(@BaseSlug + N'-' + CAST(@Id AS NVARCHAR(20)), 80);

    SET @CandidateSlug = @BaseSlug;
    SET @Suffix = 2;

    WHILE EXISTS (SELECT 1 FROM dbo.Kurum WHERE Slug = @CandidateSlug AND Id <> @Id)
    BEGIN
        SET @CandidateSlug = LEFT(@BaseSlug, 80 - LEN(CAST(@Suffix AS NVARCHAR(20))) - 1) + N'-' + CAST(@Suffix AS NVARCHAR(20));
        SET @Suffix = @Suffix + 1;
    END

    UPDATE dbo.Kurum
    SET Slug = @CandidateSlug
    WHERE Id = @Id;

    FETCH NEXT FROM kurum_slug_cursor INTO @Id, @Ad;
END

CLOSE kurum_slug_cursor;
DEALLOCATE kurum_slug_cursor;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Kurum')
      AND name = N'UX_Kurum_Slug'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_Kurum_Slug
        ON dbo.Kurum(Slug)
        WHERE Slug IS NOT NULL;
END
GO
