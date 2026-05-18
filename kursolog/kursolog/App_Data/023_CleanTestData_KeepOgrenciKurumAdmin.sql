/* ============================================================================
   TUM TEST VERILERINI TEMIZLE
   KORUR: Tum ogrenci hesaplari (Rol=0), tum kurum hesaplari (Rol=1) ve Kurum
          kayitlari, Kategori agaci, arama sozlukleri (Search*), sistem
          rozet verileri (Rol, RolYetki, PanelModul, YetkiKodu).
   KORUR: TAM BIR (1) SISTEM YONETICISI (Rol=3) — varsayilan: en dusuk Id.
   SILINIR: TUM kurslar, siparis, sepet, sertifika, acik artirma, personel
            (Rol=2), ek admin hesaplari (Rol=3, korunan disinda), mesaj/destek
            kayitlari, kurum urun sablonlari, diger islem verileri.

   ONCE YEDEK ALIN. Geri alma yok; tek seferlik calistirilir.

   Istege bagli: asagidaki @KorunacakAdminId degerini belirli bir yonetici
   ID ile degistirebilirsiniz (o kullanici silinmez, diger Rol=3 silinir).
   ============================================================================ */

USE [Kursolog];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;

-- NULL birakirsaniz en dusuk Id'li Rol=3 kullanici korunur.
DECLARE @KorunacakAdminId INT = NULL;
DECLARE @RolAdminId INT = NULL;
IF @KorunacakAdminId IS NULL
    SET @KorunacakAdminId = (SELECT MIN(Id) FROM dbo.Kullanici WHERE Rol = 3);

IF @KorunacakAdminId IS NULL
BEGIN
    RAISERROR(N'Temizlik iptal: Rol=3 (sistem yoneticisi) kaydi bulunamadi.', 16, 1);
    RETURN;
END;

PRINT N'Korunan sistem admin Kullanici Id = ' + CAST(@KorunacakAdminId AS NVARCHAR(20));

BEGIN TRY
    BEGIN TRAN;

    /* --- Acik artirma (Kursa bagimli) --- */
    IF OBJECT_ID(N'dbo.AcikArtirmaKazanan', N'U') IS NOT NULL DELETE FROM dbo.AcikArtirmaKazanan;
    IF OBJECT_ID(N'dbo.AcikArtirmaLog', N'U') IS NOT NULL DELETE FROM dbo.AcikArtirmaLog;
    IF OBJECT_ID(N'dbo.AcikArtirmaTeklif', N'U') IS NOT NULL DELETE FROM dbo.AcikArtirmaTeklif;
    IF OBJECT_ID(N'dbo.AcikArtirmaKatilim', N'U') IS NOT NULL DELETE FROM dbo.AcikArtirmaKatilim;
    IF OBJECT_ID(N'dbo.AcikArtirma', N'U') IS NOT NULL DELETE FROM dbo.AcikArtirma;

    /* --- Sertifika / OgrenciKurs / Siparis / Sepet (tum kullanicilar) --- */
    IF OBJECT_ID(N'dbo.Sertifika', N'U') IS NOT NULL DELETE FROM dbo.Sertifika;
    IF OBJECT_ID(N'dbo.OgrenciKurs', N'U') IS NOT NULL DELETE FROM dbo.OgrenciKurs;

    IF OBJECT_ID(N'dbo.SiparisKalem', N'U') IS NOT NULL DELETE FROM dbo.SiparisKalem;
    IF OBJECT_ID(N'dbo.Siparis', N'U') IS NOT NULL DELETE FROM dbo.Siparis;

    IF OBJECT_ID(N'dbo.SepetKalem', N'U') IS NOT NULL DELETE FROM dbo.SepetKalem;
    IF OBJECT_ID(N'dbo.Sepet', N'U') IS NOT NULL DELETE FROM dbo.Sepet;

    /* --- Kurs bagli: alt tablolar --- */
    IF OBJECT_ID(N'dbo.KursDegerlendirme', N'U') IS NOT NULL DELETE FROM dbo.KursDegerlendirme;
    IF OBJECT_ID(N'dbo.KursFavori', N'U') IS NOT NULL DELETE FROM dbo.KursFavori;
    IF OBJECT_ID(N'dbo.KursGorsel', N'U') IS NOT NULL DELETE FROM dbo.KursGorsel;
    IF OBJECT_ID(N'dbo.KursKategori', N'U') IS NOT NULL DELETE FROM dbo.KursKategori;
    IF OBJECT_ID(N'dbo.KursMufredatSoru', N'U') IS NOT NULL DELETE FROM dbo.KursMufredatSoru;
    IF OBJECT_ID(N'dbo.KursMufredatYorum', N'U') IS NOT NULL DELETE FROM dbo.KursMufredatYorum;
    IF OBJECT_ID(N'dbo.KursMufredat', N'U') IS NOT NULL DELETE FROM dbo.KursMufredat;
    IF OBJECT_ID(N'dbo.KursOgrenciYorum', N'U') IS NOT NULL DELETE FROM dbo.KursOgrenciYorum;
    IF OBJECT_ID(N'dbo.KurumOgrenciYorum', N'U') IS NOT NULL DELETE FROM dbo.KurumOgrenciYorum;
    IF OBJECT_ID(N'dbo.KursSoru', N'U') IS NOT NULL DELETE FROM dbo.KursSoru;
    IF OBJECT_ID(N'dbo.KursOgrenciMesaj', N'U') IS NOT NULL DELETE FROM dbo.KursOgrenciMesaj;

    IF OBJECT_ID(N'dbo.KursYayinOnayi', N'U') IS NOT NULL DELETE FROM dbo.KursYayinOnayi;
    IF OBJECT_ID(N'dbo.Kurs', N'U') IS NOT NULL DELETE FROM dbo.Kurs;

    IF OBJECT_ID(N'dbo.KurumUrun', N'U') IS NOT NULL DELETE FROM dbo.KurumUrun;

    /* --- Yonetim / destek / geri bildirim --- */
    IF OBJECT_ID(N'dbo.GeriBildirimTalep', N'U') IS NOT NULL DELETE FROM dbo.GeriBildirimTalep;
    IF OBJECT_ID(N'dbo.DestekTalep', N'U') IS NOT NULL DELETE FROM dbo.DestekTalep;
    IF OBJECT_ID(N'dbo.KurumDenetimNotu', N'U') IS NOT NULL DELETE FROM dbo.KurumDenetimNotu;
    IF OBJECT_ID(N'dbo.KurumBasvuruDogrulama', N'U') IS NOT NULL DELETE FROM dbo.KurumBasvuruDogrulama;

    IF OBJECT_ID(N'dbo.PersonelYetki', N'U') IS NOT NULL DELETE FROM dbo.PersonelYetki;

    IF OBJECT_ID(N'dbo.KullaniciRol', N'U') IS NOT NULL
        UPDATE dbo.KullaniciRol SET AtayanKullaniciId = NULL WHERE AtayanKullaniciId IS NOT NULL;

    /* Personel hiyerarsisi: silmeden once tum UstKullaniciId bagini kaldir */
    UPDATE dbo.Kullanici SET UstKullaniciId = NULL WHERE UstKullaniciId IS NOT NULL;

    /* Kullanici: once Rol=2 (personel), sonra fazla admin, korunan admin disinda */
    DELETE FROM dbo.Kullanici WHERE Rol = 2;
    DELETE FROM dbo.Kullanici WHERE Rol = 3 AND Id <> @KorunacakAdminId;

    /* Korunan yonetici: RBAC (en azindan admin rolu) */
    IF OBJECT_ID(N'dbo.KullaniciRol', N'U') IS NOT NULL
       AND OBJECT_ID(N'dbo.Rol', N'U') IS NOT NULL
    BEGIN
        SET @RolAdminId = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
        IF @RolAdminId IS NOT NULL
            AND NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId = @KorunacakAdminId AND RolId = @RolAdminId)
        INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId)
        VALUES (@KorunacakAdminId, @RolAdminId, 1, @KorunacakAdminId);
    END

    COMMIT TRAN;
    PRINT N'Basarili: test verileri temizlendi, ogrenci/kurum/korunan admin ve kategori/arama yapisı korundu.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRAN;
    THROW;
END CATCH;
GO
