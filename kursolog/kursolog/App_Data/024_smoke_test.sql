SET NOCOUNT ON;
DECLARE @AdminId INT = (SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol = 3 AND Aktif = 1 ORDER BY Id);
DECLARE @KurumId INT = (SELECT TOP 1 Id FROM dbo.Kurum ORDER BY Id);
DECLARE @KategoriId INT = (SELECT TOP 1 Id FROM dbo.Kategori ORDER BY Id);

IF @AdminId IS NULL THROW 51030, N'Admin kullanicisi bulunamadi.', 1;
IF @KurumId IS NULL THROW 51031, N'Kurum kaydi bulunamadi.', 1;
IF @KategoriId IS NULL THROW 51032, N'Kategori bulunamadi.', 1;

DECLARE @Stamp NVARCHAR(30) = REPLACE(CONVERT(NVARCHAR(19), GETUTCDATE(), 126), ':', '');
DECLARE @UrunAd NVARCHAR(300) = N'SMOKE-URUN-' + @Stamp;
DECLARE @YetkisizUrunAd NVARCHAR(300) = N'SMOKE-YETKISIZ-URUN-' + @Stamp;

INSERT INTO dbo.Urun (Ad, Slug, KisaAciklama, Aciklama, VarsayilanFiyat, KategoriId, Online, Aktif, OlusturanKullaniciId)
VALUES (@UrunAd, LOWER(REPLACE(@UrunAd, N' ', N'-')), N'Smoke urun', N'Smoke test urunu', 1500, @KategoriId, 1, 1, @AdminId);
DECLARE @UrunId INT = SCOPE_IDENTITY();

INSERT INTO dbo.KurumUrunYetki (KurumId, UrunId, Aktif, NotMetni, YetkiVerenKullaniciId)
VALUES (@KurumId, @UrunId, 1, N'Smoke test yetkisi', @AdminId);

INSERT INTO dbo.Kurs (Ad, KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId)
VALUES (N'SMOKE-KURS-' + @Stamp, N'Smoke kurs', N'Smoke kurs aciklama', 1700, @KategoriId, @KurumId, 1, 1, NULL, @AdminId);
DECLARE @KursId INT = SCOPE_IDENTITY();

INSERT INTO dbo.Ilan (Slug, KurumId, UrunId, KursId, Baslik, KisaAciklama, Aciklama, Fiyat, Kontenjan, Online, Aktif, SatisTipi, OlusturanKullaniciId)
VALUES (LOWER(REPLACE(N'smoke-ilan-' + @Stamp, N' ', N'-')), @KurumId, @UrunId, @KursId, N'SMOKE-ILAN-' + @Stamp, N'Smoke ilan', N'Smoke ilan aciklama', 1700, 12, 1, 1, 0, @AdminId);
DECLARE @IlanId INT = SCOPE_IDENTITY();

INSERT INTO dbo.Urun (Ad, Slug, KisaAciklama, Aciklama, VarsayilanFiyat, KategoriId, Online, Aktif, OlusturanKullaniciId)
VALUES (@YetkisizUrunAd, LOWER(REPLACE(@YetkisizUrunAd, N' ', N'-')), N'Yetkisiz urun', N'Yetkisiz urun aciklama', 2100, @KategoriId, 1, 1, @AdminId);
DECLARE @YetkisizUrunId INT = SCOPE_IDENTITY();

DECLARE @NegatifTestGecti BIT = 0;
BEGIN TRY
    INSERT INTO dbo.Ilan (Slug, KurumId, UrunId, Baslik, Fiyat, Online, Aktif, SatisTipi, OlusturanKullaniciId)
    VALUES (LOWER(REPLACE(N'smoke-ilan-yetkisiz-' + @Stamp, N' ', N'-')), @KurumId, @YetkisizUrunId, N'SMOKE-YETKISIZ-ILAN-' + @Stamp, 2200, 1, 1, 0, @AdminId);
END TRY
BEGIN CATCH
    SET @NegatifTestGecti = 1;
END CATCH;

SELECT 
    @AdminId AS AdminId,
    @KurumId AS KurumId,
    @KategoriId AS KategoriId,
    @UrunId AS EklenenUrunId,
    @KursId AS EklenenKursId,
    @IlanId AS EklenenIlanId,
    @NegatifTestGecti AS YetkisizUrunEngellendi;
