using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.Mvc;
using kursolog.Attributes;
using kursolog.Helpers;

namespace kursolog.Controllers
{
    public class PersonelController : Controller
    {
        private static string ConnStr
        {
            get
            {
                return Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
                    ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;
            }
        }

        private static bool KurumSlugKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'Slug')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool KursSlugKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'Slug')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        [HttpGet]
        public ActionResult Giris()
        {
            if (Session["UserId"] != null && IsPersonel()) return RedirectToAction("Index");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Giris(string email, string sifre)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(sifre))
            {
                TempData["PersonelHata"] = "E-posta ve şifre girin.";
                return View();
            }

            int kullaniciId;
            string ad;
            string soyad;
            int rol;
            string sifreHash;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT Id, Ad, Soyad, Rol, SifreHash FROM dbo.Kullanici WHERE Email=@p AND Rol IN (2,3) AND Aktif=1", conn))
                {
                    cmd.Parameters.AddWithValue("@p", email.Trim());
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["PersonelHata"] = "E-posta veya şifre hatalı.";
                            return View();
                        }

                        kullaniciId = r.GetInt32(0);
                        ad = r.GetString(1);
                        soyad = r.GetString(2);
                        rol = r.GetByte(3);
                        sifreHash = r.GetString(4);
                    }
                }

                if (!SifreHelper.Dogrula(sifre, sifreHash))
                {
                    TempData["PersonelHata"] = "E-posta veya şifre hatalı.";
                    return View();
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SonGirisTarihi = GETUTCDATE() WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.ExecuteNonQuery();
                }

                var sifreZorunlu = PersonelSifreHelper.SifreDegistirmeZorunluMu(conn, kullaniciId);
                var context = PersonelRbacService.GetContext(kullaniciId, rol);
                Session["UserId"] = kullaniciId;
                Session["UserAd"] = ad;
                Session["UserSoyad"] = soyad;
                Session["UserRol"] = rol;
                Session["PersonelYetkiler"] = context.YetkiKodlari.ToArray();
                Session["PersonelRolKodlari"] = context.RolKodlari.ToArray();
                Session["PersonelRolAdlari"] = context.RolAdlari.ToArray();
                Session["PersonelModulKodlari"] = context.ModulKodlari.ToArray();
                PersonelSifreHelper.OturumaYansit(Session, sifreZorunlu);
                if (sifreZorunlu)
                    return RedirectToAction("SifreDegistir");
                return RedirectToAction("Index");
            }
        }

        [AuthorizePersonel]
        [HttpGet]
        public ActionResult SifreDegistir()
        {
            SetYetkiViewBags("Sifre ve guvenlik", PersonelSifreHelper.OturumdaZorunluMu(Session)
                ? "Guvenliginiz icin atanan veya sifirlanan sifreyi degistirmeniz gerekiyor."
                : "Hesap sifrenizi buradan guncelleyebilirsiniz.");
            ViewBag.SifreDegistirmeZorunlu = PersonelSifreHelper.OturumdaZorunluMu(Session);
            return View();
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SifreDegistir(string mevcutSifre, string yeniSifre, string yeniSifreTekrar)
        {
            var kullaniciId = (int)Session["UserId"];
            if (string.IsNullOrWhiteSpace(mevcutSifre) || string.IsNullOrWhiteSpace(yeniSifre))
            {
                TempData["PersonelSifreMesaj"] = "Mevcut ve yeni sifre alanlarini doldurun.";
                return RedirectToAction("SifreDegistir");
            }
            if (yeniSifre.Length < 6)
            {
                TempData["PersonelSifreMesaj"] = "Yeni sifre en az 6 karakter olmalidir.";
                return RedirectToAction("SifreDegistir");
            }
            if (!string.Equals(yeniSifre, yeniSifreTekrar, StringComparison.Ordinal))
            {
                TempData["PersonelSifreMesaj"] = "Yeni sifre tekrari eslesmiyor.";
                return RedirectToAction("SifreDegistir");
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string hash;
                using (var cmd = new SqlCommand("SELECT SifreHash FROM dbo.Kullanici WHERE Id=@id AND Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    hash = cmd.ExecuteScalar() as string;
                }
                if (!SifreHelper.Dogrula(mevcutSifre, hash))
                {
                    TempData["PersonelSifreMesaj"] = "Mevcut sifre hatali.";
                    return RedirectToAction("SifreDegistir");
                }
                if (SifreHelper.Dogrula(yeniSifre, hash))
                {
                    TempData["PersonelSifreMesaj"] = "Yeni sifre mevcut sifre ile ayni olamaz.";
                    return RedirectToAction("SifreDegistir");
                }
                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SifreHash=@h WHERE Id=@id AND Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@h", SifreHelper.Hashle(yeniSifre));
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.ExecuteNonQuery();
                }
                PersonelSifreHelper.ZorunluluguKaldir(conn, kullaniciId);
            }

            PersonelSifreHelper.OturumaYansit(Session, false);
            TempData["PersonelMesaj"] = "Sifreniz guncellendi.";
            return RedirectToAction("Index");
        }

        [AuthorizePersonel]
        public ActionResult Yetkisiz(string returnUrl)
        {
            SetYetkiViewBags("Yetkisiz Erişim");
            ViewBag.ReturnUrl = string.IsNullOrWhiteSpace(returnUrl) ? Url.Action("Index", "Personel") : returnUrl;
            return View();
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.Dashboard)]
        public ActionResult Index()
        {
            SetYetkiViewBags("Operasyon Dashboard", "Özet KPIlar ve günlük operasyon aksını tek bakışta takip edin.");
            return View(BuildDashboardModel());
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumBasvuruOnay)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBasvuruOnayla(int id, string aciklama)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string email = null;
                string sifreHash = null;
                string ad = null;

                using (var cmd = new SqlCommand("SELECT Email, SifreHash, Ad FROM dbo.Kurum WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["PersonelMesaj"] = "Kurum kaydı bulunamadı.";
                            return RedirectToAction("Index");
                        }

                        email = r.GetString(0);
                        sifreHash = r.IsDBNull(1) ? null : r.GetString(1);
                        ad = r.GetString(2);
                    }
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kurum SET OnayDurumu=1, GuncellemeTarihi=GETUTCDATE() WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }

                if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(sifreHash))
                {
                    var kurumAd = (ad ?? "Kurum").Trim();
                    if (kurumAd.Length > 100) kurumAd = kurumAd.Substring(0, 100);

                    using (var cmd = new SqlCommand(@"IF NOT EXISTS (SELECT 1 FROM dbo.Kullanici WHERE Email=@email)
INSERT INTO dbo.Kullanici (Ad, Soyad, Email, SifreHash, Rol, KurumId, Aktif, KayitTarihi)
VALUES (@ad, @soyad, @email, @sifreHash, 1, @kurumId, 1, GETUTCDATE())", conn))
                    {
                        cmd.Parameters.AddWithValue("@ad", "Kurum");
                        cmd.Parameters.AddWithValue("@soyad", kurumAd);
                        cmd.Parameters.AddWithValue("@email", email.Trim());
                        cmd.Parameters.AddWithValue("@sifreHash", sifreHash);
                        cmd.Parameters.AddWithValue("@kurumId", id);
                        cmd.ExecuteNonQuery();
                    }
                }

                AddKurumNot(conn, id, BuildKurumAksiyonNotu("Başvuru onaylandı", aciklama));
            }

            TempData["PersonelMesaj"] = "Kurum başvurusu onaylandı.";
            return RedirectToAction("Index");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumBasvuruOnay)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBasvuruReddet(int id, string aciklama)
        {
            var redSebebi = string.IsNullOrWhiteSpace(aciklama) ? "Başvuru kriterleri karşılanmadığı için reddedildi." : aciklama.Trim();

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("UPDATE dbo.Kurum SET OnayDurumu=2, GuncellemeTarihi=GETUTCDATE() WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }

                AddKurumNot(conn, id, BuildKurumAksiyonNotu("Başvuru reddedildi", redSebebi));
            }

            TempData["PersonelMesaj"] = "Kurum başvurusu reddedildi.";
            return RedirectToAction("Index");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimi)]
        public ActionResult Kurumlar(string q, int? durum, string sehir, string email, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Kurum Yönetimi", "Başvuruları listeleyin, filtreleyin ve kurumsal kayıtları yönetin.");

            var model = new KurumListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Durum = durum;
            model.Sehir = (sehir ?? string.Empty).Trim();
            model.Email = (email ?? string.Empty).Trim();
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "basvuru_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            model.Kurumlar = GetKurumBasvurulari();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                model.Kurumlar = model.Kurumlar.Where(x =>
                    (x.Ad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.VergiNo ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Email ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Durum.HasValue)
            {
                model.Kurumlar = model.Kurumlar.Where(x => x.OnayDurumu == model.Durum.Value).ToList();
            }

            if (!string.IsNullOrWhiteSpace(model.Sehir))
            {
                model.Kurumlar = model.Kurumlar.Where(x => (x.Sehir ?? string.Empty).IndexOf(model.Sehir, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (!string.IsNullOrWhiteSpace(model.Email))
            {
                model.Kurumlar = model.Kurumlar.Where(x => (x.Email ?? string.Empty).IndexOf(model.Email, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            model.ToplamKurum = model.Kurumlar.Count;
            model.OnayliKurum = model.Kurumlar.Count(x => x.OnayDurumu == 1);
            model.BekleyenKurum = model.Kurumlar.Count(x => x.OnayDurumu == 0);
            model.EngelliKurum = model.Kurumlar.Count(x => !x.HesapAktif);

            List<KurumBasvuruModel> siralanmis;
            switch (model.Siralama)
            {
                case "ad":
                    siralanmis = model.Kurumlar.OrderBy(x => x.Ad).ToList();
                    break;
                case "durum":
                    siralanmis = model.Kurumlar.OrderBy(x => x.OnayDurumu).ThenBy(x => x.Ad).ToList();
                    break;
                case "basvuru_asc":
                    siralanmis = model.Kurumlar.OrderBy(x => x.BasvuruTarihi).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = model.Kurumlar.OrderByDescending(x => x.BasvuruTarihi).ThenBy(x => x.Ad).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Kurumlar", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Kurumlar = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Kurumlar", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimi)]
        public ActionResult KurumDetay(int id)
        {
            SetYetkiViewBags("Kurum Detayı", "Kurum profili, kurslar ve ürün izinleri.");

            var model = new KurumDetayViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var slugHazir = KurumSlugKolonuVarMi(conn);
                var sql = @"SELECT k.Id, k.Ad, k.VergiNo, k.Email, k.Telefon, k.Adres, k.Aciklama, k.OnayDurumu, k.BasvuruTarihi" +
                    (slugHazir ? ", ISNULL(k.Slug, N'')" : ", CAST(N'' AS NVARCHAR(80))") + @",
ISNULL((SELECT TOP 1 CAST(u.Aktif AS INT) FROM dbo.Kullanici u WHERE u.KurumId = k.Id AND u.Rol = 1 ORDER BY u.Id DESC), 1) AS HesapAktif,
ISNULL((SELECT COUNT(1) FROM dbo.Kurs kk WHERE kk.KurumId = k.Id), 0) AS KursSayisi
FROM dbo.Kurum k
WHERE k.Id=@id";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();

                        model.Kurum = new KurumBasvuruModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            VergiNo = r.IsDBNull(2) ? null : r.GetString(2),
                            Email = r.GetString(3),
                            Telefon = r.IsDBNull(4) ? null : r.GetString(4),
                            Adres = r.IsDBNull(5) ? null : r.GetString(5),
                            Aciklama = r.IsDBNull(6) ? null : r.GetString(6),
                            OnayDurumu = r.GetByte(7),
                            BasvuruTarihi = r.GetDateTime(8),
                            Slug = r.IsDBNull(9) ? null : r.GetString(9),
                            HesapAktif = Convert.ToInt32(r.GetValue(10)) == 1,
                            KursSayisi = Convert.ToInt32(r.GetValue(11)),
                            Sehir = ExtractSehir(r.IsDBNull(5) ? null : r.GetString(5))
                        };
                    }
                }

                ViewBag.PersonelBreadcrumb = new List<PersonelBreadcrumbItem>
                {
                    new PersonelBreadcrumbItem { Text = "Dashboard", Url = Url.Action("Index", "Personel") },
                    new PersonelBreadcrumbItem { Text = "Kurumlar", Url = Url.Action("Kurumlar", "Personel") },
                    new PersonelBreadcrumbItem { Text = model.Kurum.Ad, Url = null }
                };

                model.HesapAktif = model.Kurum.HesapAktif;

                if (UrunTablosuVarMi(conn) && KurumUrunYetkiTablosuVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"
SELECT u.Id, u.Ad, ISNULL(k.Ad, N'Kategori'), ISNULL(u.VarsayilanFiyat, 0), u.Online, u.Aktif,
       CASE WHEN ky.Id IS NULL THEN CAST(0 AS BIT) ELSE CAST(ISNULL(ky.Aktif, 0) AS BIT) END AS KurumaAcik
FROM dbo.Urun u
LEFT JOIN dbo.Kategori k ON k.Id = u.KategoriId
LEFT JOIN dbo.KurumUrunYetki ky ON ky.UrunId = u.Id AND ky.KurumId = @kurumId
ORDER BY u.Ad", conn))
                    {
                        cmd.Parameters.AddWithValue("@kurumId", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                model.UrunIzinleri.Add(new KurumUrunYetkiSatiriModel
                                {
                                    UrunId = r.GetInt32(0),
                                    UrunAd = r.GetString(1),
                                    KategoriAd = r.GetString(2),
                                    VarsayilanFiyat = r.GetDecimal(3),
                                    Online = r.GetBoolean(4),
                                    Aktif = r.GetBoolean(5),
                                    KurumaAcik = r.GetBoolean(6)
                                });
                            }
                        }
                    }
                }

                var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                var kursSql = @"SELECT TOP 20 k.Id, k.Ad, k.Fiyat, k.Aktif, k.OlusturmaTarihi, ku.Id, ku.Ad, " + kursSlugSel + @", k.KisaAciklama, k.Online,
son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi,
ISNULL(p.Ad + ' ' + p.Soyad, '-') AS IslemYapanAd
FROM dbo.Kurs k
INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi, ko.IslemYapanKullaniciId
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
LEFT JOIN dbo.Kullanici p ON p.Id = son.IslemYapanKullaniciId
WHERE k.KurumId = @id
ORDER BY k.OlusturmaTarihi DESC";
                using (var cmd = new SqlCommand(kursSql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Kurslar.Add(new KursYonetimModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                Fiyat = r.GetDecimal(2),
                                Aktif = !r.IsDBNull(3) && r.GetBoolean(3),
                                OlusturmaTarihi = r.GetDateTime(4),
                                KurumId = r.GetInt32(5),
                                KurumAd = r.GetString(6),
                                KursSlug = r.IsDBNull(7) ? null : r.GetString(7),
                                KisaAciklama = r.IsDBNull(8) ? null : r.GetString(8),
                                Online = !r.IsDBNull(9) && r.GetBoolean(9),
                                SonOnayDurumu = r.IsDBNull(10) ? (byte?)null : r.GetByte(10),
                                SonOnayNotu = r.IsDBNull(11) ? null : r.GetString(11),
                                TalepTarihi = r.IsDBNull(12) ? (DateTime?)null : r.GetDateTime(12),
                                IslemTarihi = r.IsDBNull(13) ? (DateTime?)null : r.GetDateTime(13),
                                SonIslemYapanAd = r.IsDBNull(14) ? null : r.GetString(14)
                            });
                        }
                    }
                }

                if (IlanTablosuVarMi(conn))
                {
                    model.IlanOzetHazir = true;
                    var silindi = IlanSilindiMiKolonuVarMi(conn);
                    var taslak = IlanTaslakMiKolonuVarMi(conn);
                    var aktifExpr = "SUM(CASE WHEN ISNULL(i.Aktif,0)=1";
                    if (silindi) aktifExpr += " AND ISNULL(i.SilindiMi,0)=0";
                    if (taslak) aktifExpr += " AND ISNULL(i.TaslakMi,0)=0";
                    aktifExpr += " THEN 1 ELSE 0 END)";
                    var taslakExpr = taslak ? "SUM(CASE WHEN ISNULL(i.TaslakMi,0)=1 THEN 1 ELSE 0 END)" : "CAST(0 AS INT)";
                    var silindiExpr = silindi ? "SUM(CASE WHEN ISNULL(i.SilindiMi,0)=1 THEN 1 ELSE 0 END)" : "CAST(0 AS INT)";
                    // Hiç ilan yokken SUM(...) NULL döner; COUNT(1) 0 kalır.
                    var ozetSql = "SELECT COUNT(1), ISNULL(" + aktifExpr + ", 0), ISNULL(" + taslakExpr + ", 0), ISNULL(" + silindiExpr + ", 0) FROM dbo.Ilan i WHERE i.KurumId=@kid";
                    using (var cmd = new SqlCommand(ozetSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@kid", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                model.IlanToplam = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
                                model.IlanAktif = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                                model.IlanTaslak = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
                                model.IlanSilindi = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
                            }
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT n.Id, n.NotMetni, n.OlusturmaTarihi, ISNULL(k.Ad + ' ' + k.Soyad, '-') 
FROM dbo.KurumDenetimNotu n
INNER JOIN dbo.Kullanici k ON k.Id = n.YazanKullaniciId
WHERE n.KurumId=@id
ORDER BY n.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Notlar.Add(new KurumNotModel
                            {
                                Id = r.GetInt32(0),
                                NotMetni = r.GetString(1),
                                OlusturmaTarihi = r.GetDateTime(2),
                                YazanAd = r.GetString(3)
                            });
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT TOP 20
N'Kurum Notu' AS Baslik,
n.NotMetni AS Detay,
n.OlusturmaTarihi AS IslemTarihi,
ISNULL(k.Ad + ' ' + k.Soyad, '-') AS IslemYapanAd
FROM dbo.KurumDenetimNotu n
INNER JOIN dbo.Kullanici k ON k.Id = n.YazanKullaniciId
WHERE n.KurumId = @id
ORDER BY n.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Gecmis.Add(new KurumGecmisModel
                            {
                                Baslik = r.GetString(0),
                                Detay = r.GetString(1),
                                IslemTarihi = r.GetDateTime(2),
                                IslemYapanAd = r.GetString(3)
                            });
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT TOP 20
N'Kurs Yayın Akışı' AS Baslik,
k.Ad + N' / ' + ISNULL(ko.Aciklama, N'İşlem notu yok') AS Detay,
ISNULL(ko.IslemTarihi, ko.TalepTarihi) AS IslemTarihi,
ISNULL(p.Ad + ' ' + p.Soyad, N'Sistem') AS IslemYapanAd
FROM dbo.KursYayinOnayi ko
INNER JOIN dbo.Kurs k ON k.Id = ko.KursId
LEFT JOIN dbo.Kullanici p ON p.Id = ko.IslemYapanKullaniciId
WHERE k.KurumId = @id
ORDER BY ISNULL(ko.IslemTarihi, ko.TalepTarihi) DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Gecmis.Add(new KurumGecmisModel
                            {
                                Baslik = r.GetString(0),
                                Detay = r.GetString(1),
                                IslemTarihi = r.GetDateTime(2),
                                IslemYapanAd = r.GetString(3)
                            });
                        }
                    }
                }

                if (KurumBakiyeHelper.TabloVarMi(conn))
                {
                    model.BakiyeTablosuHazir = true;
                    model.Bakiye = KurumBakiyeHelper.GetBakiye(conn, id);
                    model.MinBakiyeLimit = KurumBakiyeHelper.MinBakiyeLimit;
                    model.BakiyeHareketleri = KurumBakiyeHelper.GetHareketler(conn, id, 15);
                }
            }

            model.Gecmis = model.Gecmis.OrderByDescending(x => x.IslemTarihi).Take(20).ToList();

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBakiyeManuel(int kurumId, decimal tutar, string aciklama)
        {
            if (tutar == 0m)
            {
                TempData["PersonelMesaj"] = "Tutar sifir olamaz.";
                return RedirectToAction("KurumDetay", new { id = kurumId });
            }

            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBakiyeHelper.TabloVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Bakiye modulu aktif degil. 039_Kurum_Bakiye.sql calistirin.";
                    return RedirectToAction("KurumDetay", new { id = kurumId });
                }

                var sonuc = KurumBakiyeHelper.UygulaHareket(conn, null, kurumId, tutar,
                    KurumBakiyeHareketTipi.ManuelDuzeltme, "Personel", personelId,
                    string.IsNullOrWhiteSpace(aciklama) ? "Personel manuel bakiye duzeltmesi" : aciklama.Trim(),
                    personelId);
                TempData["PersonelMesaj"] = sonuc.Basarili
                    ? "Bakiye guncellendi. Yeni bakiye: " + sonuc.YeniBakiye.ToString("0.##") + " TL"
                    : (sonuc.Mesaj ?? "Islem basarisiz.");
            }

            return RedirectToAction("KurumDetay", new { id = kurumId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYonet)]
        [HttpGet]
        public ActionResult KurumBekleyenBakiye()
        {
            ViewBag.Title = "Bekleyen bakiye talepleri";
            var list = new List<KurumBekleyenBakiyePersonelSatir>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBakiyeHelper.BekleyenTabloVarMi(conn)) return View(list);
                using (var cmd = new SqlCommand(@"
SELECT b.Id, b.KurumId, k.Ad, b.SiparisId, b.Tutar, b.OlusturmaTarihi, b.SerbestKalmaTarihi, b.Durum, b.IadeTalepAciklama
FROM dbo.KurumBekleyenBakiye b
INNER JOIN dbo.Kurum k ON k.Id = b.KurumId
WHERE b.Durum IN (0, 2)
ORDER BY CASE WHEN b.Durum = 2 THEN 0 ELSE 1 END, b.OlusturmaTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumBekleyenBakiyePersonelSatir
                        {
                            Id = r.GetInt32(0),
                            KurumId = r.GetInt32(1),
                            KurumAd = r.GetString(2),
                            SiparisId = r.IsDBNull(3) ? (int?)null : r.GetInt32(3),
                            Tutar = r.GetDecimal(4),
                            OlusturmaTarihi = r.GetDateTime(5),
                            SerbestKalmaTarihi = r.GetDateTime(6),
                            Durum = r.GetByte(7),
                            IadeTalepAciklama = r.IsDBNull(8) ? null : r.GetString(8)
                        });
                    }
                }
            }
            return View(list);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBekleyenBakiyeIslem(int bekleyenId, string onayla, string not)
        {
            var personelId = (int)Session["UserId"];
            var onay = string.Equals(onayla, "true", StringComparison.OrdinalIgnoreCase);
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string mesaj;
                KurumBakiyeHelper.PersonelIadeIsle(conn, bekleyenId, onay, not, personelId, out mesaj);
                TempData["PersonelMesaj"] = mesaj;
            }
            return RedirectToAction("KurumBekleyenBakiye");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumGuncelle(int id, string ad, string vergiNo, string email, string telefon, string adres, string aciklama, byte onayDurumu)
        {
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(email))
            {
                TempData["PersonelMesaj"] = "Kurum adı ve e-posta zorunludur.";
                return RedirectToAction("KurumDetay", new { id = id });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"UPDATE dbo.Kurum
SET Ad=@ad, VergiNo=@vergiNo, Email=@email, Telefon=@telefon, Adres=@adres, Aciklama=@aciklama, OnayDurumu=@durum, GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@vergiNo", string.IsNullOrWhiteSpace(vergiNo) ? (object)DBNull.Value : vergiNo.Trim());
                    cmd.Parameters.AddWithValue("@email", email.Trim());
                    cmd.Parameters.AddWithValue("@telefon", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon.Trim());
                    cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    cmd.Parameters.AddWithValue("@durum", onayDurumu);
                    cmd.ExecuteNonQuery();
                }

                AddKurumNot(conn, id, "Kurum bilgileri güncellendi.");
            }

            TempData["PersonelMesaj"] = "Kurum bilgileri güncellendi.";
            return RedirectToAction("KurumDetay", new { id = id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumNotEkle(int kurumId, string notMetni)
        {
            if (string.IsNullOrWhiteSpace(notMetni))
            {
                TempData["PersonelMesaj"] = "Not metni boş bırakılamaz.";
                return RedirectToAction("KurumDetay", new { id = kurumId });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                AddKurumNot(conn, kurumId, notMetni.Trim());
            }

            TempData["PersonelMesaj"] = "Kurum notu eklendi.";
            return RedirectToAction("KurumDetay", new { id = kurumId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumYonetimiYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumErisimGuncelle(int kurumId, bool aktif, string notMetni)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET Aktif=@aktif WHERE KurumId=@kurumId AND Rol=1", conn))
                {
                    cmd.Parameters.AddWithValue("@aktif", aktif);
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.ExecuteNonQuery();
                }

                var mesaj = aktif ? "Kurum hesabı tekrar aktif edildi." : "Kurum hesabı güvenli şekilde pasife alındı.";
                AddKurumNot(conn, kurumId, BuildKurumAksiyonNotu(mesaj, notMetni));
            }

            TempData["PersonelMesaj"] = aktif ? "Kurum erişimi açıldı." : "Kurum erişimi pasife alındı.";
            return RedirectToAction("KurumDetay", new { id = kurumId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KursOnaylariGoruntule)]
        public ActionResult KursOnaylari(byte? durum, string q, string baslangic, string bitis, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Kurs Onay Kuyruğu", "Yayın taleplerini arayın, tarihe göre daraltın ve durum kırılımlarını takip edin.");

            var model = new KursOnayListViewModel();
            model.Durum = durum;
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Baslangic = baslangic;
            model.Bitis = bitis;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "talep_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);

            var kaynak = GetKursOnaylariInternal();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                kaynak = kaynak.Where(x =>
                    (x.KursAd ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KurumAd ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KurumEmail ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KursOzeti ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            DateTime tarih;
            DateTime? baslangicTarihi = null;
            DateTime? bitisSonrasi = null;
            if (DateTime.TryParse(model.Baslangic, out tarih)) baslangicTarihi = tarih.Date;
            if (DateTime.TryParse(model.Bitis, out tarih)) bitisSonrasi = tarih.Date.AddDays(1);
            if (baslangicTarihi.HasValue)
                kaynak = kaynak.Where(x => x.TalepTarihi >= baslangicTarihi.Value).ToList();
            if (bitisSonrasi.HasValue)
                kaynak = kaynak.Where(x => x.TalepTarihi < bitisSonrasi.Value).ToList();

            model.BekleyenSayisi = kaynak.Count(x => x.Durum == 0);
            model.OnayliSayisi = kaynak.Count(x => x.Durum == 1);
            model.ReddedilenSayisi = kaynak.Count(x => x.Durum == 2);

            var liste = durum.HasValue ? kaynak.Where(x => x.Durum == durum.Value).ToList() : kaynak.ToList();

            List<KursOnayModel> siralanmis;
            switch (model.Siralama)
            {
                case "talep_asc":
                    siralanmis = liste.OrderBy(x => x.TalepTarihi).ThenBy(x => x.KursAd).ToList();
                    break;
                case "kurs_ad":
                    siralanmis = liste.OrderBy(x => x.KursAd).ThenByDescending(x => x.TalepTarihi).ToList();
                    break;
                case "kurum_ad":
                    siralanmis = liste.OrderBy(x => x.KurumAd).ThenByDescending(x => x.TalepTarihi).ToList();
                    break;
                default:
                    siralanmis = liste.OrderByDescending(x => x.TalepTarihi).ThenBy(x => x.KursAd).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "KursOnaylari", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Kayitlar = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "KursOnaylari", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KursYayinOnay)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KursYayinOnayla(int id, string aciklama)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                int kursId;
                using (var cmd = new SqlCommand("SELECT KursId FROM dbo.KursYayinOnayi WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    var kursObj = cmd.ExecuteScalar();
                    if (kursObj == null)
                    {
                        TempData["PersonelMesaj"] = "Kurs yayın kaydı bulunamadı.";
                        return RedirectToAction("KursOnaylari");
                    }

                    kursId = Convert.ToInt32(kursObj);
                }

                using (var cmd = new SqlCommand(@"UPDATE dbo.KursYayinOnayi
SET Durum=1, Aciklama=@aciklama, IslemTarihi=GETUTCDATE(), IslemYapanKullaniciId=@uid
WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@uid", (int)Session["UserId"]);
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kurs SET Aktif=1, GuncellemeTarihi=GETUTCDATE() WHERE Id=@kursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Kurs yayın onayı verildi.";
            return RedirectToAction("KursOnaylari");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KursYayinRed)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KursYayinReddet(int id, string aciklama)
        {
            if (string.IsNullOrWhiteSpace(aciklama))
            {
                TempData["PersonelMesaj"] = "Red nedeni zorunludur.";
                return RedirectToAction("KursOnaylari");
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                int kursId;
                using (var cmd = new SqlCommand("SELECT KursId FROM dbo.KursYayinOnayi WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    var kursObj = cmd.ExecuteScalar();
                    if (kursObj == null)
                    {
                        TempData["PersonelMesaj"] = "Kurs yayın kaydı bulunamadı.";
                        return RedirectToAction("KursOnaylari");
                    }

                    kursId = Convert.ToInt32(kursObj);
                }

                using (var cmd = new SqlCommand(@"UPDATE dbo.KursYayinOnayi
SET Durum=2, Aciklama=@aciklama, IslemTarihi=GETUTCDATE(), IslemYapanKullaniciId=@uid
WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@uid", (int)Session["UserId"]);
                    cmd.Parameters.AddWithValue("@aciklama", aciklama.Trim());
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kurs SET Aktif=0, GuncellemeTarihi=GETUTCDATE() WHERE Id=@kursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Kurs yayın talebi reddedildi.";
            return RedirectToAction("KursOnaylari");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurslarGoruntule)]
        public ActionResult Kurslar(string q, int? kurumId, bool? aktif, byte? onayDurumu, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Kurs Moderasyonu", "Kurs içeriklerini ve yayın durumlarını merkezi olarak yönetin.");

            var model = new KursYonetimListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.KurumId = kurumId;
            model.Aktif = aktif;
            model.OnayDurumu = onayDurumu;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "olusturma_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            model.KurumSecenekleri = GetKurumlarForKursFiltresi();

            var filtered = GetKursYonetimList();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    (x.Ad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KurumAd ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.KurumId.HasValue)
                filtered = filtered.Where(x => x.KurumId == model.KurumId.Value).ToList();

            if (model.Aktif.HasValue)
                filtered = filtered.Where(x => x.Aktif == model.Aktif.Value).ToList();

            if (model.OnayDurumu.HasValue)
                filtered = filtered.Where(x => x.SonOnayDurumu.HasValue && x.SonOnayDurumu.Value == model.OnayDurumu.Value).ToList();

            model.ToplamKurs = filtered.Count;
            model.AktifKurs = filtered.Count(x => x.Aktif);
            model.BekleyenKurs = filtered.Count(x => x.SonOnayDurumu.HasValue && x.SonOnayDurumu.Value == 0);

            List<KursYonetimModel> siralanmis;
            switch (model.Siralama)
            {
                case "ad":
                    siralanmis = filtered.OrderBy(x => x.Ad).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                case "kurum":
                    siralanmis = filtered.OrderBy(x => x.KurumAd).ThenBy(x => x.Ad).ToList();
                    break;
                case "fiyat_desc":
                    siralanmis = filtered.OrderByDescending(x => x.Fiyat).ThenBy(x => x.Ad).ToList();
                    break;
                case "fiyat_asc":
                    siralanmis = filtered.OrderBy(x => x.Fiyat).ThenBy(x => x.Ad).ToList();
                    break;
                case "olusturma_asc":
                    siralanmis = filtered.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Ad).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Kurslar", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Kurslar = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Kurslar", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonellerGoruntule)]
        public ActionResult Personeller(string q, string hesapTipi, bool? aktif, int? rolId, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Personel Yönetimi", "Ekip hesaplarını ve rol atamalarını güvenli şekilde yönetin.");

            var model = new PersonelListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.HesapTipi = string.IsNullOrWhiteSpace(hesapTipi) ? "all" : hesapTipi.Trim().ToLowerInvariant();
            model.Aktif = aktif;
            model.RolId = rolId;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "ad" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            model.TumRoller = GetTumRoller();

            var filtered = GetPersonellerInternal();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    (x.AdSoyad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Email ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.HesapTipi == "admin")
                filtered = filtered.Where(x => x.Rol >= 3).ToList();
            else if (model.HesapTipi == "personel")
                filtered = filtered.Where(x => x.Rol == 2).ToList();

            if (model.Aktif.HasValue)
                filtered = filtered.Where(x => x.Aktif == model.Aktif.Value).ToList();

            if (model.RolId.HasValue)
                filtered = filtered.Where(x => x.AtanmisRoller.Any(y => y.Id == model.RolId.Value)).ToList();

            model.Toplam = filtered.Count;
            model.AdminSayisi = filtered.Count(x => x.Rol >= 3 || x.AtanmisRoller.Any(y => string.Equals(y.Kod, "admin", StringComparison.OrdinalIgnoreCase)));
            model.AktifSayisi = filtered.Count(x => x.Aktif);
            model.HiyerarsiKisitli = !PersonelHiyerarsiHelper.IsTamYetkili(Session);

            List<PersonelModel> siralanmis;
            switch (model.Siralama)
            {
                case "kayit_desc":
                    siralanmis = filtered.OrderByDescending(x => x.KayitTarihi).ThenBy(x => x.Ad).ToList();
                    break;
                case "kayit_asc":
                    siralanmis = filtered.OrderBy(x => x.KayitTarihi).ThenBy(x => x.Ad).ToList();
                    break;
                case "email":
                    siralanmis = filtered.OrderBy(x => x.Email).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderBy(x => x.Ad).ThenBy(x => x.Soyad).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Personeller", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Personeller = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Personeller", sf, model.SayfaBoyutu, model.ToplamKayit);

            if (PersonelHiyerarsiHelper.IsTamYetkili(Session))
            {
                model.UstSecenekleriPersonelEkle.Add(new SelectListItem { Value = "", Text = "(Üst yok / kök)" });
                foreach (var p in filtered.OrderBy(x => x.Ad).ThenBy(x => x.Soyad))
                {
                    model.UstSecenekleriPersonelEkle.Add(new SelectListItem { Value = p.Id.ToString(), Text = p.AdSoyad });
                }
            }

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerGoruntule)]
        public ActionResult Roller(string q, bool? aktif)
        {
            SetYetkiViewBags("Rol Merkezi");

            var model = new RolListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Aktif = aktif;
            model.Roller = GetTumRoller(false);

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                model.Roller = model.Roller.Where(x =>
                    (x.Ad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Kod ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Aktif.HasValue)
            {
                model.Roller = model.Roller.Where(x => x.Aktif == model.Aktif.Value).ToList();
            }

            model.ToplamRol = model.Roller.Count;
            model.AktifRol = model.Roller.Count(x => x.Aktif);
            model.OzelRol = model.Roller.Count(x => !x.SistemSablonu);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerGoruntule)]
        public ActionResult RolDetay(int id)
        {
            SetYetkiViewBags("Rol Detayı");
            return View(BuildRolDetayModel(id));
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RolEkle(string ad, string aciklama)
        {
            if (string.IsNullOrWhiteSpace(ad))
            {
                TempData["PersonelMesaj"] = "Rol adı zorunludur.";
                return RedirectToAction("Roller");
            }

            int rolId;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var rolKod = BuildUniqueRoleCode(conn, ad);
                using (var cmd = new SqlCommand(@"INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif)
VALUES (@kod, @ad, @aciklama, 0, 1);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn))
                {
                    cmd.Parameters.AddWithValue("@kod", rolKod);
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    rolId = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }

            TempData["PersonelMesaj"] = "Yeni rol oluşturuldu.";
            RefreshCurrentPersonelSession();
            return RedirectToAction("RolDetay", new { id = rolId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RolGuncelle(int id, string ad, string aciklama)
        {
            if (string.IsNullOrWhiteSpace(ad))
            {
                TempData["PersonelMesaj"] = "Rol adı zorunludur.";
                return RedirectToAction("RolDetay", new { id = id });
            }

            var aktifDeger = FormBoolDegeriAl("aktif", true);

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string rolKod = null;
                using (var kodCmd = new SqlCommand("SELECT Kod FROM dbo.Rol WHERE Id=@id", conn))
                {
                    kodCmd.Parameters.AddWithValue("@id", id);
                    rolKod = kodCmd.ExecuteScalar() as string;
                }
                if (string.Equals(rolKod, "admin", StringComparison.OrdinalIgnoreCase))
                    aktifDeger = true;

                using (var cmd = new SqlCommand(@"UPDATE dbo.Rol
SET Ad=@ad, Aciklama=@aciklama, Aktif=@aktif
WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    cmd.Parameters.AddWithValue("@aktif", aktifDeger);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Rol bilgileri güncellendi.";
            RefreshCurrentPersonelSession();
            return RedirectToAction("RolDetay", new { id = id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RolDurumGuncelle(int id, bool aktif)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string rolKod = null;
                using (var kodCmd = new SqlCommand("SELECT Kod FROM dbo.Rol WHERE Id=@id", conn))
                {
                    kodCmd.Parameters.AddWithValue("@id", id);
                    rolKod = kodCmd.ExecuteScalar() as string;
                }
                if (string.Equals(rolKod, "admin", StringComparison.OrdinalIgnoreCase) && !aktif)
                {
                    TempData["PersonelMesaj"] = "Sistem admin rolü pasife alınamaz.";
                    return RedirectToAction("RolDetay", new { id = id });
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Rol SET Aktif=@aktif WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@aktif", aktif);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = aktif ? "Rol aktifleştirildi." : "Rol pasife alındı.";
            RefreshCurrentPersonelSession();
            return RedirectToAction("RolDetay", new { id = id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RolSil(int id)
        {
            string rolAd;
            int kaldirilanAtama;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                string engelMesaji;
                bool rolBulunamadi;
                if (TryGetRolSilmeEngeli(conn, id, out engelMesaji, out rolBulunamadi))
                {
                    TempData["PersonelMesaj"] = engelMesaji;
                    return RedirectToAction(rolBulunamadi ? "Roller" : "RolDetay", new { id = id });
                }

                rolAd = GetRolAd(conn, id);

                using (var cmd = new SqlCommand("DELETE FROM dbo.KullaniciRol WHERE RolId=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    kaldirilanAtama = cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand("DELETE FROM dbo.Rol WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    if (cmd.ExecuteNonQuery() == 0)
                    {
                        TempData["PersonelMesaj"] = "Rol bulunamadı.";
                        return RedirectToAction("Roller");
                    }
                }
            }

            RefreshCurrentPersonelSession();
            TempData["PersonelMesaj"] = string.Format(
                "\"{0}\" rolü kalıcı olarak silindi. {1} personel ataması kaldırıldı.",
                rolAd ?? "Rol",
                kaldirilanAtama);
            return RedirectToAction("Roller");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.RollerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RolYetkiGuncelle(int id, string[] yetkiKodlari)
        {
            yetkiKodlari = (yetkiKodlari ?? new string[0])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                string rolKod = null;
                using (var kodCmd = new SqlCommand("SELECT Kod FROM dbo.Rol WHERE Id=@id", conn))
                {
                    kodCmd.Parameters.AddWithValue("@id", id);
                    rolKod = kodCmd.ExecuteScalar() as string;
                }
                if (string.Equals(rolKod, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["PersonelMesaj"] = "Sistem admin rolünün izin matrisi bu ekrandan değiştirilemez.";
                    return RedirectToAction("RolDetay", new { id = id });
                }

                using (var deleteCmd = new SqlCommand("DELETE FROM dbo.RolYetki WHERE RolId=@id", conn))
                {
                    deleteCmd.Parameters.AddWithValue("@id", id);
                    deleteCmd.ExecuteNonQuery();
                }

                foreach (var yetkiKodu in yetkiKodlari)
                {
                    using (var insertCmd = new SqlCommand("INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@id, @yetki)", conn))
                    {
                        insertCmd.Parameters.AddWithValue("@id", id);
                        insertCmd.Parameters.AddWithValue("@yetki", yetkiKodu);
                        insertCmd.ExecuteNonQuery();
                    }
                }
            }

            TempData["PersonelMesaj"] = "Rol izin matrisi güncellendi.";
            RefreshCurrentPersonelSession();
            return RedirectToAction("RolDetay", new { id = id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonellerGoruntule)]
        public ActionResult PersonelDetay(int id)
        {
            SetYetkiViewBags("Personel Detayı");

            var model = new PersonelDetayViewModel();
            model.TumRoller = GetTumRoller();

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand(@"SELECT k.Id, k.Ad, k.Soyad, k.Email, k.Rol, k.Aktif, k.KayitTarihi, k.SonGirisTarihi, k.UstKullaniciId,
    LTRIM(RTRIM(ISNULL(u.Ad, N'') + N' ' + ISNULL(u.Soyad, N''))) AS UstAdSoyad
FROM dbo.Kullanici k
LEFT JOIN dbo.Kullanici u ON u.Id = k.UstKullaniciId
WHERE k.Id=@id AND k.Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();

                        model.Personel = new PersonelModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Soyad = r.GetString(2),
                            Email = r.GetString(3),
                            Rol = r.GetByte(4),
                            Aktif = r.GetBoolean(5),
                            KayitTarihi = r.GetDateTime(6),
                            SonGirisTarihi = r.IsDBNull(7) ? (DateTime?)null : r.GetDateTime(7),
                            UstKullaniciId = r.IsDBNull(8) ? (int?)null : r.GetInt32(8),
                            UstAdSoyad = r.IsDBNull(9) ? null : r.GetString(9)
                        };
                    }
                }

                if (!PersonelHiyerarsiHelper.PersonelGorunur(conn, Session, id))
                {
                    return HttpNotFound();
                }

                model.PersonelUzerindeYonetim = PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, id);
                model.PersonelSifreSifirlayabilir = PersonelSifreHelper.SifreSifirlayabilirMi(conn, Session, id);

                var atanmisAra = new List<RolModel>();
                using (var cmd = new SqlCommand(@"SELECT r.Id, r.Kod, r.Ad, r.Aciklama, r.SistemSablonu, kr.AtamaTarihi
FROM dbo.KullaniciRol kr
INNER JOIN dbo.Rol r ON r.Id = kr.RolId
WHERE kr.KullaniciId=@id AND kr.Aktif=1
ORDER BY kr.AtamaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            atanmisAra.Add(new RolModel
                            {
                                Id = r.GetInt32(0),
                                Kod = r.GetString(1),
                                Ad = r.GetString(2),
                                Aciklama = r.IsDBNull(3) ? null : r.GetString(3),
                                SistemSablonu = r.GetBoolean(4),
                                AtamaTarihi = r.GetDateTime(5)
                            });
                        }
                    }
                }

                foreach (var rm in atanmisAra)
                {
                    rm.KaldirilabilirMi = PersonelHiyerarsiHelper.RolAtanabilirMi(conn, Session, rm.Id);
                    model.AtanmisRoller.Add(rm);
                }

                if (PersonelHiyerarsiHelper.IsTamYetkili(Session) && PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, id))
                {
                    var altAgac = PersonelHiyerarsiHelper.GetPersonelAltAgaci(conn, id);
                    model.UstYoneticiSecenekleri.Add(new SelectListItem { Value = "", Text = "(Üst yok / kök)", Selected = !model.Personel.UstKullaniciId.HasValue });
                    using (var cmd = new SqlCommand("SELECT Id, Ad, Soyad FROM dbo.Kullanici WHERE Rol IN (2,3) AND Id <> @id ORDER BY Ad, Soyad", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                var oid = r.GetInt32(0);
                                if (altAgac.Contains(oid)) continue;
                                var text = (r.GetString(1) + " " + r.GetString(2)).Trim();
                                model.UstYoneticiSecenekleri.Add(new SelectListItem
                                {
                                    Value = oid.ToString(),
                                    Text = text,
                                    Selected = model.Personel.UstKullaniciId == oid
                                });
                            }
                        }
                    }
                }

                model.KalanRoller = model.TumRoller
                    .Where(x => !model.AtanmisRoller.Any(y => y.Id == x.Id))
                    .ToList();

                if (!PersonelHiyerarsiHelper.IsTamYetkili(Session))
                {
                    model.KalanRoller = model.KalanRoller
                        .Where(r => PersonelHiyerarsiHelper.RolAtanabilirMi(conn, Session, r.Id))
                        .ToList();
                }
            }

            model.EfektifYetkiOzeti = GetPersonelEfektifYetkiOzeti(id);
            model.EfektifYetkiSayisi = model.EfektifYetkiOzeti.Sum(x => x.Yetkiler.Count);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonellerYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelEkle(string ad, string soyad, string email, string sifre, string sifreTekrar, int hesapRol, int? ustKullaniciId)
        {
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(sifre) || string.IsNullOrWhiteSpace(sifreTekrar))
            {
                TempData["PersonelMesaj"] = "Tüm alanları doldürün.";
                return RedirectToAction("Personeller");
            }

            if (!string.Equals(sifre.Trim(), sifreTekrar.Trim(), StringComparison.Ordinal))
            {
                TempData["PersonelMesaj"] = "Şifre tekrar alanı eşleşmiyor.";
                return RedirectToAction("Personeller");
            }

            var tam = PersonelHiyerarsiHelper.IsTamYetkili(Session);
            var yeniRol = tam && hesapRol >= 3 ? 3 : 2;
            if (!tam && hesapRol >= 3)
            {
                TempData["PersonelMesaj"] = "Admin hesabı oluşturma yetkiniz yok.";
                return RedirectToAction("Personeller");
            }

            int? ust = null;
            if (tam)
            {
                if (ustKullaniciId.HasValue)
                {
                    using (var c0 = new SqlConnection(ConnStr))
                    {
                        c0.Open();
                        if (!PersonelHiyerarsiHelper.PanelPersoneliVarMi(c0, ustKullaniciId.Value))
                        {
                            TempData["PersonelMesaj"] = "Seçilen üst yönetici geçersiz.";
                            return RedirectToAction("Personeller");
                        }
                    }
                    ust = ustKullaniciId.Value;
                }
            }
            else
            {
                ust = PersonelHiyerarsiHelper.CurrentUserId(Session);
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Kullanici WHERE Email=@email", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email.Trim());
                    if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    {
                        TempData["PersonelMesaj"] = "Bu e-posta ile kayıtlı bir kullanıcı zaten var.";
                        return RedirectToAction("Personeller");
                    }
                }

                int yeniId;
                if (PersonelSifreHelper.KolonVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"INSERT INTO dbo.Kullanici (Email, SifreHash, Ad, Soyad, Rol, Aktif, KayitTarihi, UstKullaniciId, SifreDegistirmeZorunlu)
VALUES (@email, @hash, @ad, @soyad, @rol, 1, GETUTCDATE(), @ust, 1);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn))
                    {
                        cmd.Parameters.AddWithValue("@email", email.Trim());
                        cmd.Parameters.AddWithValue("@hash", SifreHelper.Hashle(sifre.Trim()));
                        cmd.Parameters.AddWithValue("@ad", ad.Trim());
                        cmd.Parameters.AddWithValue("@soyad", soyad.Trim());
                        cmd.Parameters.AddWithValue("@rol", yeniRol);
                        cmd.Parameters.AddWithValue("@ust", ust.HasValue ? (object)ust.Value : DBNull.Value);
                        yeniId = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(@"INSERT INTO dbo.Kullanici (Email, SifreHash, Ad, Soyad, Rol, Aktif, KayitTarihi, UstKullaniciId)
VALUES (@email, @hash, @ad, @soyad, @rol, 1, GETUTCDATE(), @ust);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn))
                    {
                        cmd.Parameters.AddWithValue("@email", email.Trim());
                        cmd.Parameters.AddWithValue("@hash", SifreHelper.Hashle(sifre.Trim()));
                        cmd.Parameters.AddWithValue("@ad", ad.Trim());
                        cmd.Parameters.AddWithValue("@soyad", soyad.Trim());
                        cmd.Parameters.AddWithValue("@rol", yeniRol);
                        cmd.Parameters.AddWithValue("@ust", ust.HasValue ? (object)ust.Value : DBNull.Value);
                        yeniId = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                }
                _ = yeniId;
            }

            TempData["PersonelMesaj"] = "Personel hesabi olusturuldu. Ilk giriste sifre degisikligi istenecektir.";
            return RedirectToAction("Personeller");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonellerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelUstGuncelle(int id, int? ustKullaniciId)
        {
            if (!PersonelHiyerarsiHelper.IsTamYetkili(Session))
            {
                TempData["PersonelMesaj"] = "Üst yönetici atamasını yalnızca tam yetkili hesaplar değiştirebilir.";
                return RedirectToAction("PersonelDetay", new { id });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, id))
                {
                    TempData["PersonelMesaj"] = "Bu personel için işlem yetkiniz yok.";
                    return RedirectToAction("Personeller");
                }

                if (ustKullaniciId.HasValue)
                {
                    if (!PersonelHiyerarsiHelper.PanelPersoneliVarMi(conn, ustKullaniciId.Value))
                    {
                        TempData["PersonelMesaj"] = "Seçilen üst yönetici geçersiz.";
                        return RedirectToAction("PersonelDetay", new { id });
                    }
                    if (!PersonelHiyerarsiHelper.UstAtamasiGecerliMi(conn, id, ustKullaniciId))
                    {
                        TempData["PersonelMesaj"] = "Bu üst atama geçersiz (kendisi veya alt personel seçilemez).";
                        return RedirectToAction("PersonelDetay", new { id });
                    }
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET UstKullaniciId=@ust WHERE Id=@id AND Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@ust", ustKullaniciId.HasValue ? (object)ustKullaniciId.Value : DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Üst yönetici güncellendi.";
            return RedirectToAction("PersonelDetay", new { id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonellerYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelDurumGuncelle(int id, bool aktif)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, id))
                {
                    TempData["PersonelMesaj"] = "Bu personel için işlem yetkiniz yok.";
                    return RedirectToAction("Personeller");
                }
                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET Aktif=@aktif WHERE Id=@id AND Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@aktif", aktif);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Hesap durumu güncellendi.";
            if (((Session["UserId"] as int?) ?? 0) == id && !aktif)
            {
                Session.Clear();
                return RedirectToAction("Giris");
            }
            return RedirectToAction("PersonelDetay", new { id = id });
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelSifreSifirla(int id, string yeniSifre, string yeniSifreTekrar)
        {
            if (string.IsNullOrWhiteSpace(yeniSifre) || string.IsNullOrWhiteSpace(yeniSifreTekrar))
            {
                TempData["PersonelMesaj"] = "Yeni sifre alanlari zorunludur.";
                return RedirectToAction("PersonelDetay", new { id = id });
            }

            if (yeniSifre.Trim().Length < 6)
            {
                TempData["PersonelMesaj"] = "Yeni sifre en az 6 karakter olmalidir.";
                return RedirectToAction("PersonelDetay", new { id = id });
            }

            if (!string.Equals(yeniSifre.Trim(), yeniSifreTekrar.Trim(), StringComparison.Ordinal))
            {
                TempData["PersonelMesaj"] = "Sifre tekrar alani eslesmiyor.";
                return RedirectToAction("PersonelDetay", new { id = id });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!PersonelSifreHelper.SifreSifirlayabilirMi(conn, Session, id))
                {
                    TempData["PersonelMesaj"] = "Bu personelin sifresini sifirlamak icin yetkiniz yok.";
                    return RedirectToAction("Personeller");
                }
                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SifreHash=@hash WHERE Id=@id AND Rol IN (2,3)", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@hash", SifreHelper.Hashle(yeniSifre.Trim()));
                    cmd.ExecuteNonQuery();
                }
                PersonelSifreHelper.ZorunluIsaretle(conn, id);
            }

            TempData["PersonelMesaj"] = "Sifre sifirlandi. Personel bir sonraki girisinde yeni sifre belirlemek zorundadir.";
            return RedirectToAction("PersonelDetay", new { id = id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonelRolYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelRolEkle(int kullaniciId, int rolId)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, kullaniciId))
                {
                    TempData["PersonelMesaj"] = "Bu personel için rol atama yetkiniz yok.";
                    return RedirectToAction("Personeller");
                }
                if (!PersonelHiyerarsiHelper.RolAtanabilirMi(conn, Session, rolId))
                {
                    TempData["PersonelMesaj"] = "Bu rolü atayabileceğiniz izinlere sahip değilsiniz (kendi yetki kümenizin dışında rol atanamaz).";
                    return RedirectToAction("PersonelDetay", new { id = kullaniciId });
                }
                using (var cmd = new SqlCommand(@"IF EXISTS (SELECT 1 FROM dbo.Rol WHERE Id=@rid AND Aktif = 1)
AND NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId=@uid AND RolId=@rid)
INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId)
VALUES (@uid, @rid, 1, @atayan)", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", kullaniciId);
                    cmd.Parameters.AddWithValue("@rid", rolId);
                    cmd.Parameters.AddWithValue("@atayan", (int)Session["UserId"]);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Rol atandı.";
            if (((Session["UserId"] as int?) ?? 0) == kullaniciId)
            {
                RefreshCurrentPersonelSession();
            }
            return RedirectToAction("PersonelDetay", new { id = kullaniciId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.PersonelRolYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PersonelRolKaldir(int kullaniciId, int rolId)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, Session, kullaniciId))
                {
                    TempData["PersonelMesaj"] = "Bu personel için rol kaldırma yetkiniz yok.";
                    return RedirectToAction("Personeller");
                }
                if (!PersonelHiyerarsiHelper.RolAtanabilirMi(conn, Session, rolId))
                {
                    TempData["PersonelMesaj"] = "Bu rolü kaldırma yetkiniz yok.";
                    return RedirectToAction("PersonelDetay", new { id = kullaniciId });
                }
                using (var cmd = new SqlCommand("DELETE FROM dbo.KullaniciRol WHERE KullaniciId=@uid AND RolId=@rid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", kullaniciId);
                    cmd.Parameters.AddWithValue("@rid", rolId);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Rol kaldırıldı.";
            if (((Session["UserId"] as int?) ?? 0) == kullaniciId)
            {
                RefreshCurrentPersonelSession();
            }
            return RedirectToAction("PersonelDetay", new { id = kullaniciId });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OgrenciYonetimi)]
        public ActionResult Ogrenciler(string q, bool? aktif, string siralama, int? sayfa, int? sayfaBoyutu)
        {
            SetYetkiViewBags("Öğrenci Operasyonları", "Öğrenci hesaplarını arayın ve kurs katılımını izleyin.");

            var model = new OgrenciListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Aktif = aktif;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "ad" : siralama;
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            var filtered = GetOgrencilerInternal();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    (x.AdSoyad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Email ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Aktif.HasValue)
                filtered = filtered.Where(x => x.Aktif == model.Aktif.Value).ToList();

            List<OgrenciModel> siralanmis;
            switch (model.Siralama)
            {
                case "kurs_desc":
                    siralanmis = filtered.OrderByDescending(x => x.KursSayisi).ThenBy(x => x.Ad).ToList();
                    break;
                case "kurs_asc":
                    siralanmis = filtered.OrderBy(x => x.KursSayisi).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderBy(x => x.Ad).ThenBy(x => x.Soyad).ToList();
                    break;
            }

            model.ToplamOgrenci = filtered.Count;
            model.AktifOgrenci = filtered.Count(x => x.Aktif);
            model.KurssuzOgrenci = filtered.Count(x => x.KursSayisi == 0);

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Ogrenciler", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Ogrenciler = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Ogrenciler", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OgrenciYonetimi)]
        public ActionResult OgrencilerCsv(string q, bool? aktif, string siralama)
        {
            var model = new OgrenciListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Aktif = aktif;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "ad" : siralama;
            var filtered = GetOgrencilerInternal();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    (x.AdSoyad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Email ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Aktif.HasValue)
                filtered = filtered.Where(x => x.Aktif == model.Aktif.Value).ToList();

            List<OgrenciModel> siralanmis;
            switch (model.Siralama)
            {
                case "kurs_desc":
                    siralanmis = filtered.OrderByDescending(x => x.KursSayisi).ThenBy(x => x.Ad).ToList();
                    break;
                case "kurs_asc":
                    siralanmis = filtered.OrderBy(x => x.KursSayisi).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderBy(x => x.Ad).ThenBy(x => x.Soyad).ToList();
                    break;
            }

            var sb = new StringBuilder();
            sb.Append('\uFEFF');
            sb.AppendLine("Ad,Soyad,E-posta,Aktif,KursSayisi");
            foreach (var x in siralanmis)
            {
                sb.Append(PersonelCsvEscape(x.Ad)).Append(',')
                    .Append(PersonelCsvEscape(x.Soyad)).Append(',')
                    .Append(PersonelCsvEscape(x.Email)).Append(',')
                    .Append(x.Aktif ? "Evet" : "Hayır").Append(',')
                    .Append(x.KursSayisi).AppendLine();
            }

            return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "ogrenciler.csv");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OgrenciYonetimi)]
        public ActionResult OgrenciDetay(int id)
        {
            SetYetkiViewBags("Öğrenci Detayı");

            var model = new OgrenciDetayViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand(@"SELECT k.Id, k.Ad, k.Soyad, k.Email, k.Aktif,
ISNULL((SELECT COUNT(1) FROM dbo.OgrenciKurs ok WHERE ok.KullaniciId = k.Id), 0) AS KursSayisi
FROM dbo.Kullanici k
WHERE k.Id=@id AND k.Rol=0", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();

                        model.Ogrenci = new OgrenciModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Soyad = r.GetString(2),
                            Email = r.GetString(3),
                            Aktif = r.GetBoolean(4),
                            KursSayisi = Convert.ToInt32(r.GetValue(5))
                        };
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT k.Ad, ok.SatinAlmaTarihi
FROM dbo.OgrenciKurs ok
INNER JOIN dbo.Kurs k ON k.Id = ok.KursId
WHERE ok.KullaniciId=@id
ORDER BY ok.SatinAlmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Kurslar.Add(new OgrenciKursSatiri
                            {
                                KursAd = r.GetString(0),
                                SatinAlmaTarihi = r.GetDateTime(1)
                            });
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT TOP 5 s.Id, s.ToplamTutar, s.Durum, s.OlusturmaTarihi
FROM dbo.Siparis s
WHERE s.KullaniciId=@id
ORDER BY s.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.SonSiparisler.Add(new OgrenciSiparisOzetModel
                            {
                                SiparisId = r.GetInt32(0),
                                ToplamTutar = r.GetDecimal(1),
                                Durum = r.GetByte(2),
                                Tarih = r.GetDateTime(3)
                            });
                        }
                    }
                }
            }

            model.ToplamHarcama = model.SonSiparisler.Sum(x => x.ToplamTutar);
            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OdemeYonetimi)]
        public ActionResult Odemeler(string q, byte? durum, string baslangic, string bitis, int? kursId, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Ödeme Takibi", "Sipariş ve tahsilat akışını tarih ve duruma göre izleyin.");

            var model = new OdemeListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Durum = durum;
            model.Baslangic = baslangic;
            model.Bitis = bitis;
            model.KursId = kursId;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "tarih_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            var filtered = GetOdemelerInternal(kursId);

            DateTime tarih;
            DateTime? baslangicTarihi = null;
            DateTime? bitisTarihi = null;
            if (DateTime.TryParse(model.Baslangic, out tarih)) baslangicTarihi = tarih.Date;
            if (DateTime.TryParse(model.Bitis, out tarih)) bitisTarihi = tarih.Date.AddDays(1);

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    x.Id.ToString().IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KullaniciEmail ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Durum.HasValue)
                filtered = filtered.Where(x => x.Durum == model.Durum.Value).ToList();

            if (baslangicTarihi.HasValue)
                filtered = filtered.Where(x => x.OlusturmaTarihi >= baslangicTarihi.Value).ToList();

            if (bitisTarihi.HasValue)
                filtered = filtered.Where(x => x.OlusturmaTarihi < bitisTarihi.Value).ToList();

            model.ToplamSiparis = filtered.Count;
            model.OdenenTutar = filtered.Where(x => x.Durum == 1).Sum(x => x.ToplamTutar);
            model.BekleyenSiparis = filtered.Count(x => x.Durum == 0);

            List<OdemeModel> siralanmis;
            switch (model.Siralama)
            {
                case "tarih_asc":
                    siralanmis = filtered.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
                case "tutar_desc":
                    siralanmis = filtered.OrderByDescending(x => x.ToplamTutar).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                case "tutar_asc":
                    siralanmis = filtered.OrderBy(x => x.ToplamTutar).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Odemeler", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Odemeler = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Odemeler", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OdemeYonetimi)]
        public ActionResult OdemelerCsv(string q, byte? durum, string baslangic, string bitis, int? kursId, string siralama)
        {
            var model = new OdemeListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Durum = durum;
            model.Baslangic = baslangic;
            model.Bitis = bitis;
            model.KursId = kursId;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "tarih_desc" : siralama.Trim().ToLowerInvariant();
            var filtered = GetOdemelerInternal(kursId);

            DateTime tarih;
            DateTime? baslangicTarihi = null;
            DateTime? bitisTarihi = null;
            if (DateTime.TryParse(model.Baslangic, out tarih)) baslangicTarihi = tarih.Date;
            if (DateTime.TryParse(model.Bitis, out tarih)) bitisTarihi = tarih.Date.AddDays(1);

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                filtered = filtered.Where(x =>
                    x.Id.ToString().IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KullaniciEmail ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Durum.HasValue)
                filtered = filtered.Where(x => x.Durum == model.Durum.Value).ToList();

            if (baslangicTarihi.HasValue)
                filtered = filtered.Where(x => x.OlusturmaTarihi >= baslangicTarihi.Value).ToList();

            if (bitisTarihi.HasValue)
                filtered = filtered.Where(x => x.OlusturmaTarihi < bitisTarihi.Value).ToList();

            List<OdemeModel> siralanmis;
            switch (model.Siralama)
            {
                case "tarih_asc":
                    siralanmis = filtered.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
                case "tutar_desc":
                    siralanmis = filtered.OrderByDescending(x => x.ToplamTutar).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                case "tutar_asc":
                    siralanmis = filtered.OrderBy(x => x.ToplamTutar).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                default:
                    siralanmis = filtered.OrderByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
            }

            var sb = new StringBuilder();
            sb.Append('\uFEFF');
            sb.AppendLine("SiparisNo,E-posta,Tutar,Durum,OlusturmaTarihi,OdemeYontemi");
            foreach (var x in siralanmis)
            {
                sb.Append(x.Id).Append(',')
                    .Append(PersonelCsvEscape(x.KullaniciEmail)).Append(',')
                    .Append(x.ToplamTutar.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                    .Append(PersonelCsvEscape(GetOdemeDurumText(x.Durum))).Append(',')
                    .Append(PersonelCsvEscape(x.OlusturmaTarihi.ToString("yyyy-MM-dd HH:mm"))).Append(',')
                    .Append(PersonelCsvEscape(x.OdemeYontemi ?? "")).AppendLine();
            }

            return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "odemeler.csv");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OdemeYonetimi)]
        public ActionResult VitrinSliderTalepleri()
        {
            SetYetkiViewBags("Ana sayfa slider talepleri", "Hero slider vitrin paketi taleplerini onaylayin veya reddedin.");

            var model = new VitrinSliderTalepListViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn) && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                if (!model.TabloHazir)
                    return View(model);

                using (var cmd = new SqlCommand(@"
SELECT v.Id, v.KursId, k.Ad, ku.Ad, ISNULL(v.Tutar,0), v.BaslangicUtc, v.BitisUtc, v.SliderGorselUrl, v.OlusturmaTarihi
FROM dbo.KursVitrinKampanya v
INNER JOIN dbo.Kurs k ON k.Id = v.KursId
INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
WHERE v.Alan = @alan AND v.Durum = @bekleme
ORDER BY v.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                    cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Bekleyen.Add(new VitrinSliderTalepRowModel
                            {
                                Id = r.GetInt32(0),
                                KursId = r.GetInt32(1),
                                KursAd = r.GetString(2),
                                KurumAd = r.GetString(3),
                                Tutar = r.GetDecimal(4),
                                BaslangicUtc = r.GetDateTime(5),
                                BitisUtc = r.GetDateTime(6),
                                SliderGorselUrl = r.IsDBNull(7) ? null : r.GetString(7),
                                OlusturmaTarihi = r.GetDateTime(8)
                            });
                        }
                    }
                }
            }

            return View(model);
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.SliderYonetimOnayla)]
        public ActionResult VitrinSliderOnayla(int id)
        {
            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!VitrinKampanyaHelper.TabloVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Vitrin tablosu bulunamadı.";
                    return RedirectToAction("VitrinSliderTalepleri");
                }

                int? kursId = null;
                decimal tutar = 0m;
                using (var cmd = new SqlCommand("SELECT KursId, ISNULL(Tutar,0) FROM dbo.KursVitrinKampanya WHERE Id=@id AND Durum=@bekleme", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["PersonelMesaj"] = "Kayıt bulunamadı veya zaten islenmis.";
                            return RedirectToAction("VitrinSliderTalepleri");
                        }
                        kursId = r.IsDBNull(0) ? (int?)null : r.GetInt32(0);
                        tutar = r.GetDecimal(1);
                    }
                }

                // Talep, bir kurs uzerinden geliyorsa o kursun kurumundan bakiye tahsil edilir.
                int? kurumId = null;
                if (kursId.HasValue && KurumBakiyeHelper.TabloVarMi(conn))
                {
                    kurumId = KurumBakiyeHelper.GetKurumIdForKurs(conn, kursId.Value);
                    if (kurumId.HasValue && tutar > 0m)
                    {
                        var bakiye = KurumBakiyeHelper.GetBakiye(conn, kurumId.Value);
                        if (!KurumBakiyeHelper.HarcamaUygunMu(bakiye, tutar))
                        {
                            TempData["PersonelMesaj"] = "Kurum bakiyesi yetersiz (gerekli: " + tutar.ToString("0.##") + " TL). Talep onaylanmadi.";
                            return RedirectToAction("VitrinSliderTalepleri");
                        }
                        var sonuc = KurumBakiyeHelper.UygulaHareket(conn, null, kurumId.Value, -tutar,
                            KurumBakiyeHareketTipi.ReklamHarcama, "SliderTalep", id,
                            "Slider talep onayi #" + id, personelId);
                        if (!sonuc.Basarili)
                        {
                            TempData["PersonelMesaj"] = sonuc.Mesaj ?? "Bakiye dusurulemedi, onay iptal.";
                            return RedirectToAction("VitrinSliderTalepleri");
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"
UPDATE dbo.KursVitrinKampanya SET Durum=@yayin, OdendiMi=1 WHERE Id=@id AND Durum=@bekleme", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@yayin", VitrinKampanyaDurumlari.Yayinda);
                    cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Slider talebi onaylandı; bakiye düşüldü.";
            return RedirectToAction("VitrinSliderTalepleri");
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.SliderYonetimOnayla)]
        public ActionResult VitrinSliderReddet(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!VitrinKampanyaHelper.TabloVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Vitrin tablosu bulunamadı.";
                    return RedirectToAction("VitrinSliderTalepleri");
                }

                using (var cmd = new SqlCommand(@"
UPDATE dbo.KursVitrinKampanya SET Durum=@red, OdendiMi=0 WHERE Id=@id AND Durum=@bekleme", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@red", VitrinKampanyaDurumlari.Reddedildi);
                    cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                    if (cmd.ExecuteNonQuery() == 0)
                    {
                        TempData["PersonelMesaj"] = "Kayıt bulunamadı veya zaten islenmis.";
                        return RedirectToAction("VitrinSliderTalepleri");
                    }
                }
            }

            TempData["PersonelMesaj"] = "Slider talebi reddedildi.";
            return RedirectToAction("VitrinSliderTalepleri");
        }

        private string SliderDosyaKaydet(HttpPostedFileBase file)
        {
            if (file == null || file.ContentLength <= 0) return null;
            var ext = System.IO.Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            var izin = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            if (System.Array.IndexOf(izin, ext) < 0) return null;
            var klasor = Server.MapPath("~/Content/uploads/slider-vitrin");
            if (!System.IO.Directory.Exists(klasor)) System.IO.Directory.CreateDirectory(klasor);
            var ad = System.Guid.NewGuid().ToString("N") + ext;
            var tamYol = System.IO.Path.Combine(klasor, ad);
            file.SaveAs(tamYol);
            return "/Content/uploads/slider-vitrin/" + ad;
        }

        #region Ilan onaylari

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.IlanOnayGoruntule)]
        public ActionResult IlanOnaylari()
        {
            SetYetkiViewBags("Ilan onaylari", "Kurum ilanlarinin kritik alan moderasyonu.");
            var list = new List<IlanOnayBekleyenSatir>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                ViewBag.TabloHazir = IlanOnayHelper.KolonlarHazirMi(conn);
                if ((bool)ViewBag.TabloHazir)
                    list = IlanOnayHelper.GetBekleyenIlanlar(conn, 200);
            }
            return View(list);
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.IlanOnayOnayla)]
        public ActionResult IlanOnayla(int id)
        {
            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                IlanOnayHelper.OnaylaIlan(conn, null, id, personelId);
            }
            TempData["PersonelMesaj"] = "Ilan onaylandi.";
            return RedirectToAction("IlanOnaylari");
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.IlanOnayRed)]
        public ActionResult IlanReddet(int id, string not)
        {
            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                IlanOnayHelper.RedIlan(conn, null, id, not, personelId);
            }
            TempData["PersonelMesaj"] = "Ilan reddedildi.";
            return RedirectToAction("IlanOnaylari");
        }

        #endregion

        #region Slider yonetim

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.SliderYonetimGoruntule)]
        public ActionResult SliderYonetim()
        {
            SetYetkiViewBags("Slider yonetimi", "Tum vitrin slider kampanyalari ve personel slider'lari.");
            var vm = new SliderYonetimViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                vm.YeniKolonlarHazir = VitrinKampanyaHelper.YeniKolonlarHazirMi(conn);
                vm.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                if (vm.TabloHazir)
                    vm.Kampanyalar = VitrinKampanyaHelper.GetYonetimListesi(conn);
            }
            return View(vm);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.SliderYonetimYaz)]
        public ActionResult SliderEkle()
        {
            SetYetkiViewBags("Yeni slider", "Personel slider olusturma (yonlendirme URL ile).");
            var m = new PersonelSliderFormViewModel
            {
                Alan = VitrinKampanyaAlanlari.HomeHeroSlider,
                HedefTip = VitrinKampanyaHedefTip.TumTurkiye,
                BaslangicUtc = DateTime.UtcNow.Date,
                BitisUtc = DateTime.UtcNow.Date.AddDays(7)
            };
            return View("SliderForm", m);
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.SliderYonetimYaz)]
        public ActionResult SliderEkle(PersonelSliderFormViewModel model, HttpPostedFileBase sliderGorsel)
        {
            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!VitrinKampanyaHelper.TabloVarMi(conn) || !VitrinKampanyaHelper.YeniKolonlarHazirMi(conn))
                {
                    TempData["PersonelMesaj"] = "Slider modulu hazir degil. 043_Ilan_Slider_Genisleme.sql calistirin.";
                    return RedirectToAction("SliderYonetim");
                }
                if (string.IsNullOrWhiteSpace(model.Baslik))
                {
                    TempData["PersonelMesaj"] = "Baslik zorunludur.";
                    SetYetkiViewBags("Yeni slider");
                    return View("SliderForm", model);
                }
                if (model.BaslangicUtc >= model.BitisUtc)
                {
                    TempData["PersonelMesaj"] = "Baslangic bitisten sonra olamaz.";
                    SetYetkiViewBags("Yeni slider");
                    return View("SliderForm", model);
                }
                string gorselUrl = null;
                if (sliderGorsel != null && sliderGorsel.ContentLength > 0)
                {
                    gorselUrl = SliderDosyaKaydet(sliderGorsel);
                    if (gorselUrl == null)
                    {
                        TempData["PersonelMesaj"] = "Gorsel kaydedilemedi. JPG/PNG/GIF/WEBP yukleyin.";
                        SetYetkiViewBags("Yeni slider");
                        return View("SliderForm", model);
                    }
                }
                if (string.IsNullOrWhiteSpace(gorselUrl))
                {
                    TempData["PersonelMesaj"] = "Slider gorseli zorunludur.";
                    SetYetkiViewBags("Yeni slider");
                    return View("SliderForm", model);
                }

                var hedefKodlarJson = model.HedefTip == VitrinKampanyaHedefTip.TumTurkiye
                    ? null
                    : VitrinKampanyaHelper.SerializeHedefKodlar(ParseKodList(model.HedefKodlar));

                using (var cmd = new SqlCommand(@"
INSERT INTO dbo.KursVitrinKampanya
    (KursId, Alan, BaslangicUtc, BitisUtc, OdendiMi, Tutar, Durum, OlusturanKullaniciId,
     SliderGorselUrl, YonlendirmeUrl, Baslik, HedefTip, HedefKodlarJson, OlusturanRol)
VALUES (@kursId, @alan, @bas, @bit, 1, 0, @yayin, @uid, @gorsel, @yon, @baslik, @hedefTip, @hedefKodlar, @rol)", conn))
                {
                    cmd.Parameters.AddWithValue("@kursId", DBNull.Value);
                    cmd.Parameters.AddWithValue("@alan", model.Alan);
                    cmd.Parameters.AddWithValue("@bas", DateTime.SpecifyKind(model.BaslangicUtc, DateTimeKind.Utc));
                    cmd.Parameters.AddWithValue("@bit", DateTime.SpecifyKind(model.BitisUtc, DateTimeKind.Utc));
                    cmd.Parameters.AddWithValue("@yayin", VitrinKampanyaDurumlari.Yayinda);
                    cmd.Parameters.AddWithValue("@uid", personelId.HasValue ? (object)personelId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@gorsel", gorselUrl);
                    cmd.Parameters.AddWithValue("@yon", string.IsNullOrWhiteSpace(model.YonlendirmeUrl) ? (object)DBNull.Value : model.YonlendirmeUrl.Trim());
                    cmd.Parameters.AddWithValue("@baslik", model.Baslik.Trim());
                    cmd.Parameters.AddWithValue("@hedefTip", model.HedefTip);
                    cmd.Parameters.AddWithValue("@hedefKodlar", (object)hedefKodlarJson ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@rol", VitrinKampanyaOlusturanRol.Personel);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Personel slider olusturuldu.";
            return RedirectToAction("SliderYonetim");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.SliderYonetimYaz)]
        public ActionResult SliderDuzenle(int id)
        {
            SetYetkiViewBags("Slider duzenle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = VitrinKampanyaHelper.GetById(conn, id);
                if (k == null) return HttpNotFound();
                var m = new PersonelSliderFormViewModel
                {
                    Id = k.Id,
                    Alan = k.Alan,
                    Baslik = k.Baslik,
                    YonlendirmeUrl = k.YonlendirmeUrl,
                    SliderGorselUrl = k.SliderGorselUrl,
                    HedefTip = k.HedefTip,
                    HedefKodlar = string.Join(", ", VitrinKampanyaHelper.ParseHedefKodlar(k.HedefKodlarJson)),
                    BaslangicUtc = k.BaslangicUtc,
                    BitisUtc = k.BitisUtc,
                    OlusturanRol = k.OlusturanRol
                };
                return View("SliderForm", m);
            }
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.SliderYonetimYaz)]
        public ActionResult SliderDuzenle(PersonelSliderFormViewModel model, HttpPostedFileBase sliderGorsel)
        {
            if (!model.Id.HasValue) return HttpNotFound();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var mevcut = VitrinKampanyaHelper.GetById(conn, model.Id.Value);
                if (mevcut == null) return HttpNotFound();
                if (model.BaslangicUtc >= model.BitisUtc)
                {
                    TempData["PersonelMesaj"] = "Baslangic bitisten sonra olamaz.";
                    SetYetkiViewBags("Slider duzenle");
                    return View("SliderForm", model);
                }
                var yeniGorsel = mevcut.SliderGorselUrl;
                if (sliderGorsel != null && sliderGorsel.ContentLength > 0)
                {
                    var u = SliderDosyaKaydet(sliderGorsel);
                    if (u != null) yeniGorsel = u;
                }
                var hedefKodlarJson = model.HedefTip == VitrinKampanyaHedefTip.TumTurkiye
                    ? null
                    : VitrinKampanyaHelper.SerializeHedefKodlar(ParseKodList(model.HedefKodlar));
                using (var cmd = new SqlCommand(@"
UPDATE dbo.KursVitrinKampanya SET
    Alan = @alan, BaslangicUtc = @bas, BitisUtc = @bit,
    SliderGorselUrl = @gorsel, YonlendirmeUrl = @yon, Baslik = @baslik,
    HedefTip = @hedefTip, HedefKodlarJson = @hedefKodlar
WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", model.Id.Value);
                    cmd.Parameters.AddWithValue("@alan", model.Alan);
                    cmd.Parameters.AddWithValue("@bas", DateTime.SpecifyKind(model.BaslangicUtc, DateTimeKind.Utc));
                    cmd.Parameters.AddWithValue("@bit", DateTime.SpecifyKind(model.BitisUtc, DateTimeKind.Utc));
                    cmd.Parameters.AddWithValue("@gorsel", (object)yeniGorsel ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@yon", string.IsNullOrWhiteSpace(model.YonlendirmeUrl) ? (object)DBNull.Value : model.YonlendirmeUrl.Trim());
                    cmd.Parameters.AddWithValue("@baslik", model.Baslik?.Trim() ?? "");
                    cmd.Parameters.AddWithValue("@hedefTip", model.HedefTip);
                    cmd.Parameters.AddWithValue("@hedefKodlar", (object)hedefKodlarJson ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Slider guncellendi.";
            return RedirectToAction("SliderYonetim");
        }

        [AuthorizePersonel]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireYetki(YetkiKodlari.SliderYonetimYaz)]
        public ActionResult SliderSil(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("DELETE FROM dbo.KursVitrinKampanya WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Slider silindi.";
            return RedirectToAction("SliderYonetim");
        }

        private static List<string> ParseKodList(string s)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(s)) return list;
            foreach (var part in s.Split(',', ';', '\n'))
            {
                var t = part.Trim();
                if (!string.IsNullOrEmpty(t) && !list.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                    list.Add(t);
            }
            return list;
        }

        #endregion

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.OdemeYonetimi)]
        public ActionResult OdemeDetay(int id)
        {
            SetYetkiViewBags("Ödeme Detayı");

            var model = new OdemeDetayViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand(@"SELECT s.Id, u.Email, s.ToplamTutar, s.Durum, s.OdemeYontemi, s.OdemeTarihi, s.OlusturmaTarihi
FROM dbo.Siparis s
INNER JOIN dbo.Kullanici u ON u.Id = s.KullaniciId
WHERE s.Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();

                        model.Odeme = new OdemeModel
                        {
                            Id = r.GetInt32(0),
                            KullaniciEmail = r.GetString(1),
                            ToplamTutar = r.GetDecimal(2),
                            Durum = r.GetByte(3),
                            OdemeYontemi = r.IsDBNull(4) ? null : r.GetString(4),
                            OdemeTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5),
                            OlusturmaTarihi = r.GetDateTime(6)
                        };
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT k.Ad, sk.Adet, sk.Fiyat
FROM dbo.SiparisKalem sk
INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
WHERE sk.SiparisId=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Kalemler.Add(new OdemeKalemModel
                            {
                                KursAd = r.GetString(0),
                                Adet = r.GetInt32(1),
                                Fiyat = r.GetDecimal(2)
                            });
                        }
                    }
                }
            }

            model.ZamanCizgisi.Add(new ZamanCizgisiItem
            {
                Baslik = "Sipariş oluşturuldu",
                Aciklama = "Sepetten sipariş kaydı üretildi.",
                Tarih = model.Odeme.OlusturmaTarihi
            });

            if (model.Odeme.OdemeTarihi.HasValue)
            {
                model.ZamanCizgisi.Add(new ZamanCizgisiItem
                {
                    Baslik = "Ödeme işlendi",
                    Aciklama = string.IsNullOrWhiteSpace(model.Odeme.OdemeYontemi) ? "Ödeme kaydı tamamlandı." : model.Odeme.OdemeYontemi + " ile ödeme alındı.",
                    Tarih = model.Odeme.OdemeTarihi.Value
                });
            }

            model.ZamanCizgisi.Add(new ZamanCizgisiItem
            {
                Baslik = "Sipariş durumu",
                Aciklama = GetOdemeDurumText(model.Odeme.Durum),
                Tarih = model.Odeme.OdemeTarihi ?? model.Odeme.OlusturmaTarihi
            });

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.DestekYonetimi)]
        public ActionResult Destek(int? id, byte? durum, byte? rol, string kategori, string q, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Destek Merkezi", "Destek taleplerini filtreleyin, atayın ve yanıtlayın.");

            var model = new DestekViewModel();
            model.Durum = durum;
            model.Rol = rol;
            model.Kategori = string.IsNullOrWhiteSpace(kategori) ? null : kategori.Trim();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "durum" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            model.Personeller = GetPersonellerInternal();

            var tamListe = GetDestekTalepleriInternal();

            if (model.Durum.HasValue)
                tamListe = tamListe.Where(x => x.Durum == model.Durum.Value).ToList();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                tamListe = tamListe.Where(x =>
                    (x.Baslik ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.AcanEmail ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.HazirBaslik ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            if (model.Rol.HasValue)
                tamListe = tamListe.Where(x => x.GonderenRol == model.Rol.Value).ToList();

            if (!string.IsNullOrWhiteSpace(model.Kategori))
                tamListe = tamListe.Where(x => string.Equals(x.TalepKategori ?? string.Empty, model.Kategori, StringComparison.OrdinalIgnoreCase)).ToList();

            model.AcikTalep = tamListe.Count(x => x.Durum == 0);
            model.IslemdeTalep = tamListe.Count(x => x.Durum == 1);
            model.KapaliTalep = tamListe.Count(x => x.Durum == 2);

            List<DestekTalepModel> siralanmis;
            switch (model.Siralama)
            {
                case "tarih_asc":
                    siralanmis = tamListe.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
                case "tarih_desc":
                    siralanmis = tamListe.OrderByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
                default:
                    siralanmis = tamListe.OrderBy(x => x.Durum == 0 ? 0 : (x.Durum == 1 ? 1 : 2))
                        .ThenByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
            }

            DestekTalepModel secili = null;
            if (id.HasValue)
                secili = siralanmis.FirstOrDefault(x => x.Id == id.Value);
            if (secili == null)
                secili = siralanmis.FirstOrDefault();

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (secili != null && id.HasValue)
            {
                var ix = siralanmis.FindIndex(x => x.Id == secili.Id);
                if (ix >= 0)
                    sf = PersonelSayfalamaHelper.SayfaForOneBasedIndex(ix, model.SayfaBoyutu);
            }
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Destek", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Talepler = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.SeciliTalep = secili;
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Destek", sf, model.SayfaBoyutu, model.ToplamKayit);

            var oturumId = Session["UserId"] as int?;
            if (oturumId.HasValue)
                model.OturumKullaniciId = oturumId.Value;
            if (secili != null)
            {
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    model.MesajTablosuHazir = DestekTalepMesajHelper.TabloVarMi(conn);
                    if (model.MesajTablosuHazir)
                        model.Mesajlar = DestekTalepMesajHelper.GetMesajlar(conn, secili.Id);
                }
                model.SohbetKapali = secili.Durum == 2;
                model.MesajGonderebilir = !model.SohbetKapali
                    && PersonelRbacService.HasYetki(Session, YetkiKodlari.DestekYonetimiYaz);
            }

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.DestekYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DestekEkle(string baslik, string icerik)
        {
            if (string.IsNullOrWhiteSpace(baslik) || string.IsNullOrWhiteSpace(icerik))
            {
                TempData["PersonelMesaj"] = "Başlık ve içerik zorunlu.";
                return RedirectToAction("Destek");
            }

            var acanId = Session["UserId"] as int?;
            int? yeniTalepId = null;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"INSERT INTO dbo.DestekTalep (Baslik, Icerik, AcanKullaniciId, AtananKullaniciId, Durum)
OUTPUT INSERTED.Id
VALUES (@baslik, @icerik, @acan, @atanan, 0)", conn))
                {
                    cmd.Parameters.AddWithValue("@baslik", baslik.Trim());
                    cmd.Parameters.AddWithValue("@icerik", icerik.Trim());
                    cmd.Parameters.AddWithValue("@acan", acanId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@atanan", acanId ?? (object)DBNull.Value);
                    yeniTalepId = Convert.ToInt32(cmd.ExecuteScalar());
                }

                if (yeniTalepId.HasValue && acanId.HasValue)
                    DestekTalepMesajHelper.InsertMesaj(conn, yeniTalepId.Value, acanId.Value, icerik.Trim());
            }

            TempData["PersonelMesaj"] = "Destek talebi oluşturuldu.";
            return RedirectToAction("Destek", yeniTalepId.HasValue ? new { id = yeniTalepId.Value } : null);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.DestekYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DestekMesajGonder(int id, string icerik, byte? durum, byte? rol, string kategori, string q, string siralama)
        {
            icerik = (icerik ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(icerik))
            {
                TempData["PersonelMesaj"] = "Mesaj metni zorunludur.";
                return RedirectToAction("Destek", new { id, durum, rol, kategori, q, siralama });
            }

            var gonderenId = Session["UserId"] as int?;
            if (!gonderenId.HasValue)
                return RedirectToAction("Login", new { area = "" });

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (DestekTalepMesajHelper.TalepKapaliMi(conn, id))
                {
                    TempData["PersonelMesaj"] = "Kapali taleplere mesaj gönderilemez.";
                    return RedirectToAction("Destek", new { id, durum, rol, kategori, q, siralama });
                }

                DestekTalepMesajHelper.InsertMesaj(conn, id, gonderenId.Value, icerik);
                DestekTalepMesajHelper.TalepDurumIslemdeYap(conn, id);
            }

            TempData["PersonelMesaj"] = "Mesaj gönderildi.";
            return RedirectToAction("Destek", new { id, durum, rol, kategori, q, siralama });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.DestekYonetimiYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DestekGuncelle(int id, byte durum, int? atananKullaniciId, byte? filtreDurum, byte? filtreRol, string kategori, string q, string siralama)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"UPDATE dbo.DestekTalep
SET Durum=@durum, AtananKullaniciId=@atanan, GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@durum", durum);
                    cmd.Parameters.AddWithValue("@atanan", atananKullaniciId.HasValue ? (object)atananKullaniciId.Value : DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Destek kaydı güncellendi.";
            return RedirectToAction("Destek", new { id, durum = filtreDurum, rol = filtreRol, kategori, q, siralama });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.GeriBildirimGoruntule)]
        public ActionResult GeriBildirimler(int? id, byte? tip, byte? durum, byte? rol, byte? oncelik, int? atananKullaniciId, string q, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Geri Bildirim Merkezi", "Kullanıcı geri bildirimlerini önceliklendirip yanıtlayın.");

            var model = new GeriBildirimListViewModel();
            model.Tip = tip;
            model.Durum = durum;
            model.Rol = rol;
            model.Oncelik = oncelik;
            model.AtananKullaniciId = atananKullaniciId;
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "tarih_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);
            model.Personeller = GetPersonellerInternal();

            var tamListe = GetGeriBildirimTalepleriInternal();

            if (model.Tip.HasValue)
                tamListe = tamListe.Where(x => x.Tip == model.Tip.Value).ToList();

            if (model.Durum.HasValue)
                tamListe = tamListe.Where(x => x.Durum == model.Durum.Value).ToList();

            if (model.Rol.HasValue)
                tamListe = tamListe.Where(x => x.GonderenRol == model.Rol.Value).ToList();

            if (model.Oncelik.HasValue)
                tamListe = tamListe.Where(x => x.Oncelik == model.Oncelik.Value).ToList();

            if (model.AtananKullaniciId.HasValue)
                tamListe = tamListe.Where(x => x.AtananPersonelId == model.AtananKullaniciId.Value).ToList();

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                tamListe = tamListe.Where(x =>
                    (x.Baslik ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Icerik ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.GonderenAdSoyad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.GonderenEmail ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KaynakSayfa ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            model.YeniKayit = tamListe.Count(x => x.Durum == 0);
            model.IncelenenKayit = tamListe.Count(x => x.Durum == 1);
            model.CozulenKayit = tamListe.Count(x => x.Durum == 2);
            model.KapaliKayit = tamListe.Count(x => x.Durum == 3);
            model.BugSayisi = tamListe.Count(x => x.Tip == 1);
            model.YuksekOncelikSayisi = tamListe.Count(x => x.Oncelik == 3);

            List<GeriBildirimTalepModel> siralanmis;
            switch (model.Siralama)
            {
                case "tarih_asc":
                    siralanmis = tamListe.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
                case "oncelik":
                    siralanmis = tamListe.OrderByDescending(x => x.Oncelik).ThenByDescending(x => x.OlusturmaTarihi).ToList();
                    break;
                default:
                    siralanmis = tamListe.OrderByDescending(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
                    break;
            }

            GeriBildirimTalepModel secili = null;
            if (id.HasValue)
                secili = siralanmis.FirstOrDefault(x => x.Id == id.Value);
            if (secili == null)
                secili = siralanmis.FirstOrDefault();

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (secili != null && id.HasValue)
            {
                var ix = siralanmis.FindIndex(x => x.Id == secili.Id);
                if (ix >= 0)
                    sf = PersonelSayfalamaHelper.SayfaForOneBasedIndex(ix, model.SayfaBoyutu);
            }
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "GeriBildirimler", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Kayitlar = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.SeciliKayit = secili;
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "GeriBildirimler", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.GeriBildirimYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GeriBildirimGuncelle(int id, byte durum, byte oncelik, string personelNotu, string cevap, int? atananPersonelId)
        {
            if (durum > 3 || oncelik < 1 || oncelik > 3)
            {
                TempData["PersonelMesaj"] = "Geri bildirim degerleri gecerli degil.";
                return RedirectToAction("GeriBildirimler", new { id = id });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!GeriBildirimTablosuVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Geri bildirim tablosu bulunamadı.";
                    return RedirectToAction("Index");
                }

                using (var cmd = new SqlCommand(@"UPDATE dbo.GeriBildirimTalep
SET Durum = @durum,
    Oncelik = @oncelik,
    PersonelNotu = @personelNotu,
    Cevap = @cevap,
    AtananPersonelId = @atanan,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@durum", durum);
                    cmd.Parameters.AddWithValue("@oncelik", oncelik);
                    cmd.Parameters.AddWithValue("@personelNotu", string.IsNullOrWhiteSpace(personelNotu) ? (object)DBNull.Value : personelNotu.Trim());
                    cmd.Parameters.AddWithValue("@cevap", string.IsNullOrWhiteSpace(cevap) ? (object)DBNull.Value : cevap.Trim());
                    cmd.Parameters.AddWithValue("@atanan", atananPersonelId.HasValue ? (object)atananPersonelId.Value : (Session["UserId"] ?? (object)DBNull.Value));
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["PersonelMesaj"] = "Geri bildirim kaydi güncellendi.";
            return RedirectToAction("GeriBildirimler", new { id = id });
        }

        [AuthorizePersonel]
        [HttpGet]
        public ActionResult Cikis()
        {
            Session.Clear();
            Session.Abandon();
            return RedirectToAction("Giris");
        }

        private PersonelDashboardViewModel BuildDashboardModel()
        {
            var model = new PersonelDashboardViewModel();
            model.Basvurular = GetKurumBasvurulari();
            model.KursOnaylari = GetKursOnaylariInternal();
            model.Destekler = GetDestekTalepleriInternal();
            model.GeriBildirimler = GetGeriBildirimTalepleriInternal();

            model.BekleyenBasvurular = model.Basvurular.Where(x => x.OnayDurumu == 0).Take(8).ToList();
            model.SonIslenenBasvurular = model.Basvurular.Where(x => x.OnayDurumu != 0).OrderByDescending(x => x.SonIslemTarihi ?? x.BasvuruTarihi).Take(6).ToList();
            model.BekleyenKursOnaylari = model.KursOnaylari.Where(x => x.Durum == 0).Take(6).ToList();
            model.AcikDestekKayitlari = model.Destekler.Where(x => x.Durum != 2).Take(6).ToList();
            model.AcikGeriBildirimKayitlari = model.GeriBildirimler.Where(x => x.Durum == 0 || x.Durum == 1).OrderByDescending(x => x.OlusturmaTarihi).Take(6).ToList();
            model.BekleyenKurumSayisi = model.Basvurular.Count(x => x.OnayDurumu == 0);
            model.BekleyenKursSayisi = model.KursOnaylari.Count(x => x.Durum == 0);
            model.AcikDestekSayisi = model.Destekler.Count(x => x.Durum != 2);
            model.OnayliKurumSayisi = model.Basvurular.Count(x => x.OnayDurumu == 1);
            model.YeniGeriBildirimSayisi = model.GeriBildirimler.Count(x => x.Durum == 0);
            model.BugGeriBildirimSayisi = model.GeriBildirimler.Count(x => x.Tip == 1);
            model.IncelenenGeriBildirimSayisi = model.GeriBildirimler.Count(x => x.Durum == 1);
            model.YuksekOncelikGeriBildirimSayisi = model.GeriBildirimler.Count(x => x.Oncelik == 3);

            var aktiviteler = new List<DashboardActivityModel>();
            aktiviteler.AddRange(model.SonIslenenBasvurular.Select(x => new DashboardActivityModel
            {
                Baslik = x.Ad,
                Tip = "Kurum Başvurusu",
                Aciklama = string.IsNullOrWhiteSpace(x.SonIslemNotu) ? GetKurumDurumText(x.OnayDurumu) : x.SonIslemNotu,
                IslemYapanAd = x.SonIslemYapanAd,
                Tarih = x.SonIslemTarihi ?? x.BasvuruTarihi,
                Durum = GetKurumDurumText(x.OnayDurumu)
            }));

            aktiviteler.AddRange(model.KursOnaylari.Where(x => x.IslemTarihi.HasValue).OrderByDescending(x => x.IslemTarihi).Take(6).Select(x => new DashboardActivityModel
            {
                Baslik = x.KursAd,
                Tip = "Kurs Moderasyonu",
                Aciklama = string.IsNullOrWhiteSpace(x.Aciklama) ? GetKursOnayDurumText(x.Durum) : x.Aciklama,
                IslemYapanAd = x.IslemYapanAd,
                Tarih = x.IslemTarihi.Value,
                Durum = GetKursOnayDurumText(x.Durum)
            }));

            aktiviteler.AddRange(model.Destekler.Where(x => x.GuncellemeTarihi.HasValue).OrderByDescending(x => x.GuncellemeTarihi).Take(6).Select(x => new DashboardActivityModel
            {
                Baslik = x.Baslik,
                Tip = "Destek Talebi",
                Aciklama = string.IsNullOrWhiteSpace(x.Cevap) ? GetDestekDurumText(x.Durum) : x.Cevap,
                IslemYapanAd = x.AtananEmail,
                Tarih = x.GuncellemeTarihi.Value,
                Durum = GetDestekDurumText(x.Durum)
            }));

            aktiviteler.AddRange(model.GeriBildirimler
                .Where(x => x.GuncellemeTarihi.HasValue || x.OlusturmaTarihi > DateTime.UtcNow.AddDays(-14))
                .OrderByDescending(x => x.GuncellemeTarihi ?? x.OlusturmaTarihi)
                .Take(6)
                .Select(x => new DashboardActivityModel
                {
                    Baslik = x.Baslik,
                    Tip = "Geri Bildirim",
                    Aciklama = string.IsNullOrWhiteSpace(x.Cevap) ? (string.IsNullOrWhiteSpace(x.PersonelNotu) ? x.Icerik : x.PersonelNotu) : x.Cevap,
                    IslemYapanAd = string.IsNullOrWhiteSpace(x.AtananPersonelAd) ? x.GonderenAdSoyad : x.AtananPersonelAd,
                    Tarih = x.GuncellemeTarihi ?? x.OlusturmaTarihi,
                    Durum = GetGeriBildirimDurumText(x.Durum)
                }));

            model.SonAktiviteler = aktiviteler.OrderByDescending(x => x.Tarih).Take(10).ToList();

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (VitrinKampanyaHelper.TabloVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.KursVitrinKampanya WHERE Alan=@alan AND Durum=@bekleme", conn))
                    {
                        cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                        cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                        model.BekleyenSliderVitrinSayisi = Convert.ToInt32(cmd.ExecuteScalar());
                    }
                }
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!IlanTablosuVarMi(conn))
                    return model;

                model.PlatformIlanOzetHazir = true;
                var tas = IlanTaslakMiKolonuVarMi(conn);
                var sil = IlanSilindiMiKolonuVarMi(conn);
                var sql = "SELECT " +
                          "ISNULL(" + (tas ? "SUM(CASE WHEN ISNULL(TaslakMi,0)=1 THEN 1 ELSE 0 END)" : "CAST(0 AS INT)") + ", 0), " +
                          "ISNULL(" + (sil ? "SUM(CASE WHEN ISNULL(SilindiMi,0)=1 THEN 1 ELSE 0 END)" : "CAST(0 AS INT)") + ", 0) " +
                          "FROM dbo.Ilan";
                using (var cmd = new SqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        model.PlatformTaslakIlanSayisi = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
                        model.PlatformSilinmisIlanSayisi = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                    }
                }
            }

            return model;
        }

        private List<KurumBasvuruModel> GetKurumBasvurulari()
        {
            var list = new List<KurumBasvuruModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"SELECT k.Id, k.Ad, k.VergiNo, k.Email, k.Telefon, k.Adres, k.Aciklama, k.OnayDurumu, k.BasvuruTarihi,
ln.NotMetni, ln.OlusturmaTarihi, ISNULL(lu.Ad + ' ' + lu.Soyad, '-') AS SonIslemYapanAd,
ISNULL((SELECT COUNT(1) FROM dbo.Kurs kk WHERE kk.KurumId = k.Id), 0) AS KursSayisi,
ISNULL((SELECT TOP 1 CAST(u.Aktif AS INT) FROM dbo.Kullanici u WHERE u.KurumId = k.Id AND u.Rol = 1 ORDER BY u.Id DESC), 1) AS HesapAktif
FROM dbo.Kurum k
OUTER APPLY (
    SELECT TOP 1 n.NotMetni, n.OlusturmaTarihi, n.YazanKullaniciId
    FROM dbo.KurumDenetimNotu n
    WHERE n.KurumId = k.Id
    ORDER BY n.OlusturmaTarihi DESC
) ln
LEFT JOIN dbo.Kullanici lu ON lu.Id = ln.YazanKullaniciId
ORDER BY CASE WHEN k.OnayDurumu = 0 THEN 0 ELSE 1 END, k.BasvuruTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var adres = r.IsDBNull(5) ? null : r.GetString(5);
                        list.Add(new KurumBasvuruModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            VergiNo = r.IsDBNull(2) ? null : r.GetString(2),
                            Email = r.GetString(3),
                            Telefon = r.IsDBNull(4) ? null : r.GetString(4),
                            Adres = adres,
                            Aciklama = r.IsDBNull(6) ? null : r.GetString(6),
                            OnayDurumu = r.GetByte(7),
                            BasvuruTarihi = r.GetDateTime(8),
                            SonIslemNotu = r.IsDBNull(9) ? null : r.GetString(9),
                            SonIslemTarihi = r.IsDBNull(10) ? (DateTime?)null : r.GetDateTime(10),
                            SonIslemYapanAd = r.IsDBNull(11) ? null : r.GetString(11),
                            KursSayisi = Convert.ToInt32(r.GetValue(12)),
                            HesapAktif = Convert.ToInt32(r.GetValue(13)) == 1,
                            Sehir = ExtractSehir(adres)
                        });
                    }
                }
            }

            return list;
        }

        private List<KursOnayModel> GetKursOnaylariInternal()
        {
            var list = new List<KursOnayModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                using (var cmd = new SqlCommand(@"SELECT ko.Id, ko.KursId, k.Ad, " + kursSlugSel + @", ku.Ad, ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi,
k.KisaAciklama, k.Fiyat, ku.Email, ISNULL(p.Ad + ' ' + p.Soyad, '-') AS IslemYapanAd
FROM dbo.KursYayinOnayi ko
INNER JOIN dbo.Kurs k ON k.Id = ko.KursId
INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
LEFT JOIN dbo.Kullanici p ON p.Id = ko.IslemYapanKullaniciId
ORDER BY CASE WHEN ko.Durum = 0 THEN 0 ELSE 1 END, ko.TalepTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KursOnayModel
                        {
                            Id = r.GetInt32(0),
                            KursId = r.GetInt32(1),
                            KursAd = r.GetString(2),
                            KursSlug = r.IsDBNull(3) ? null : r.GetString(3),
                            KurumAd = r.GetString(4),
                            Durum = r.GetByte(5),
                            Aciklama = r.IsDBNull(6) ? null : r.GetString(6),
                            TalepTarihi = r.GetDateTime(7),
                            IslemTarihi = r.IsDBNull(8) ? (DateTime?)null : r.GetDateTime(8),
                            KursOzeti = r.IsDBNull(9) ? null : r.GetString(9),
                            Fiyat = r.GetDecimal(10),
                            KurumEmail = r.GetString(11),
                            IslemYapanAd = r.IsDBNull(12) ? null : r.GetString(12)
                        });
                    }
                }
            }

            return list;
        }

        private List<KursYonetimModel> GetKursYonetimList()
        {
            var list = new List<KursYonetimModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var slugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                var sql = @"SELECT k.Id, k.Ad, k.Fiyat, k.Aktif, k.OlusturmaTarihi, ku.Id, ku.Ad, " + slugSel + @", k.KisaAciklama, k.Online,
son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi, ISNULL(p.Ad + ' ' + p.Soyad, '-') AS IslemYapanAd
FROM dbo.Kurs k
INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi, ko.IslemYapanKullaniciId
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
LEFT JOIN dbo.Kullanici p ON p.Id = son.IslemYapanKullaniciId
ORDER BY k.OlusturmaTarihi DESC";
                using (var cmd = new SqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KursYonetimModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Fiyat = r.GetDecimal(2),
                            Aktif = !r.IsDBNull(3) && r.GetBoolean(3),
                            OlusturmaTarihi = r.GetDateTime(4),
                            KurumId = r.GetInt32(5),
                            KurumAd = r.GetString(6),
                            KursSlug = r.IsDBNull(7) ? null : r.GetString(7),
                            KisaAciklama = r.IsDBNull(8) ? null : r.GetString(8),
                            Online = !r.IsDBNull(9) && r.GetBoolean(9),
                            SonOnayDurumu = r.IsDBNull(10) ? (byte?)null : r.GetByte(10),
                            SonOnayNotu = r.IsDBNull(11) ? null : r.GetString(11),
                            TalepTarihi = r.IsDBNull(12) ? (DateTime?)null : r.GetDateTime(12),
                            IslemTarihi = r.IsDBNull(13) ? (DateTime?)null : r.GetDateTime(13),
                            SonIslemYapanAd = r.IsDBNull(14) ? null : r.GetString(14)
                        });
                    }
                }
            }

            return list;
        }

        private List<SelectListItem> GetKurumlarForKursFiltresi()
        {
            var list = new List<SelectListItem>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"SELECT DISTINCT ku.Id, ku.Ad
FROM dbo.Kurs k
INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
ORDER BY ku.Ad", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new SelectListItem
                        {
                            Value = r.GetInt32(0).ToString(),
                            Text = r.GetString(1)
                        });
                    }
                }
            }

            return list;
        }

        private List<PersonelModel> GetPersonellerInternal()
        {
            var list = new List<PersonelModel>();
            var rolMap = new Dictionary<int, List<RolModel>>();
            var tam = PersonelHiyerarsiHelper.IsTamYetkili(Session);
            var uid = PersonelHiyerarsiHelper.CurrentUserId(Session) ?? 0;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand(@"
;WITH Agac AS (
    SELECT Id FROM dbo.Kullanici WHERE Id = @uid
    UNION ALL
    SELECT k.Id FROM dbo.Kullanici k INNER JOIN Agac a ON k.UstKullaniciId = a.Id WHERE k.Rol IN (2, 3)
)
SELECT k.Id, k.Ad, k.Soyad, k.Email, k.Rol, k.Aktif, k.KayitTarihi, k.SonGirisTarihi, k.UstKullaniciId,
    LTRIM(RTRIM(ISNULL(ust.Ad, N'') + N' ' + ISNULL(ust.Soyad, N''))) AS UstAdSoyad
FROM dbo.Kullanici k
LEFT JOIN dbo.Kullanici ust ON ust.Id = k.UstKullaniciId
WHERE k.Rol IN (2, 3)
  AND (
    @tam = 1
    OR (
      k.Id IN (SELECT Id FROM Agac)
      AND NOT (
        k.Rol >= 3
        OR EXISTS (
          SELECT 1 FROM dbo.KullaniciRol kr
          INNER JOIN dbo.Rol r ON r.Id = kr.RolId
          WHERE kr.KullaniciId = k.Id AND kr.Aktif = 1 AND LOWER(r.Kod) = N'admin'
        )
      )
    )
  )
ORDER BY k.Rol DESC, k.Ad, k.Soyad", conn))
                {
                    cmd.Parameters.AddWithValue("@tam", tam);
                    cmd.Parameters.AddWithValue("@uid", uid);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var personel = new PersonelModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                Soyad = r.GetString(2),
                                Email = r.GetString(3),
                                Rol = r.GetByte(4),
                                Aktif = r.GetBoolean(5),
                                KayitTarihi = r.GetDateTime(6),
                                SonGirisTarihi = r.IsDBNull(7) ? (DateTime?)null : r.GetDateTime(7),
                                UstKullaniciId = r.IsDBNull(8) ? (int?)null : r.GetInt32(8),
                                UstAdSoyad = r.IsDBNull(9) ? null : r.GetString(9)
                            };
                            list.Add(personel);
                            rolMap[personel.Id] = new List<RolModel>();
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT kr.KullaniciId, r.Id, r.Kod, r.Ad, r.Aciklama, r.SistemSablonu, kr.AtamaTarihi
FROM dbo.KullaniciRol kr
INNER JOIN dbo.Rol r ON r.Id = kr.RolId
WHERE kr.Aktif = 1 AND kr.KullaniciId IN (SELECT Id FROM dbo.Kullanici WHERE Rol IN (2,3))", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var kullaniciId = r.GetInt32(0);
                        if (!rolMap.ContainsKey(kullaniciId)) continue;

                        rolMap[kullaniciId].Add(new RolModel
                        {
                            Id = r.GetInt32(1),
                            Kod = r.GetString(2),
                            Ad = r.GetString(3),
                            Aciklama = r.IsDBNull(4) ? null : r.GetString(4),
                            SistemSablonu = r.GetBoolean(5),
                            AtamaTarihi = r.GetDateTime(6)
                        });
                    }
                }
            }

            foreach (var item in list)
            {
                if (rolMap.ContainsKey(item.Id))
                {
                    item.AtanmisRoller = rolMap[item.Id];
                }
            }

            return list;
        }

        private List<RolModel> GetTumRoller(bool sadeceAktif = true)
        {
            var list = new List<RolModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"
SELECT
    r.Id,
    r.Kod,
    r.Ad,
    r.Aciklama,
    r.SistemSablonu,
    r.Aktif,
    ISNULL((SELECT COUNT(1) FROM dbo.RolYetki ry WHERE ry.RolId = r.Id), 0) AS YetkiSayisi,
    ISNULL((SELECT COUNT(1) FROM dbo.KullaniciRol kr WHERE kr.RolId = r.Id AND kr.Aktif = 1), 0) AS AtananKullaniciSayisi
FROM dbo.Rol r
WHERE (@sadeceAktif = 0 OR r.Aktif = 1)
ORDER BY r.Aktif DESC, r.Ad", conn))
                {
                    cmd.Parameters.AddWithValue("@sadeceAktif", sadeceAktif);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new RolModel
                            {
                                Id = r.GetInt32(0),
                                Kod = r.GetString(1),
                                Ad = r.GetString(2),
                                Aciklama = r.IsDBNull(3) ? null : r.GetString(3),
                                SistemSablonu = r.GetBoolean(4),
                                Aktif = r.GetBoolean(5),
                                YetkiSayisi = Convert.ToInt32(r.GetValue(6)),
                                AtananKullaniciSayisi = Convert.ToInt32(r.GetValue(7))
                            });
                        }
                    }
                }
            }

            return list;
        }

        private RolDetayViewModel BuildRolDetayModel(int id)
        {
            var model = new RolDetayViewModel();
            model.Rol = GetTumRoller(false).FirstOrDefault(x => x.Id == id);
            if (model.Rol == null)
            {
                throw new HttpException(404, "Rol bulunamadı.");
            }

            var seciliYetkiler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand("SELECT YetkiKodu FROM dbo.RolYetki WHERE RolId=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            seciliYetkiler.Add(r.GetString(0));
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT TOP 20 k.Id, k.Ad, k.Soyad, k.Email
FROM dbo.KullaniciRol kr
INNER JOIN dbo.Kullanici k ON k.Id = kr.KullaniciId
WHERE kr.RolId=@id AND kr.Aktif = 1
ORDER BY k.Ad, k.Soyad", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.AtananPersoneller.Add(new PersonelModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                Soyad = r.GetString(2),
                                Email = r.GetString(3)
                            });
                        }
                    }
                }
            }

            model.Moduller = PersonelIzinKatalogu.Moduller
                .OrderBy(x => x.Sira)
                .Select(modul => new RolModulYetkiGrubu
                {
                    ModulKod = modul.Kod,
                    ModulAd = modul.Ad,
                    ModulAciklama = modul.Aciklama,
                    Yetkiler = PersonelIzinKatalogu.GetYetkilerByModul(modul.Kod)
                        .Select(yetki => new RolYetkiSecimModel
                        {
                            Kod = yetki.Kod,
                            Ad = yetki.Ad,
                            Aciklama = yetki.Aciklama,
                            OzelAksiyon = yetki.OzelAksiyon,
                            Secili = seciliYetkiler.Contains(yetki.Kod)
                        }).ToList()
                }).ToList();

            model.ToplamYetki = model.Moduller.Sum(x => x.Yetkiler.Count(y => y.Secili));

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KullaniciRol WHERE RolId=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    model.ToplamAtananPersonel = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }

            return model;
        }

        private static bool TryGetRolSilmeEngeli(SqlConnection conn, int rolId, out string mesaj, out bool rolBulunamadi)
        {
            mesaj = null;
            rolBulunamadi = false;
            string kod = null;
            var sistemSablonu = false;
            using (var cmd = new SqlCommand("SELECT Kod, SistemSablonu FROM dbo.Rol WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", rolId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                    {
                        mesaj = "Rol bulunamadı.";
                        rolBulunamadi = true;
                        return true;
                    }

                    kod = r.IsDBNull(0) ? null : r.GetString(0);
                    sistemSablonu = r.GetBoolean(1);
                }
            }

            if (string.Equals(kod, "admin", StringComparison.OrdinalIgnoreCase))
            {
                mesaj = "Sistem admin rolü silinemez.";
                return true;
            }

            if (sistemSablonu)
            {
                mesaj = "Sistem rolleri silinemez. İsterseniz rolü pasife alabilirsiniz.";
                return true;
            }

            return false;
        }

        private static string GetRolAd(SqlConnection conn, int rolId)
        {
            using (var cmd = new SqlCommand("SELECT Ad FROM dbo.Rol WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", rolId);
                return cmd.ExecuteScalar() as string;
            }
        }

        private List<PersonelYetkiOzetModel> GetPersonelEfektifYetkiOzeti(int kullaniciId)
        {
            var yetkiler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"SELECT DISTINCT ry.YetkiKodu
FROM dbo.KullaniciRol kr
INNER JOIN dbo.RolYetki ry ON ry.RolId = kr.RolId
WHERE kr.KullaniciId = @id AND kr.Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            yetkiler.Add(r.GetString(0));
                        }
                    }
                }
            }

            return PersonelIzinKatalogu.Moduller
                .OrderBy(x => x.Sira)
                .Select(modul => new PersonelYetkiOzetModel
                {
                    ModulKod = modul.Kod,
                    ModulAd = modul.Ad,
                    Yetkiler = PersonelIzinKatalogu.GetYetkilerByModul(modul.Kod)
                        .Where(x => yetkiler.Contains(x.Kod))
                        .Select(x => x.Ad)
                        .ToList()
                })
                .Where(x => x.Yetkiler.Count > 0)
                .ToList();
        }

        private string BuildUniqueRoleCode(SqlConnection conn, string ad)
        {
            var baseCode = SlugifyRoleName(ad);
            if (string.IsNullOrWhiteSpace(baseCode))
            {
                baseCode = "rol";
            }

            var code = baseCode;
            var sayac = 2;

            while (true)
            {
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Rol WHERE Kod=@kod", conn))
                {
                    cmd.Parameters.AddWithValue("@kod", code);
                    if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
                    {
                        return code;
                    }
                }

                code = baseCode + "_" + sayac;
                sayac++;
            }
        }

        private string SlugifyRoleName(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            var normalized = input.Trim().ToLowerInvariant()
                .Replace("ç", "c")
                .Replace("ğ", "g")
                .Replace("ı", "i")
                .Replace("ö", "o")
                .Replace("ş", "s")
                .Replace("ü", "u");

            var chars = normalized.Select(ch =>
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) return ch;
                return '_';
            }).ToArray();

            var result = new string(chars);
            while (result.Contains("__")) result = result.Replace("__", "_");
            return result.Trim('_');
        }

        private List<OgrenciModel> GetOgrencilerInternal()
        {
            var list = new List<OgrenciModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"SELECT k.Id, k.Ad, k.Soyad, k.Email, k.Aktif, COUNT(ok.Id) AS KursSayisi
FROM dbo.Kullanici k
LEFT JOIN dbo.OgrenciKurs ok ON ok.KullaniciId = k.Id
WHERE k.Rol = 0
GROUP BY k.Id, k.Ad, k.Soyad, k.Email, k.Aktif", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new OgrenciModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Soyad = r.GetString(2),
                            Email = r.GetString(3),
                            Aktif = r.GetBoolean(4),
                            KursSayisi = Convert.ToInt32(r.GetValue(5))
                        });
                    }
                }
            }

            return list;
        }

        private List<OdemeModel> GetOdemelerInternal(int? kursId = null)
        {
            var list = new List<OdemeModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var sql = @"SELECT s.Id, u.Email, s.ToplamTutar, s.Durum, s.OdemeYontemi, s.OdemeTarihi, s.OlusturmaTarihi
FROM dbo.Siparis s
INNER JOIN dbo.Kullanici u ON u.Id = s.KullaniciId";
                if (kursId.HasValue)
                    sql += @" WHERE EXISTS (SELECT 1 FROM dbo.SiparisKalem sk WHERE sk.SiparisId = s.Id AND sk.KursId = @kursId)";
                sql += " ORDER BY s.OlusturmaTarihi DESC";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    if (kursId.HasValue)
                        cmd.Parameters.AddWithValue("@kursId", kursId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new OdemeModel
                            {
                                Id = r.GetInt32(0),
                                KullaniciEmail = r.GetString(1),
                                ToplamTutar = r.GetDecimal(2),
                                Durum = r.GetByte(3),
                                OdemeYontemi = r.IsDBNull(4) ? null : r.GetString(4),
                                OdemeTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5),
                                OlusturmaTarihi = r.GetDateTime(6)
                            });
                        }
                    }
                }
            }

            return list;
        }

        private List<DestekTalepModel> GetDestekTalepleriInternal()
        {
            var list = new List<DestekTalepModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"SELECT d.Id, d.Baslik, d.Icerik, d.Durum, d.OlusturmaTarihi, d.GuncellemeTarihi, d.Cevap,
ISNULL(a.Email, '-') AS AcanEmail,
ISNULL(p.Email, '-') AS AtananEmail,
ISNULL(d.AtananKullaniciId, 0),
CASE WHEN d.GonderenRol IS NOT NULL AND d.GonderenRol < 9 THEN d.GonderenRol ELSE ISNULL(a.Rol, 9) END,
ISNULL(d.TalepKategori, N''),
ISNULL(d.HazirBaslik, N''),
ISNULL(d.KaynakUrl, N''),
ISNULL(d.AcanKullaniciId, 0),
ISNULL(a.KurumId, 0)
FROM dbo.DestekTalep d
LEFT JOIN dbo.Kullanici a ON a.Id = d.AcanKullaniciId
LEFT JOIN dbo.Kullanici p ON p.Id = d.AtananKullaniciId
ORDER BY CASE WHEN d.Durum = 0 THEN 0 WHEN d.Durum = 1 THEN 1 ELSE 2 END, d.OlusturmaTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new DestekTalepModel
                        {
                            Id = r.GetInt32(0),
                            Baslik = r.GetString(1),
                            Icerik = r.GetString(2),
                            Durum = r.GetByte(3),
                            OlusturmaTarihi = r.GetDateTime(4),
                            GuncellemeTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5),
                            Cevap = r.IsDBNull(6) ? null : r.GetString(6),
                            AcanEmail = r.GetString(7),
                            AtananEmail = r.GetString(8),
                            AtananKullaniciId = Convert.ToInt32(r.GetValue(9)),
                            GonderenRol = r.IsDBNull(10) ? (byte)9 : r.GetByte(10),
                            TalepKategori = r.IsDBNull(11) ? null : r.GetString(11),
                            HazirBaslik = r.IsDBNull(12) ? null : r.GetString(12),
                            KaynakUrl = r.IsDBNull(13) ? null : r.GetString(13),
                            AcanKullaniciId = Convert.ToInt32(r.GetValue(14)),
                            AcanKurumId = Convert.ToInt32(r.GetValue(15))
                        });
                    }
                }
            }

            return list;
        }

        private List<GeriBildirimTalepModel> GetGeriBildirimTalepleriInternal()
        {
            var list = new List<GeriBildirimTalepModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!GeriBildirimTablosuVarMi(conn))
                {
                    return list;
                }

                using (var cmd = new SqlCommand(@"SELECT g.Id, g.Tip, g.Baslik, g.Icerik, g.GonderenKullaniciId, g.GonderenRol,
g.GonderenAdSoyad, g.GonderenEmail, g.GonderenTelefon, g.KaynakSayfa, g.KaynakUrl, g.Durum, g.Oncelik,
g.AtananPersonelId, g.PersonelNotu, g.Cevap, g.OlusturmaTarihi, g.GuncellemeTarihi,
ISNULL(p.Ad + ' ' + p.Soyad, '') AS AtananPersonelAd
FROM dbo.GeriBildirimTalep g
LEFT JOIN dbo.Kullanici p ON p.Id = g.AtananPersonelId
ORDER BY
    CASE WHEN g.Durum = 0 THEN 0 WHEN g.Durum = 1 THEN 1 WHEN g.Oncelik = 3 THEN 2 ELSE 3 END,
    g.OlusturmaTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new GeriBildirimTalepModel
                        {
                            Id = r.GetInt32(0),
                            Tip = r.GetByte(1),
                            Baslik = r.GetString(2),
                            Icerik = r.GetString(3),
                            GonderenKullaniciId = r.IsDBNull(4) ? (int?)null : r.GetInt32(4),
                            GonderenRol = r.IsDBNull(5) ? (byte)9 : r.GetByte(5),
                            GonderenAdSoyad = r.IsDBNull(6) ? null : r.GetString(6),
                            GonderenEmail = r.IsDBNull(7) ? null : r.GetString(7),
                            GonderenTelefon = r.IsDBNull(8) ? null : r.GetString(8),
                            KaynakSayfa = r.IsDBNull(9) ? null : r.GetString(9),
                            KaynakUrl = r.IsDBNull(10) ? null : r.GetString(10),
                            Durum = r.GetByte(11),
                            Oncelik = r.IsDBNull(12) ? (byte)1 : r.GetByte(12),
                            AtananPersonelId = r.IsDBNull(13) ? (int?)null : r.GetInt32(13),
                            PersonelNotu = r.IsDBNull(14) ? null : r.GetString(14),
                            Cevap = r.IsDBNull(15) ? null : r.GetString(15),
                            OlusturmaTarihi = r.GetDateTime(16),
                            GuncellemeTarihi = r.IsDBNull(17) ? (DateTime?)null : r.GetDateTime(17),
                            AtananPersonelAd = r.IsDBNull(18) ? null : r.GetString(18)
                        });
                    }
                }
            }

            return list;
        }

        private bool GeriBildirimTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.GeriBildirimTalep', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private void AddKurumNot(SqlConnection conn, int kurumId, string notMetni)
        {
            using (var cmd = new SqlCommand("INSERT INTO dbo.KurumDenetimNotu (KurumId, YazanKullaniciId, NotMetni) VALUES (@kurumId, @userId, @notMetni)", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                cmd.Parameters.AddWithValue("@userId", (int)Session["UserId"]);
                cmd.Parameters.AddWithValue("@notMetni", notMetni);
                cmd.ExecuteNonQuery();
            }
        }

        private string BuildKurumAksiyonNotu(string baslik, string aciklama)
        {
            if (string.IsNullOrWhiteSpace(aciklama))
            {
                return baslik + ".";
            }

            return baslik + ". Not: " + aciklama.Trim();
        }

        private string ExtractSehir(string adres)
        {
            if (string.IsNullOrWhiteSpace(adres)) return "Belirtilmemiş";

            var parts = adres.Split(',');
            return parts[parts.Length - 1].Trim();
        }

        private string GetKurumDurumText(byte durum)
        {
            if (durum == 1) return "Onaylandı";
            if (durum == 2) return "Reddedildi";
            return "Beklemede";
        }

        private string GetKursOnayDurumText(byte durum)
        {
            if (durum == 1) return "Onaylandı";
            if (durum == 2) return "Reddedildi";
            return "Beklemede";
        }

        private string GetOdemeDurumText(byte durum)
        {
            if (durum == 1) return "Ödendi";
            if (durum == 2) return "İptal";
            if (durum == 3) return "İade";
            return "Beklemede";
        }

        private string GetDestekDurumText(byte durum)
        {
            if (durum == 1) return "İşlemde";
            if (durum == 2) return "Kapalı";
            return "Açık";
        }

        private string GetGeriBildirimDurumText(byte durum)
        {
            if (durum == 1) return "Inceleniyor";
            if (durum == 2) return "Cozuldu";
            if (durum == 3) return "Kapatildi";
            return "Yeni";
        }

        private string GetGeriBildirimTipText(byte tip)
        {
            if (tip == 1) return "Bug";
            if (tip == 2) return "Istek";
            if (tip == 3) return "Oneri";
            if (tip == 4) return "Sikayet";
            return "Geri Bildirim";
        }

        private string GetGeriBildirimRolText(byte rol)
        {
            if (rol == 0) return "Ogrenci";
            if (rol == 1) return "Kurum";
            if (rol == 2 || rol == 3) return "Personel";
            return "Misafir";
        }

        private string GetGeriBildirimOncelikText(byte oncelik)
        {
            if (oncelik == 3) return "Yuksek";
            if (oncelik == 2) return "Orta";
            return "Normal";
        }

        private static bool UrunTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.Urun', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool IlanTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.Ilan', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool KurumUrunYetkiTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KurumUrunYetki', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool UrunSilindiMiKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Urun', N'SilindiMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool IlanSilindiMiKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'SilindiMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool IlanTaslakMiKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'TaslakMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool UrunKategoriTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.UrunKategori', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool UrunKurumIcinNotKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Urun', N'KurumIcinNot')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static List<int> NormalizeKategoriIds(SqlConnection conn, IEnumerable<int> kategoriIds)
        {
            var normalized = new List<int>();
            var seen = new HashSet<int>();
            foreach (var kategoriId in kategoriIds ?? Enumerable.Empty<int>())
            {
                if (kategoriId <= 0 || !seen.Add(kategoriId)) continue;
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Kategori WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kategoriId);
                    if (Convert.ToInt32(cmd.ExecuteScalar()) > 0) normalized.Add(kategoriId);
                }
            }
            return normalized;
        }

        private static int ResolveAnaKategoriId(SqlConnection conn, IEnumerable<int> kategoriIds, int fallbackKategoriId = 1)
        {
            var normalized = (kategoriIds ?? Enumerable.Empty<int>()).Distinct().ToList();
            if (normalized.Count == 0) return fallbackKategoriId;

            var depth = new Dictionary<int, int>();
            foreach (var kid in normalized)
            {
                var d = 0;
                int? cur = kid;
                var guard = 0;
                while (cur.HasValue && guard++ < 12)
                {
                    using (var cmd = new SqlCommand("SELECT UstKategoriId FROM dbo.Kategori WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", cur.Value);
                        var o = cmd.ExecuteScalar();
                        if (o == null || o is DBNull) break;
                        cur = Convert.ToInt32(o);
                        d++;
                    }
                }
                depth[kid] = d;
            }
            return depth.OrderBy(k => k.Value).ThenBy(k => k.Key).First().Key;
        }

        private static void SyncUrunKategoriler(SqlConnection conn, int urunId, IEnumerable<int> kategoriIds)
        {
            if (!UrunKategoriTablosuVarMi(conn)) return;

            using (var del = new SqlCommand("DELETE FROM dbo.UrunKategori WHERE UrunId=@urunId", conn))
            {
                del.Parameters.AddWithValue("@urunId", urunId);
                del.ExecuteNonQuery();
            }

            foreach (var kid in (kategoriIds ?? Enumerable.Empty<int>()).Distinct())
            {
                using (var ins = new SqlCommand("INSERT INTO dbo.UrunKategori (UrunId, KategoriId) VALUES (@urunId, @kategoriId)", conn))
                {
                    ins.Parameters.AddWithValue("@urunId", urunId);
                    ins.Parameters.AddWithValue("@kategoriId", kid);
                    ins.ExecuteNonQuery();
                }
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimi)]
        public ActionResult Urunler(string q, int? kategoriId, int? sayfa, int? sayfaBoyutu, string siralama)
        {
            SetYetkiViewBags("Urun katalogu", "Ürünleri arayın, kategoriye göre süzün ve kurum yetkilerini yönetin.");
            var model = new PersonelUrunListViewModel();
            model.AramaMetni = (q ?? string.Empty).Trim();
            model.KategoriId = kategoriId;
            model.Siralama = string.IsNullOrWhiteSpace(siralama) ? "olusturma_desc" : siralama.Trim().ToLowerInvariant();
            model.SayfaBoyutu = PersonelSayfalamaHelper.NormalizeSayfaBoyutu(sayfaBoyutu);

            var hamListe = new List<PersonelUrunModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!UrunTablosuVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Yeni ürün-ılan yapisi için App_Data/024_Personel_Tabanli_Ürün_İlan.sql scriptini çalıştırin.";
                    return View(model);
                }

                var urunKategoriHazir = UrunKategoriTablosuVarMi(conn);
                var kategoriSelect = urunKategoriHazir
                    ? @"ISNULL(NULLIF(STUFF((
            SELECT N', ' + k2.Ad
            FROM dbo.UrunKategori uk2
            INNER JOIN dbo.Kategori k2 ON k2.Id = uk2.KategoriId
            WHERE uk2.UrunId = u.Id
            ORDER BY k2.Ad
            FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 2, N''), N''), ISNULL(k.Ad, N'Kategori'))"
                    : "ISNULL(k.Ad, N'Kategori')";

                var ilanCt = "(SELECT COUNT(1) FROM dbo.Ilan i WHERE i.UrunId = u.Id AND i.Aktif = 1";
                if (IlanSilindiMiKolonuVarMi(conn)) ilanCt += " AND ISNULL(i.SilindiMi,0)=0";
                ilanCt += ")";
                var urunSilWhere = UrunSilindiMiKolonuVarMi(conn) ? " WHERE ISNULL(u.SilindiMi,0)=0 " : "";

                using (var cmd = new SqlCommand(@"
SELECT u.Id, u.Ad, ISNULL(u.Slug, N''), ISNULL(u.KisaAciklama, N''), u.KategoriId, " + kategoriSelect + @",
       ISNULL(u.VarsayilanFiyat, 0), u.Online, u.Aktif,
       ISNULL((SELECT COUNT(1) FROM dbo.KurumUrunYetki ky WHERE ky.UrunId = u.Id AND ky.Aktif = 1), 0) AS KurumSayisi,
       ISNULL(" + ilanCt + @", 0) AS AktifIlanSayisi
FROM dbo.Urun u
LEFT JOIN dbo.Kategori k ON k.Id = u.KategoriId
" + urunSilWhere + @"
ORDER BY u.OlusturmaTarihi DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        hamListe.Add(new PersonelUrunModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.GetString(2),
                            KisaAciklama = r.GetString(3),
                            KategoriId = r.GetInt32(4),
                            KategoriAd = r.GetString(5),
                            VarsayilanFiyat = r.GetDecimal(6),
                            Online = r.GetBoolean(7),
                            Aktif = r.GetBoolean(8),
                            YetkiliKurumSayisi = Convert.ToInt32(r.GetValue(9)),
                            AktifIlanSayisi = Convert.ToInt32(r.GetValue(10))
                        });
                    }
                }

                if (model.KategoriId.HasValue)
                {
                    if (urunKategoriHazir)
                    {
                        var kid = model.KategoriId.Value;
                        var ids = new HashSet<int>();
                        using (var cmd = new SqlCommand("SELECT DISTINCT UrunId FROM dbo.UrunKategori WHERE KategoriId=@kid", conn))
                        {
                            cmd.Parameters.AddWithValue("@kid", kid);
                            using (var r = cmd.ExecuteReader())
                            {
                                while (r.Read()) ids.Add(r.GetInt32(0));
                            }
                        }

                        hamListe = hamListe.Where(u => u.KategoriId == kid || ids.Contains(u.Id)).ToList();
                    }
                    else
                    {
                        hamListe = hamListe.Where(u => u.KategoriId == model.KategoriId.Value).ToList();
                    }
                }

                model.KategoriSecenekleri = GetKategoriSecenekleri(conn);
            }

            if (!string.IsNullOrWhiteSpace(model.AramaMetni))
            {
                hamListe = hamListe.Where(x =>
                    (x.Ad ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KisaAciklama ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KategoriAd ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.Slug ?? string.Empty).IndexOf(model.AramaMetni, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            List<PersonelUrunModel> siralanmis;
            switch (model.Siralama)
            {
                case "ad":
                    siralanmis = hamListe.OrderBy(x => x.Ad).ToList();
                    break;
                case "fiyat_desc":
                    siralanmis = hamListe.OrderByDescending(x => x.VarsayilanFiyat).ThenBy(x => x.Ad).ToList();
                    break;
                case "fiyat_asc":
                    siralanmis = hamListe.OrderBy(x => x.VarsayilanFiyat).ThenBy(x => x.Ad).ToList();
                    break;
                case "kurum_desc":
                    siralanmis = hamListe.OrderByDescending(x => x.YetkiliKurumSayisi).ThenBy(x => x.Ad).ToList();
                    break;
                default:
                    siralanmis = hamListe.OrderByDescending(x => x.Id).ToList();
                    break;
            }

            model.ToplamKayit = siralanmis.Count;
            var sf = PersonelSayfalamaHelper.NormalizeSayfa(sayfa);
            if (model.ToplamKayit > 0)
            {
                var ts = PersonelSayfalamaHelper.BuildPager(Request, "Urunler", sf, model.SayfaBoyutu, model.ToplamKayit).ToplamSayfa;
                if (sf > ts) sf = ts;
            }
            model.Sayfa = sf;
            model.Urunler = PersonelSayfalamaHelper.Slice(siralanmis, sf, model.SayfaBoyutu);
            model.Sayfalama = PersonelSayfalamaHelper.BuildPager(Request, "Urunler", sf, model.SayfaBoyutu, model.ToplamKayit);

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimi)]
        public ActionResult UrunYetkiliKurumlar(int id)
        {
            SetYetkiViewBags("Ürün yetkili kurumlar", "Bu ürün için aktif yetki verilen kurumların listesi.");
            var model = new UrunYetkiliKurumlarViewModel { UrunId = id };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!UrunTablosuVarMi(conn) || !KurumUrunYetkiTablosuVarMi(conn))
                    return HttpNotFound();

                var urunAdSql = UrunSilindiMiKolonuVarMi(conn)
                    ? "SELECT Ad FROM dbo.Urun WHERE Id=@id AND ISNULL(SilindiMi,0)=0"
                    : "SELECT Ad FROM dbo.Urun WHERE Id=@id";
                using (var cmd = new SqlCommand(urunAdSql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    var ad = cmd.ExecuteScalar() as string;
                    if (string.IsNullOrEmpty(ad))
                        return HttpNotFound();
                    model.UrunAd = ad;
                }

                using (var cmd = new SqlCommand(@"SELECT ku.KurumId, kr.Ad
FROM dbo.KurumUrunYetki ku
INNER JOIN dbo.Kurum kr ON kr.Id = ku.KurumId
WHERE ku.UrunId=@uid AND ku.Aktif=1
ORDER BY kr.Ad", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Kurumlar.Add(new UrunYetkiliKurumSatiri
                            {
                                KurumId = r.GetInt32(0),
                                KurumAd = r.GetString(1)
                            });
                        }
                    }
                }
            }

            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UrunKaldir(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!UrunTablosuVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Ürün tablosu bulunamadı.";
                    return RedirectToAction("Urunler");
                }
                if (!UrunSilindiMiKolonuVarMi(conn))
                {
                    using (var cmd = new SqlCommand("UPDATE dbo.Urun SET Aktif=0, GuncellemeTarihi=GETUTCDATE() WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    TempData["PersonelMesaj"] = "Ürün pasife alindi (SilindiMi kolonu yok; 026 scriptini çalıştırin).";
                    return RedirectToAction("Urunler");
                }
                using (var cmd = new SqlCommand(@"UPDATE dbo.Urun SET SilindiMi=1, SilinmeTarihi=GETUTCDATE(), Aktif=0, GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id AND ISNULL(SilindiMi,0)=0", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Ürün kaldırildi.";
            return RedirectToAction("Urunler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimiYaz)]
        [HttpGet]
        public ActionResult UrunEkle()
        {
            SetYetkiViewBags("Urun ekle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = new PersonelUrunFormModel { Online = true, Aktif = true, KategoriIds = new List<int>(), KurumIcinNot = "" };
                model.KategoriSecenekleri = GetKategoriSecenekleri(conn);
                return View(model);
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UrunEkle(PersonelUrunFormModel model)
        {
            SetYetkiViewBags("Urun ekle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.KategoriSecenekleri = GetKategoriSecenekleri(conn);
                var normalizedKategoriIds = NormalizeKategoriIds(conn, model.KategoriIds);
                model.KategoriIds = normalizedKategoriIds;
                model.KategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, model.KategoriId > 0 ? model.KategoriId : 1);

                if (string.IsNullOrWhiteSpace(model.Ad) || normalizedKategoriIds.Count == 0)
                {
                    TempData["PersonelMesaj"] = "Ürün adi ve kategori zorunludur.";
                    return View(model);
                }
                model.Online = FormBoolDegeriAl("Online", true);
                model.Aktif = true;
                var slug = BuildUniqueSlug(conn, "dbo.Urun", model.Slug, model.Ad);
                var notK = UrunKurumIcinNotKolonuVarMi(conn);
                var kurumNot = string.IsNullOrWhiteSpace(model.KurumIcinNot) ? (object)DBNull.Value : model.KurumIcinNot.Trim();
                if (notK)
                {
                    using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Urun (Ad, Slug, KisaAciklama, Aciklama, VarsayilanFiyat, KategoriId, Online, KapakGorsel, Aktif, OlusturanKullaniciId, KurumIcinNot)
VALUES (@ad, @slug, @kisa, @aciklama, @fiyat, @kategoriId, @online, @kapak, @aktif, @uid, @kurumNot)", conn))
                    {
                        cmd.Parameters.AddWithValue("@ad", model.Ad.Trim());
                        cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.Parameters.AddWithValue("@kisa", DBNull.Value);
                        cmd.Parameters.AddWithValue("@aciklama", DBNull.Value);
                        cmd.Parameters.AddWithValue("@fiyat", DBNull.Value);
                        cmd.Parameters.AddWithValue("@kategoriId", model.KategoriId);
                        cmd.Parameters.AddWithValue("@online", model.Online);
                        cmd.Parameters.AddWithValue("@kapak", DBNull.Value);
                        cmd.Parameters.AddWithValue("@aktif", true);
                        cmd.Parameters.AddWithValue("@uid", Session["UserId"] ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@kurumNot", kurumNot);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Urun (Ad, Slug, KisaAciklama, Aciklama, VarsayilanFiyat, KategoriId, Online, KapakGorsel, Aktif, OlusturanKullaniciId)
VALUES (@ad, @slug, @kisa, @aciklama, @fiyat, @kategoriId, @online, @kapak, @aktif, @uid)", conn))
                    {
                        cmd.Parameters.AddWithValue("@ad", model.Ad.Trim());
                        cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.Parameters.AddWithValue("@kisa", DBNull.Value);
                        cmd.Parameters.AddWithValue("@aciklama", DBNull.Value);
                        cmd.Parameters.AddWithValue("@fiyat", DBNull.Value);
                        cmd.Parameters.AddWithValue("@kategoriId", model.KategoriId);
                        cmd.Parameters.AddWithValue("@online", model.Online);
                        cmd.Parameters.AddWithValue("@kapak", DBNull.Value);
                        cmd.Parameters.AddWithValue("@aktif", true);
                        cmd.Parameters.AddWithValue("@uid", Session["UserId"] ?? (object)DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }
                }
                var urunId = Convert.ToInt32(new SqlCommand("SELECT CAST(SCOPE_IDENTITY() AS INT)", conn).ExecuteScalar());
                SyncUrunKategoriler(conn, urunId, normalizedKategoriIds);
            }
            TempData["PersonelMesaj"] = "Ürün eklendi.";
            return RedirectToAction("Urunler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimiYaz)]
        [HttpGet]
        public ActionResult UrunDuzenle(int id)
        {
            SetYetkiViewBags("Urun duzenle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = LoadUrunForm(conn, id);
                if (model == null) return HttpNotFound();
                model.KategoriSecenekleri = GetKategoriSecenekleri(conn);
                return View(model);
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.UrunYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UrunDuzenle(int id, PersonelUrunFormModel model)
        {
            SetYetkiViewBags("Urun duzenle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.KategoriSecenekleri = GetKategoriSecenekleri(conn);
                var normalizedKategoriIds = NormalizeKategoriIds(conn, model.KategoriIds);
                model.KategoriIds = normalizedKategoriIds;
                model.KategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, model.KategoriId > 0 ? model.KategoriId : 1);

                if (string.IsNullOrWhiteSpace(model.Ad) || normalizedKategoriIds.Count == 0)
                {
                    TempData["PersonelMesaj"] = "Ürün adi ve kategori zorunludur.";
                    return View(model);
                }
                var merged = LoadUrunForm(conn, id);
                if (merged == null) return HttpNotFound();
                merged.Ad = model.Ad.Trim();
                merged.KurumIcinNot = model.KurumIcinNot ?? "";
                merged.Aktif = model.Aktif;
                merged.Online = FormBoolDegeriAl("Online", merged.Online);
                merged.KategoriIds = normalizedKategoriIds;
                merged.KategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, merged.KategoriId > 0 ? merged.KategoriId : 1);
                var slug = BuildUniqueSlug(conn, "dbo.Urun", merged.Slug, merged.Ad, id);
                merged.Slug = slug;
                var notK = UrunKurumIcinNotKolonuVarMi(conn);
                var kurumNot = string.IsNullOrWhiteSpace(merged.KurumIcinNot) ? (object)DBNull.Value : merged.KurumIcinNot.Trim();
                if (notK)
                {
                    using (var cmd = new SqlCommand(@"
UPDATE dbo.Urun
SET Ad=@ad, Slug=@slug, KisaAciklama=@kisa, Aciklama=@aciklama, VarsayilanFiyat=@fiyat, KategoriId=@kategoriId,
    Online=@online, KapakGorsel=@kapak, Aktif=@aktif, KurumIcinNot=@kurumNot, GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.Parameters.AddWithValue("@ad", merged.Ad);
                        cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(merged.KisaAciklama) ? (object)DBNull.Value : merged.KisaAciklama.Trim());
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(merged.Aciklama) ? (object)DBNull.Value : merged.Aciklama.Trim());
                        cmd.Parameters.AddWithValue("@fiyat", merged.VarsayilanFiyat.HasValue ? (object)merged.VarsayilanFiyat.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@kategoriId", merged.KategoriId);
                        cmd.Parameters.AddWithValue("@online", merged.Online);
                        cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(merged.KapakGorsel) ? (object)DBNull.Value : merged.KapakGorsel.Trim());
                        cmd.Parameters.AddWithValue("@aktif", merged.Aktif);
                        cmd.Parameters.AddWithValue("@kurumNot", kurumNot);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = new SqlCommand(@"
UPDATE dbo.Urun
SET Ad=@ad, Slug=@slug, KisaAciklama=@kisa, Aciklama=@aciklama, VarsayilanFiyat=@fiyat, KategoriId=@kategoriId,
    Online=@online, KapakGorsel=@kapak, Aktif=@aktif, GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.Parameters.AddWithValue("@ad", merged.Ad);
                        cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(merged.KisaAciklama) ? (object)DBNull.Value : merged.KisaAciklama.Trim());
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(merged.Aciklama) ? (object)DBNull.Value : merged.Aciklama.Trim());
                        cmd.Parameters.AddWithValue("@fiyat", merged.VarsayilanFiyat.HasValue ? (object)merged.VarsayilanFiyat.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@kategoriId", merged.KategoriId);
                        cmd.Parameters.AddWithValue("@online", merged.Online);
                        cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(merged.KapakGorsel) ? (object)DBNull.Value : merged.KapakGorsel.Trim());
                        cmd.Parameters.AddWithValue("@aktif", merged.Aktif);
                        cmd.ExecuteNonQuery();
                    }
                }

                SyncUrunKategoriler(conn, id, normalizedKategoriIds);
            }
            TempData["PersonelMesaj"] = "Ürün güncellendi.";
            return RedirectToAction("Urunler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KategoriYonetimi)]
        [HttpGet]
        public ActionResult Kategoriler()
        {
            SetYetkiViewBags("Kategori yonetimi");
            var model = new PersonelKategoriYonetimViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.Kategoriler = GetKategoriSecenekleri(conn);
                model.UstKategoriSecenekleri = model.Kategoriler;
            }
            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KategoriYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KategoriEkle(string ad, int? ustKategoriId, int? sira)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (string.IsNullOrWhiteSpace(ad))
                {
                    TempData["PersonelMesaj"] = "Kategori adi zorunludur.";
                    return RedirectToAction("Kategoriler");
                }
                using (var cmd = new SqlCommand("INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES (@ad, @ust, @sira)", conn))
                {
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@ust", ustKategoriId.HasValue ? (object)ustKategoriId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@sira", sira.HasValue ? (object)sira.Value : 0);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Kategori eklendi.";
            return RedirectToAction("Kategoriler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KategoriYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KategoriGuncelle(int id, string ad, int? ustKategoriId, int? sira)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (ustKategoriId.HasValue)
                {
                    if (ustKategoriId.Value == id)
                    {
                        TempData["PersonelMesaj"] = "Kategori kendi ustu olamaz.";
                        return RedirectToAction("Kategoriler");
                    }
                    if (KategoriDescendantMi(conn, id, ustKategoriId.Value))
                    {
                        TempData["PersonelMesaj"] = "Kategori kendi alt dalina tasinamaz.";
                        return RedirectToAction("Kategoriler");
                    }
                }
                using (var cmd = new SqlCommand("UPDATE dbo.Kategori SET Ad=@ad, UstKategoriId=@ust, Sira=@sira WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@ad", string.IsNullOrWhiteSpace(ad) ? (object)DBNull.Value : ad.Trim());
                    cmd.Parameters.AddWithValue("@ust", ustKategoriId.HasValue ? (object)ustKategoriId.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@sira", sira.HasValue ? (object)sira.Value : 0);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["PersonelMesaj"] = "Kategori güncellendi.";
            return RedirectToAction("Kategoriler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KategoriYonetimiYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KategoriSil(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                int bagliToplam;
                using (var say = new SqlCommand(@"
;WITH Alt AS (
    SELECT Id FROM dbo.Kategori WHERE Id = @id
    UNION ALL
    SELECT k.Id FROM dbo.Kategori k INNER JOIN Alt a ON k.UstKategoriId = a.Id
)
SELECT
    (SELECT COUNT(1) FROM dbo.Urun u INNER JOIN Alt a ON u.KategoriId = a.Id)
  + (SELECT COUNT(1) FROM dbo.Kurs k INNER JOIN Alt a ON k.KategoriId = a.Id)
  + CASE WHEN OBJECT_ID(N'dbo.UrunKategori', N'U') IS NOT NULL
         THEN (SELECT COUNT(1) FROM dbo.UrunKategori uk INNER JOIN Alt a ON uk.KategoriId = a.Id)
         ELSE 0 END", conn))
                {
                    say.Parameters.AddWithValue("@id", id);
                    bagliToplam = Convert.ToInt32(say.ExecuteScalar());
                }

                if (bagliToplam > 0)
                {
                    TempData["PersonelMesaj"] = "Kategori silinemedi: bu dalda " + bagliToplam + " bagli ürün/kurs/kategori eslemesi var. Once bağlantılari kaldırin.";
                    return RedirectToAction("Kategoriler");
                }

                using (var tran = conn.BeginTransaction())
                {
                    try
                    {
                        using (var cmd = new SqlCommand(@"
;WITH Alt AS (
    SELECT Id FROM dbo.Kategori WHERE Id = @id
    UNION ALL
    SELECT k.Id
    FROM dbo.Kategori k
    INNER JOIN Alt a ON k.UstKategoriId = a.Id
)
DELETE FROM dbo.Kategori
WHERE Id IN (SELECT Id FROM Alt);", conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            cmd.ExecuteNonQuery();
                        }

                        tran.Commit();
                        TempData["PersonelMesaj"] = "Kategori ve alt kategorileri silindi.";
                    }
                    catch (Exception ex)
                    {
                        try { tran.Rollback(); } catch { }
                        TempData["PersonelMesaj"] = "Kategori silinemedi (FK veya DB): " + ex.Message;
                    }
                }
            }
            return RedirectToAction("Kategoriler");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumUrunYetkilendirme)]
        [HttpGet]
        public ActionResult KurumUrunIzinleri(int kurumId, string q = null, int? sayfa = null)
        {
            SetYetkiViewBags("Kurum urun izinleri");
            var model = new KurumUrunYetkiYonetimViewModel { KurumId = kurumId, AramaMetni = q };
            var tum = new List<KurumUrunYetkiSatiriModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.KurumAd = Convert.ToString(new SqlCommand("SELECT Ad FROM dbo.Kurum WHERE Id=@id", conn) { Parameters = { new SqlParameter("@id", kurumId) } }.ExecuteScalar());
                if (string.IsNullOrWhiteSpace(model.KurumAd)) return HttpNotFound();

                if (!UrunTablosuVarMi(conn) || !KurumUrunYetkiTablosuVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "024 scripti calismadan kurum ürün izinleri yonetilemez.";
                    return RedirectToAction("KurumDetay", new { id = kurumId });
                }

                var urunSilWhere = UrunSilindiMiKolonuVarMi(conn) ? " WHERE ISNULL(u.SilindiMi,0)=0 " : "";
                using (var cmd = new SqlCommand(@"
SELECT u.Id, u.Ad, ISNULL(k.Ad, N'Kategori'), ISNULL(u.VarsayilanFiyat, 0), u.Online, u.Aktif,
       CASE WHEN ky.Id IS NULL THEN CAST(0 AS BIT) ELSE CAST(ISNULL(ky.Aktif, 0) AS BIT) END AS KurumaAcik
FROM dbo.Urun u
LEFT JOIN dbo.Kategori k ON k.Id = u.KategoriId
LEFT JOIN dbo.KurumUrunYetki ky ON ky.UrunId = u.Id AND ky.KurumId = @kurumId
" + urunSilWhere + @"
ORDER BY u.Ad", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            tum.Add(new KurumUrunYetkiSatiriModel
                            {
                                UrunId = r.GetInt32(0),
                                UrunAd = r.GetString(1),
                                KategoriAd = r.GetString(2),
                                VarsayilanFiyat = r.GetDecimal(3),
                                Online = r.GetBoolean(4),
                                Aktif = r.GetBoolean(5),
                                KurumaAcik = r.GetBoolean(6)
                            });
                        }
                    }
                }
            }

            var qq = (q ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(qq))
            {
                tum = tum.Where(x =>
                    (x.UrunAd ?? string.Empty).IndexOf(qq, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (x.KategoriAd ?? string.Empty).IndexOf(qq, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            model.ToplamKayit = tum.Count;
            model.Sayfa = Math.Max(1, sayfa ?? 1);
            var skip = (model.Sayfa - 1) * model.SayfaBoyutu;
            model.Urunler = tum.Skip(skip).Take(model.SayfaBoyutu).ToList();
            return View(model);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KurumUrunYetkilendirmeYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumUrunIzinleriKaydet(int kurumId, int[] urunId)
        {
            var secili = (urunId ?? new int[0]).Distinct().ToHashSet();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!UrunTablosuVarMi(conn) || !KurumUrunYetkiTablosuVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "024 scripti calismadan kurum ürün izinleri kaydedilemez.";
                    return RedirectToAction("KurumUrunIzinleri", new { kurumId = kurumId });
                }

                var tumUrunIds = new List<int>();
                var listeSql = UrunSilindiMiKolonuVarMi(conn)
                    ? "SELECT Id FROM dbo.Urun WHERE Aktif = 1 AND ISNULL(SilindiMi,0)=0"
                    : "SELECT Id FROM dbo.Urun WHERE Aktif = 1";
                using (var cmd = new SqlCommand(listeSql, conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) tumUrunIds.Add(r.GetInt32(0));

                using (var tran = conn.BeginTransaction())
                {
                    foreach (var uid in tumUrunIds)
                    {
                        using (var cmd = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.KurumUrunYetki WHERE KurumId=@kurumId AND UrunId=@urunId)
    UPDATE dbo.KurumUrunYetki SET Aktif=@aktif, YetkiVerenKullaniciId=@uid, GuncellemeTarihi=GETUTCDATE()
    WHERE KurumId=@kurumId AND UrunId=@urunId
ELSE IF @aktif = 1
    INSERT INTO dbo.KurumUrunYetki (KurumId, UrunId, Aktif, YetkiVerenKullaniciId, NotMetni)
    VALUES (@kurumId, @urunId, 1, @uid, N'Personel panelinden verildi')", conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@kurumId", kurumId);
                            cmd.Parameters.AddWithValue("@urunId", uid);
                            cmd.Parameters.AddWithValue("@aktif", secili.Contains(uid));
                            cmd.Parameters.AddWithValue("@uid", Session["UserId"] ?? (object)DBNull.Value);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    tran.Commit();
                }
            }

            TempData["PersonelMesaj"] = "Kurum ürün izinleri güncellendi.";
            return RedirectToAction("KurumUrunIzinleri", new { kurumId = kurumId });
        }

        private static List<PersonelKategoriOption> GetKategoriSecenekleri(SqlConnection conn)
        {
            var list = new List<PersonelKategoriOption>();
            using (var cmd = new SqlCommand("SELECT Id, Ad, UstKategoriId, Sira FROM dbo.Kategori ORDER BY UstKategoriId, Sira, Ad", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new PersonelKategoriOption
                    {
                        Id = r.GetInt32(0),
                        Ad = r.GetString(1),
                        UstKategoriId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2),
                        Sira = r.GetInt32(3)
                    });
                }
            }
            return list;
        }

        private static bool KategoriDescendantMi(SqlConnection conn, int sourceKategoriId, int olasiDescendantId)
        {
            using (var cmd = new SqlCommand(@"
;WITH K AS (
    SELECT Id FROM dbo.Kategori WHERE UstKategoriId = @src
    UNION ALL
    SELECT c.Id
    FROM dbo.Kategori c
    INNER JOIN K ON c.UstKategoriId = K.Id
)
SELECT COUNT(1) FROM K WHERE Id = @target", conn))
            {
                cmd.Parameters.AddWithValue("@src", sourceKategoriId);
                cmd.Parameters.AddWithValue("@target", olasiDescendantId);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        private static string BuildUniqueSlug(SqlConnection conn, string tableName, string slug, string fallback, int? currentId = null)
        {
            var baseSlug = AuctionHelper.BuildSlug(string.IsNullOrWhiteSpace(slug) ? fallback : slug);
            if (string.IsNullOrWhiteSpace(baseSlug)) baseSlug = "urun";
            var finalSlug = baseSlug;
            var i = 2;
            while (true)
            {
                using (var cmd = new SqlCommand($"SELECT COUNT(1) FROM {tableName} WHERE Slug=@slug" + (currentId.HasValue ? " AND Id<>@id" : ""), conn))
                {
                    cmd.Parameters.AddWithValue("@slug", finalSlug);
                    if (currentId.HasValue) cmd.Parameters.AddWithValue("@id", currentId.Value);
                    if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return finalSlug;
                }
                finalSlug = baseSlug + "-" + i++;
            }
        }

        private static PersonelUrunFormModel LoadUrunForm(SqlConnection conn, int id)
        {
            var urunKategoriHazir = UrunKategoriTablosuVarMi(conn);
            var notK = UrunKurumIcinNotKolonuVarMi(conn);
            var sql = @"SELECT Id, Ad, ISNULL(Slug, N''), ISNULL(KisaAciklama, N''), ISNULL(Aciklama, N''), VarsayilanFiyat, KategoriId, Online, ISNULL(KapakGorsel, N''), Aktif";
            if (notK) sql += ", ISNULL(KurumIcinNot, N'')";
            sql += " FROM dbo.Urun WHERE Id=@id";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    var model = new PersonelUrunFormModel
                    {
                        Id = r.GetInt32(0),
                        Ad = r.GetString(1),
                        Slug = r.GetString(2),
                        KisaAciklama = r.GetString(3),
                        Aciklama = r.GetString(4),
                        VarsayilanFiyat = r.IsDBNull(5) ? (decimal?)null : r.GetDecimal(5),
                        KategoriId = r.GetInt32(6),
                        Online = r.GetBoolean(7),
                        KapakGorsel = r.GetString(8),
                        Aktif = r.GetBoolean(9),
                        KategoriIds = new List<int> { r.GetInt32(6) },
                        KurumIcinNot = notK && !r.IsDBNull(10) ? r.GetString(10) : ""
                    };

                    if (urunKategoriHazir)
                    {
                        using (var cmdKat = new SqlCommand("SELECT KategoriId FROM dbo.UrunKategori WHERE UrunId=@id ORDER BY KategoriId", conn))
                        {
                            cmdKat.Parameters.AddWithValue("@id", id);
                            using (var rk = cmdKat.ExecuteReader())
                            {
                                model.KategoriIds = new List<int>();
                                while (rk.Read()) model.KategoriIds.Add(rk.GetInt32(0));
                            }
                        }
                        if (model.KategoriIds.Count == 0) model.KategoriIds.Add(model.KategoriId);
                    }

                    return model;
                }
            }
        }

        #region Kupon yonetimi

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarGoruntule)]
        public ActionResult Kuponlar()
        {
            SetYetkiViewBags("Kuponlar", "Indirim kuponlarini olusturun ve kullanim gecmisini izleyin.");
            var list = new List<KuponOzet>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                ViewBag.TabloHazir = KuponHelper.TabloVarMi(conn);
                if ((bool)ViewBag.TabloHazir)
                    list = KuponHelper.ListKuponlar(conn);
            }
            return View(list);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarYaz)]
        public ActionResult KuponEkle()
        {
            SetYetkiViewBags("Yeni kupon", "Platform veya kurum finansmanli kupon tanimlayin.");
            var m = BuildKuponFormViewModel(null, null);
            return View("KuponForm", m);
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponEkle(KuponFormViewModel model)
        {
            SetYetkiViewBags("Yeni kupon");
            var personelId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KuponHelper.TabloVarMi(conn))
                {
                    TempData["PersonelMesaj"] = "Kupon modulu aktif degil. 041_Kupon.sql calistirin.";
                    return RedirectToAction("Kuponlar");
                }
                ApplyKuponFormHedefler(model);
                if (!ValidateKuponForm(model, out var hata))
                {
                    BuildKuponFormSelectListsInto(model, conn, null);
                    if (hata != null) TempData["PersonelMesaj"] = hata;
                    return View("KuponForm", model);
                }
                var kod = string.IsNullOrWhiteSpace(model.Kod)
                    ? KuponHelper.GenerateUniqueKod(conn)
                    : KuponHelper.NormalizeKod(model.Kod);
                if (KuponHelper.GetByKod(conn, kod) != null)
                {
                    ModelState.AddModelError("Kod", "Bu kod zaten kullaniliyor.");
                    BuildKuponFormSelectListsInto(model, conn, null);
                    return View("KuponForm", model);
                }
                var k = MapFormToKupon(model);
                k.Kod = kod;
                var newId = KuponHelper.InsertKupon(conn, null, k, personelId);
                KuponHelper.SetHedefler(conn, null, newId, model.Hedefler);
                TempData["PersonelMesaj"] = "Kupon olusturuldu: " + kod;
                return RedirectToAction("KuponDetay", new { id = newId });
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarYaz)]
        public ActionResult KuponDuzenle(int id)
        {
            SetYetkiViewBags("Kupon duzenle");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = KuponHelper.GetById(conn, id);
                if (k == null) return HttpNotFound();
                var m = BuildKuponFormViewModel(k, null);
                return View("KuponForm", m);
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarYaz)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponDuzenle(KuponFormViewModel model)
        {
            SetYetkiViewBags("Kupon duzenle");
            if (!model.Id.HasValue) return HttpNotFound();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var mevcut = KuponHelper.GetById(conn, model.Id.Value);
                if (mevcut == null) return HttpNotFound();
                ApplyKuponFormHedefler(model);
                if (!ValidateKuponForm(model, out var hata))
                {
                    BuildKuponFormSelectListsInto(model, conn, null);
                    if (hata != null) TempData["PersonelMesaj"] = hata;
                    return View("KuponForm", model);
                }
                var kod = string.IsNullOrWhiteSpace(model.Kod)
                    ? mevcut.Kod
                    : KuponHelper.NormalizeKod(model.Kod);
                var dupe = KuponHelper.GetByKod(conn, kod);
                if (dupe != null && dupe.Id != model.Id.Value)
                {
                    ModelState.AddModelError("Kod", "Bu kod baska bir kuponda kullaniliyor.");
                    BuildKuponFormSelectListsInto(model, conn, null);
                    return View("KuponForm", model);
                }
                var k = MapFormToKupon(model);
                k.Id = model.Id.Value;
                k.Kod = kod;
                KuponHelper.UpdateKupon(conn, null, k);
                KuponHelper.SetHedefler(conn, null, model.Id.Value, model.Hedefler);
                TempData["PersonelMesaj"] = "Kupon guncellendi.";
                return RedirectToAction("KuponDetay", new { id = model.Id.Value });
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponSil(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                KuponHelper.SoftDelete(conn, id);
            }
            TempData["PersonelMesaj"] = "Kupon silindi.";
            return RedirectToAction("Kuponlar");
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.KuponlarGoruntule)]
        public ActionResult KuponDetay(int id)
        {
            SetYetkiViewBags("Kupon detay");
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = KuponHelper.GetById(conn, id);
                if (k == null) return HttpNotFound();
                var vm = new KuponDetayViewModel
                {
                    Kupon = k,
                    Kullanimlar = KuponHelper.GetKullanimGecmisi(conn, id)
                };
                vm.HedefAdlari = LoadHedefAdlari(conn, k.Hedefler);
                return View(vm);
            }
        }

        private KuponFormViewModel BuildKuponFormViewModel(KuponOzet k, int? sabitKurumId)
        {
            var m = k != null ? MapKuponToForm(k) : new KuponFormViewModel
            {
                Aktif = true,
                Finansman = sabitKurumId.HasValue ? KuponFinansman.Kurum : KuponFinansman.Platform,
                IndirimTipi = KuponIndirimTipi.Yuzde,
                KullaniciBasiLimit = 1,
                OlusturanKurumId = sabitKurumId
            };
            m.KurumFinansmanKilitli = sabitKurumId.HasValue;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                BuildKuponFormSelectListsInto(m, conn, sabitKurumId);
            }
            return m;
        }

        private void BuildKuponFormSelectListsInto(KuponFormViewModel m, SqlConnection conn, int? sabitKurumId)
        {
            if (sabitKurumId.HasValue)
            {
                m.Kurumlar = new List<KuponSelectItem>();
                m.Ilanlar = LoadIlanSelectList(conn, sabitKurumId);
                m.Kategoriler = LoadKurumKategoriSelectList(conn, sabitKurumId.Value);
            }
            else
            {
                m.Kurumlar = LoadKurumSelectList(conn);
                m.Ilanlar = LoadIlanSelectList(conn, null);
                m.Kategoriler = LoadKategoriSelectList(conn);
            }
        }

        private KuponFormViewModel MapKuponToForm(KuponOzet k)
        {
            var m = new KuponFormViewModel
            {
                Id = k.Id,
                Kod = k.Kod,
                Ad = k.Ad,
                Aciklama = k.Aciklama,
                IndirimTipi = k.IndirimTipi,
                IndirimDeger = k.IndirimDeger,
                MaxIndirimTavanTry = k.MaxIndirimTavanTry,
                MinSepetTutarTry = k.MinSepetTutarTry,
                Finansman = k.Finansman,
                OlusturanKurumId = k.OlusturanKurumId,
                BaslangicUtc = k.BaslangicUtc,
                BitisUtc = k.BitisUtc,
                ToplamKullanimLimit = k.ToplamKullanimLimit,
                KullaniciBasiLimit = k.KullaniciBasiLimit ?? 1,
                KullaniciAktifEdebilir = k.KullaniciAktifEdebilir,
                Gizli = k.Gizli,
                BannerMetin = k.BannerMetin,
                Aktif = k.Aktif,
                SeciliIlanIds = k.Hedefler.Where(x => x.HedefTip == KuponHedefTipi.Ilan).Select(x => x.HedefId).ToList(),
                SeciliKurumIds = k.Hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kurum).Select(x => x.HedefId).ToList(),
                SeciliKategoriIds = k.Hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kategori).Select(x => x.HedefId).ToList()
            };
            return m;
        }

        private KuponOzet MapFormToKupon(KuponFormViewModel m)
        {
            return new KuponOzet
            {
                Kod = m.Kod,
                Ad = (m.Ad ?? "").Trim(),
                Aciklama = m.Aciklama,
                IndirimTipi = m.IndirimTipi,
                IndirimDeger = m.IndirimDeger,
                MaxIndirimTavanTry = m.MaxIndirimTavanTry,
                MinSepetTutarTry = m.MinSepetTutarTry,
                Finansman = m.Finansman,
                OlusturanKurumId = m.OlusturanKurumId,
                BaslangicUtc = m.BaslangicUtc,
                BitisUtc = m.BitisUtc,
                ToplamKullanimLimit = m.ToplamKullanimLimit,
                KullaniciBasiLimit = m.KullaniciBasiLimit,
                KullaniciAktifEdebilir = m.KullaniciAktifEdebilir,
                Gizli = m.Gizli,
                BannerMetin = m.BannerMetin,
                Aktif = m.Aktif
            };
        }

        private static List<KuponSelectItem> LoadKurumSelectList(SqlConnection conn)
        {
            var list = new List<KuponSelectItem>();
            using (var cmd = new SqlCommand("SELECT Id, Ad FROM dbo.Kurum ORDER BY Ad", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) list.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
            }
            return list;
        }

        private static List<KuponSelectItem> LoadKategoriSelectList(SqlConnection conn)
        {
            var list = new List<KuponSelectItem>();
            using (var cmd = new SqlCommand("SELECT Id, Ad FROM dbo.Kategori ORDER BY Ad", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) list.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
            }
            return list;
        }

        private static List<KuponSelectItem> LoadKurumKategoriSelectList(SqlConnection conn, int kurumId)
        {
            var list = new List<KuponSelectItem>();
            // Kurumun ilanlarinin baglandigi urunlerin kategorileri
            using (var checkCmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'UrunKategori'", conn))
            {
                var coklu = checkCmd.ExecuteScalar() != null;
                var sql = coklu
                    ? @"SELECT DISTINCT k.Id, k.Ad
                        FROM dbo.Ilan i
                        INNER JOIN dbo.UrunKategori uk ON uk.UrunId = i.UrunId
                        INNER JOIN dbo.Kategori k ON k.Id = uk.KategoriId
                        WHERE i.KurumId = @kid AND ISNULL(i.SilindiMi,0)=0
                        ORDER BY k.Ad"
                    : @"SELECT DISTINCT k.Id, k.Ad
                        FROM dbo.Ilan i
                        INNER JOIN dbo.Urun u ON u.Id = i.UrunId
                        INNER JOIN dbo.Kategori k ON k.Id = u.KategoriId
                        WHERE i.KurumId = @kid AND ISNULL(i.SilindiMi,0)=0
                        ORDER BY k.Ad";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read()) list.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
                    }
                }
            }
            return list;
        }

        private static List<KuponSelectItem> LoadIlanSelectList(SqlConnection conn, int? kurumId)
        {
            var list = new List<KuponSelectItem>();
            var sql = @"SELECT TOP 500 i.Id, i.Baslik FROM dbo.Ilan i WHERE ISNULL(i.SilindiMi,0)=0";
            if (kurumId.HasValue) sql += " AND i.KurumId=@kid";
            sql += " ORDER BY i.Id DESC";
            using (var cmd = new SqlCommand(sql, conn))
            {
                if (kurumId.HasValue) cmd.Parameters.AddWithValue("@kid", kurumId.Value);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
                }
            }
            return list;
        }

        private static Dictionary<string, string> LoadHedefAdlari(SqlConnection conn, List<KuponHedefSatir> hedefler)
        {
            var dict = new Dictionary<string, string>();
            if (hedefler == null || hedefler.Count == 0) return dict;
            var ilanIds = hedefler.Where(x => x.HedefTip == KuponHedefTipi.Ilan).Select(x => x.HedefId).ToList();
            var kurumIds = hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kurum).Select(x => x.HedefId).ToList();
            var katIds = hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kategori).Select(x => x.HedefId).ToList();
            if (ilanIds.Count > 0)
            {
                using (var cmd = new SqlCommand("SELECT Id, Baslik FROM dbo.Ilan WHERE Id IN (" + string.Join(",", ilanIds) + ")", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) dict["I:" + r.GetInt32(0)] = r.GetString(1);
            }
            if (kurumIds.Count > 0)
            {
                using (var cmd = new SqlCommand("SELECT Id, Ad FROM dbo.Kurum WHERE Id IN (" + string.Join(",", kurumIds) + ")", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) dict["U:" + r.GetInt32(0)] = r.GetString(1);
            }
            if (katIds.Count > 0)
            {
                using (var cmd = new SqlCommand("SELECT Id, Ad FROM dbo.Kategori WHERE Id IN (" + string.Join(",", katIds) + ")", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) dict["K:" + r.GetInt32(0)] = r.GetString(1);
            }
            return dict;
        }

        private void ApplyKuponFormHedefler(KuponFormViewModel m)
        {
            m.SeciliIlanIds = ParseIntList(Request.Form.GetValues("SeciliIlanIds"));
            m.SeciliKurumIds = ParseIntList(Request.Form.GetValues("SeciliKurumIds"));
            m.SeciliKategoriIds = ParseIntList(Request.Form.GetValues("SeciliKategoriIds"));
            m.Hedefler = new List<KuponHedefSatir>();
            foreach (var id in m.SeciliIlanIds) m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Ilan, HedefId = id });
            foreach (var id in m.SeciliKurumIds) m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Kurum, HedefId = id });
            foreach (var id in m.SeciliKategoriIds) m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Kategori, HedefId = id });

            // Bool degerleri manuel oku - DefaultModelBinder hidden+checkbox patterninde
            // bazi durumlarda her zaman ilk degeri (false) aliyor.
            m.KullaniciAktifEdebilir = FormBoolDegeriAl("KullaniciAktifEdebilir", false);
            m.Gizli = FormBoolDegeriAl("Gizli", false);
            m.Aktif = FormBoolDegeriAl("Aktif", true);
        }

        private static List<int> ParseIntList(string[] values)
        {
            var list = new List<int>();
            if (values == null) return list;
            foreach (var v in values)
            {
                var parts = (v ?? "").Split(',');
                foreach (var p in parts)
                {
                    int id;
                    if (int.TryParse(p, out id) && id > 0 && !list.Contains(id)) list.Add(id);
                }
            }
            return list;
        }

        private bool ValidateKuponForm(KuponFormViewModel m, out string hata)
        {
            hata = null;
            if (m == null || string.IsNullOrWhiteSpace(m.Ad))
            {
                hata = "Ad alani zorunludur.";
                return false;
            }
            if (m.IndirimDeger <= 0m)
            {
                hata = "Indirim degeri pozitif olmalidir.";
                return false;
            }
            if (m.IndirimTipi == KuponIndirimTipi.Yuzde && (m.IndirimDeger > 100m))
            {
                hata = "Yuzde indirim 100'u asamaz.";
                return false;
            }
            if (m.BaslangicUtc.HasValue && m.BitisUtc.HasValue && m.BaslangicUtc.Value > m.BitisUtc.Value)
            {
                hata = "Baslangic tarihi bitisten sonra olamaz.";
                return false;
            }
            return true;
        }

        #endregion

        private void RefreshCurrentPersonelSession()
        {
            var kullaniciId = Session["UserId"] as int?;
            var rol = Session["UserRol"] as int?;
            if (!kullaniciId.HasValue || !rol.HasValue) return;

            var context = PersonelRbacService.GetContext(kullaniciId.Value, rol.Value);
            Session["PersonelYetkiler"] = context.YetkiKodlari.ToArray();
            Session["PersonelRolKodlari"] = context.RolKodlari.ToArray();
            Session["PersonelRolAdlari"] = context.RolAdlari.ToArray();
            Session["PersonelModulKodlari"] = context.ModulKodlari.ToArray();
        }

        private bool FormBoolDegeriAl(string alanAdi, bool varsayilan)
        {
            var degerler = Request?.Form?.GetValues(alanAdi);
            if (degerler == null || degerler.Length == 0) return varsayilan;
            return degerler.Any(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "on", StringComparison.OrdinalIgnoreCase));
        }

        private static string PersonelCsvEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0
                ? value
                : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void SetYetkiViewBags(string sayfaBasligi, string heroSubtitle = null, IList<PersonelBreadcrumbItem> breadcrumb = null)
        {
            var arr = Session["PersonelYetkiler"] as string[] ?? new string[0];
            var rolAdlari = Session["PersonelRolAdlari"] as string[] ?? new string[0];
            ViewBag.Yetkiler = arr;
            ViewBag.IsAdmin = PersonelRbacService.IsAdminSession(Session);
            ViewBag.ActiveModuleTitle = sayfaBasligi;
            ViewBag.PersonelHeroSubtitle = heroSubtitle;
            ViewBag.PersonelBreadcrumb = breadcrumb;
            var userAd = Convert.ToString(Session["UserAd"] ?? string.Empty);
            var userSoyad = Convert.ToString(Session["UserSoyad"] ?? string.Empty);
            ViewBag.PersonelAdSoyad = (userAd + " " + userSoyad).Trim();
            ViewBag.PersonelRolAd = rolAdlari.Length > 0 ? string.Join(", ", rolAdlari.Take(2)) : ((((Session["UserRol"] as int?) ?? 0) >= 3) ? "Admin Hesabı" : "Personel");
        }

        private bool IsPersonel()
        {
            var rol = Session["UserRol"] as int?;
            return rol.HasValue && rol.Value >= 2;
        }
    }

    public class PersonelDashboardViewModel
    {
        public int BekleyenKurumSayisi { get; set; }
        public int BekleyenKursSayisi { get; set; }
        public int AcikDestekSayisi { get; set; }
        public int OnayliKurumSayisi { get; set; }
        public int YeniGeriBildirimSayisi { get; set; }
        public int BugGeriBildirimSayisi { get; set; }
        public int IncelenenGeriBildirimSayisi { get; set; }
        public int YuksekOncelikGeriBildirimSayisi { get; set; }
        public int BekleyenSliderVitrinSayisi { get; set; }
        public bool PlatformIlanOzetHazir { get; set; }
        public int PlatformTaslakIlanSayisi { get; set; }
        public int PlatformSilinmisIlanSayisi { get; set; }
        public List<KurumBasvuruModel> Basvurular { get; set; } = new List<KurumBasvuruModel>();
        public List<KurumBasvuruModel> BekleyenBasvurular { get; set; } = new List<KurumBasvuruModel>();
        public List<KurumBasvuruModel> SonIslenenBasvurular { get; set; } = new List<KurumBasvuruModel>();
        public List<KursOnayModel> KursOnaylari { get; set; } = new List<KursOnayModel>();
        public List<KursOnayModel> BekleyenKursOnaylari { get; set; } = new List<KursOnayModel>();
        public List<DestekTalepModel> Destekler { get; set; } = new List<DestekTalepModel>();
        public List<DestekTalepModel> AcikDestekKayitlari { get; set; } = new List<DestekTalepModel>();
        public List<GeriBildirimTalepModel> GeriBildirimler { get; set; } = new List<GeriBildirimTalepModel>();
        public List<GeriBildirimTalepModel> AcikGeriBildirimKayitlari { get; set; } = new List<GeriBildirimTalepModel>();
        public List<DashboardActivityModel> SonAktiviteler { get; set; } = new List<DashboardActivityModel>();
    }

    public class DashboardActivityModel
    {
        public string Tip { get; set; }
        public string Baslik { get; set; }
        public string Aciklama { get; set; }
        public string IslemYapanAd { get; set; }
        public string Durum { get; set; }
        public DateTime Tarih { get; set; }
    }

    public class KurumBasvuruModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string VergiNo { get; set; }
        public string Email { get; set; }
        public string Telefon { get; set; }
        public string Adres { get; set; }
        public string Aciklama { get; set; }
        public byte OnayDurumu { get; set; }
        public DateTime BasvuruTarihi { get; set; }
        public string SonIslemNotu { get; set; }
        public DateTime? SonIslemTarihi { get; set; }
        public string SonIslemYapanAd { get; set; }
        public string Sehir { get; set; }
        public int KursSayisi { get; set; }
        public bool HesapAktif { get; set; }
    }

    public class KurumListViewModel
    {
        public string AramaMetni { get; set; }
        public int? Durum { get; set; }
        public string Sehir { get; set; }
        public string Email { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int ToplamKurum { get; set; }
        public int OnayliKurum { get; set; }
        public int BekleyenKurum { get; set; }
        public int EngelliKurum { get; set; }
        public List<KurumBasvuruModel> Kurumlar { get; set; } = new List<KurumBasvuruModel>();
    }

    public class KurumNotModel
    {
        public int Id { get; set; }
        public string NotMetni { get; set; }
        public string YazanAd { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    public class KurumGecmisModel
    {
        public string Baslik { get; set; }
        public string Detay { get; set; }
        public string IslemYapanAd { get; set; }
        public DateTime IslemTarihi { get; set; }
    }

    public class KurumBekleyenBakiyePersonelSatir
    {
        public int Id { get; set; }
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
        public int? SiparisId { get; set; }
        public decimal Tutar { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime SerbestKalmaTarihi { get; set; }
        public byte Durum { get; set; }
        public string IadeTalepAciklama { get; set; }
        public bool IadeTalebi => Durum == KurumBekleyenDurum.IadeTalep;
    }

    public class KurumDetayViewModel
    {
        public KurumBasvuruModel Kurum { get; set; } = new KurumBasvuruModel();
        public bool HesapAktif { get; set; }
        public List<KurumNotModel> Notlar { get; set; } = new List<KurumNotModel>();
        public List<KursYonetimModel> Kurslar { get; set; } = new List<KursYonetimModel>();
        public List<KurumGecmisModel> Gecmis { get; set; } = new List<KurumGecmisModel>();
        public List<KurumUrunYetkiSatiriModel> UrunIzinleri { get; set; } = new List<KurumUrunYetkiSatiriModel>();
        public bool IlanOzetHazir { get; set; }
        public int IlanToplam { get; set; }
        public int IlanAktif { get; set; }
        public int IlanTaslak { get; set; }
        public int IlanSilindi { get; set; }
        public bool BakiyeTablosuHazir { get; set; }
        public decimal Bakiye { get; set; }
        public decimal MinBakiyeLimit { get; set; }
        public List<KurumBakiyeHareketSatir> BakiyeHareketleri { get; set; } = new List<KurumBakiyeHareketSatir>();
    }

    public class KursYonetimModel
    {
        public int Id { get; set; }
        public int KurumId { get; set; }
        public string Ad { get; set; }
        public string KursSlug { get; set; }
        public string KurumAd { get; set; }
        public decimal Fiyat { get; set; }
        public bool Aktif { get; set; }
        public bool Online { get; set; }
        public string KisaAciklama { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public byte? SonOnayDurumu { get; set; }
        public string SonOnayNotu { get; set; }
        public DateTime? TalepTarihi { get; set; }
        public DateTime? IslemTarihi { get; set; }
        public string SonIslemYapanAd { get; set; }
    }

    public class KursYonetimListViewModel
    {
        public string AramaMetni { get; set; }
        public int? KurumId { get; set; }
        public bool? Aktif { get; set; }
        public byte? OnayDurumu { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int ToplamKurs { get; set; }
        public int AktifKurs { get; set; }
        public int BekleyenKurs { get; set; }
        public List<SelectListItem> KurumSecenekleri { get; set; } = new List<SelectListItem>();
        public List<KursYonetimModel> Kurslar { get; set; } = new List<KursYonetimModel>();
    }

    public class KursOnayModel
    {
        public int Id { get; set; }
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KursSlug { get; set; }
        public string KurumAd { get; set; }
        public string KurumEmail { get; set; }
        public string KursOzeti { get; set; }
        public decimal Fiyat { get; set; }
        public byte Durum { get; set; }
        public string Aciklama { get; set; }
        public DateTime TalepTarihi { get; set; }
        public DateTime? IslemTarihi { get; set; }
        public string IslemYapanAd { get; set; }
    }

    public class KursOnayListViewModel
    {
        public byte? Durum { get; set; }
        public string AramaMetni { get; set; }
        public string Baslangic { get; set; }
        public string Bitis { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int BekleyenSayisi { get; set; }
        public int OnayliSayisi { get; set; }
        public int ReddedilenSayisi { get; set; }
        public List<KursOnayModel> Kayitlar { get; set; } = new List<KursOnayModel>();
    }

    public class PersonelModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string Email { get; set; }
        public int Rol { get; set; }
        public bool Aktif { get; set; }
        public DateTime KayitTarihi { get; set; }
        public DateTime? SonGirisTarihi { get; set; }
        public int? UstKullaniciId { get; set; }
        public string UstAdSoyad { get; set; }
        public List<RolModel> AtanmisRoller { get; set; } = new List<RolModel>();
        public string AdSoyad
        {
            get { return (Ad + " " + Soyad).Trim(); }
        }
    }

    public class PersonelListViewModel
    {
        public string AramaMetni { get; set; }
        public string HesapTipi { get; set; }
        public bool? Aktif { get; set; }
        public int? RolId { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int Toplam { get; set; }
        public int AdminSayisi { get; set; }
        public int AktifSayisi { get; set; }
        public List<PersonelModel> Personeller { get; set; } = new List<PersonelModel>();
        public List<RolModel> TumRoller { get; set; } = new List<RolModel>();
        public bool HiyerarsiKisitli { get; set; }
        public List<SelectListItem> UstSecenekleriPersonelEkle { get; set; } = new List<SelectListItem>();
    }

    public class RolModel
    {
        public int Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public string Aciklama { get; set; }
        public bool SistemSablonu { get; set; }
        public bool Aktif { get; set; }
        public int YetkiSayisi { get; set; }
        public int AtananKullaniciSayisi { get; set; }
        public DateTime? AtamaTarihi { get; set; }
        public bool KaldirilabilirMi { get; set; } = true;
    }

    public class PersonelDetayViewModel
    {
        public PersonelModel Personel { get; set; } = new PersonelModel();
        public List<RolModel> TumRoller { get; set; } = new List<RolModel>();
        public List<RolModel> AtanmisRoller { get; set; } = new List<RolModel>();
        public List<RolModel> KalanRoller { get; set; } = new List<RolModel>();
        public int EfektifYetkiSayisi { get; set; }
        public List<PersonelYetkiOzetModel> EfektifYetkiOzeti { get; set; } = new List<PersonelYetkiOzetModel>();
        public List<SelectListItem> UstYoneticiSecenekleri { get; set; } = new List<SelectListItem>();
        public bool PersonelUzerindeYonetim { get; set; }
        public bool PersonelSifreSifirlayabilir { get; set; }
    }

    public class RolListViewModel
    {
        public string AramaMetni { get; set; }
        public bool? Aktif { get; set; }
        public int ToplamRol { get; set; }
        public int AktifRol { get; set; }
        public int OzelRol { get; set; }
        public List<RolModel> Roller { get; set; } = new List<RolModel>();
    }

    public class RolDetayViewModel
    {
        public RolModel Rol { get; set; } = new RolModel();
        public int ToplamYetki { get; set; }
        public int ToplamAtananPersonel { get; set; }
        public List<PersonelModel> AtananPersoneller { get; set; } = new List<PersonelModel>();
        public List<RolModulYetkiGrubu> Moduller { get; set; } = new List<RolModulYetkiGrubu>();
    }

    public class RolModulYetkiGrubu
    {
        public string ModulKod { get; set; }
        public string ModulAd { get; set; }
        public string ModulAciklama { get; set; }
        public List<RolYetkiSecimModel> Yetkiler { get; set; } = new List<RolYetkiSecimModel>();
    }

    public class RolYetkiSecimModel
    {
        public string Kod { get; set; }
        public string Ad { get; set; }
        public string Aciklama { get; set; }
        public bool OzelAksiyon { get; set; }
        public bool Secili { get; set; }
    }

    public class PersonelYetkiOzetModel
    {
        public string ModulKod { get; set; }
        public string ModulAd { get; set; }
        public List<string> Yetkiler { get; set; } = new List<string>();
    }

    public class PersonelKategoriOption
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public int? UstKategoriId { get; set; }
        public int Sira { get; set; }
    }

    public class PersonelUrunModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public int KategoriId { get; set; }
        public string KategoriAd { get; set; }
        public decimal VarsayilanFiyat { get; set; }
        public bool Online { get; set; }
        public bool Aktif { get; set; }
        public int YetkiliKurumSayisi { get; set; }
        public int AktifIlanSayisi { get; set; }
    }

    public class PersonelUrunFormModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal? VarsayilanFiyat { get; set; }
        public int KategoriId { get; set; }
        public List<int> KategoriIds { get; set; } = new List<int>();
        public bool Online { get; set; }
        public string KapakGorsel { get; set; }
        public bool Aktif { get; set; }
        /// <summary>Kurum ilan acarken gosterilir; genel ilan sayfasinda yer almaz.</summary>
        public string KurumIcinNot { get; set; }
        public List<PersonelKategoriOption> KategoriSecenekleri { get; set; } = new List<PersonelKategoriOption>();
    }

    public class PersonelUrunListViewModel
    {
        public string AramaMetni { get; set; }
        public int? KategoriId { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public List<PersonelKategoriOption> KategoriSecenekleri { get; set; } = new List<PersonelKategoriOption>();
        public List<PersonelUrunModel> Urunler { get; set; } = new List<PersonelUrunModel>();
    }

    public class UrunYetkiliKurumlarViewModel
    {
        public int UrunId { get; set; }
        public string UrunAd { get; set; }
        public List<UrunYetkiliKurumSatiri> Kurumlar { get; set; } = new List<UrunYetkiliKurumSatiri>();
    }

    public class UrunYetkiliKurumSatiri
    {
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
    }

    public class KurumUrunYetkiSatiriModel
    {
        public int UrunId { get; set; }
        public string UrunAd { get; set; }
        public string KategoriAd { get; set; }
        public decimal VarsayilanFiyat { get; set; }
        public bool Online { get; set; }
        public bool Aktif { get; set; }
        public bool KurumaAcik { get; set; }
    }

    public class KurumUrunYetkiYonetimViewModel
    {
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
        public string AramaMetni { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; } = 25;
        public int ToplamKayit { get; set; }
        public List<KurumUrunYetkiSatiriModel> Urunler { get; set; } = new List<KurumUrunYetkiSatiriModel>();
    }

    public class PersonelKategoriYonetimViewModel
    {
        public List<PersonelKategoriOption> Kategoriler { get; set; } = new List<PersonelKategoriOption>();
        public List<PersonelKategoriOption> UstKategoriSecenekleri { get; set; } = new List<PersonelKategoriOption>();
    }

    public class OgrenciModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string Email { get; set; }
        public bool Aktif { get; set; }
        public int KursSayisi { get; set; }
        public string AdSoyad
        {
            get { return (Ad + " " + Soyad).Trim(); }
        }
    }

    public class OgrenciListViewModel
    {
        public string AramaMetni { get; set; }
        public bool? Aktif { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int ToplamOgrenci { get; set; }
        public int AktifOgrenci { get; set; }
        public int KurssuzOgrenci { get; set; }
        public List<OgrenciModel> Ogrenciler { get; set; } = new List<OgrenciModel>();
    }

    public class OgrenciKursSatiri
    {
        public string KursAd { get; set; }
        public DateTime SatinAlmaTarihi { get; set; }
    }

    public class OgrenciSiparisOzetModel
    {
        public int SiparisId { get; set; }
        public decimal ToplamTutar { get; set; }
        public byte Durum { get; set; }
        public DateTime Tarih { get; set; }
    }

    public class OgrenciDetayViewModel
    {
        public OgrenciModel Ogrenci { get; set; } = new OgrenciModel();
        public decimal ToplamHarcama { get; set; }
        public List<OgrenciKursSatiri> Kurslar { get; set; } = new List<OgrenciKursSatiri>();
        public List<OgrenciSiparisOzetModel> SonSiparisler { get; set; } = new List<OgrenciSiparisOzetModel>();
    }

    public class OdemeModel
    {
        public int Id { get; set; }
        public string KullaniciEmail { get; set; }
        public decimal ToplamTutar { get; set; }
        public byte Durum { get; set; }
        public string OdemeYontemi { get; set; }
        public DateTime? OdemeTarihi { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    public class VitrinSliderTalepListViewModel
    {
        public bool TabloHazir { get; set; }
        public List<VitrinSliderTalepRowModel> Bekleyen { get; set; } = new List<VitrinSliderTalepRowModel>();
    }

    public class VitrinSliderTalepRowModel
    {
        public int Id { get; set; }
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KurumAd { get; set; }
        public decimal Tutar { get; set; }
        public DateTime BaslangicUtc { get; set; }
        public DateTime BitisUtc { get; set; }
        public string SliderGorselUrl { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    public class OdemeListViewModel
    {
        public string AramaMetni { get; set; }
        public byte? Durum { get; set; }
        public string Baslangic { get; set; }
        public string Bitis { get; set; }
        public int? KursId { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int ToplamSiparis { get; set; }
        public decimal OdenenTutar { get; set; }
        public int BekleyenSiparis { get; set; }
        public List<OdemeModel> Odemeler { get; set; } = new List<OdemeModel>();
    }

    public class OdemeKalemModel
    {
        public string KursAd { get; set; }
        public int Adet { get; set; }
        public decimal Fiyat { get; set; }
        public decimal SatirToplami
        {
            get { return Fiyat * Adet; }
        }
    }

    public class ZamanCizgisiItem
    {
        public string Baslik { get; set; }
        public string Aciklama { get; set; }
        public DateTime Tarih { get; set; }
    }

    public class OdemeDetayViewModel
    {
        public OdemeModel Odeme { get; set; } = new OdemeModel();
        public List<OdemeKalemModel> Kalemler { get; set; } = new List<OdemeKalemModel>();
        public List<ZamanCizgisiItem> ZamanCizgisi { get; set; } = new List<ZamanCizgisiItem>();
    }

    public class DestekTalepModel
    {
        public int Id { get; set; }
        public string Baslik { get; set; }
        public string Icerik { get; set; }
        public string AcanEmail { get; set; }
        public string AtananEmail { get; set; }
        public int AcanKullaniciId { get; set; }
        public int AcanKurumId { get; set; }
        public int AtananKullaniciId { get; set; }
        public byte Durum { get; set; }
        public string Cevap { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        public byte GonderenRol { get; set; }
        public string TalepKategori { get; set; }
        public string HazirBaslik { get; set; }
        public string KaynakUrl { get; set; }
    }

    public class DestekViewModel
    {
        public byte? Durum { get; set; }
        public byte? Rol { get; set; }
        public string Kategori { get; set; }
        public string AramaMetni { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int AcikTalep { get; set; }
        public int IslemdeTalep { get; set; }
        public int KapaliTalep { get; set; }
        public DestekTalepModel SeciliTalep { get; set; }
        public List<DestekTalepModel> Talepler { get; set; } = new List<DestekTalepModel>();
        public List<PersonelModel> Personeller { get; set; } = new List<PersonelModel>();
        public bool MesajTablosuHazir { get; set; }
        public bool SohbetKapali { get; set; }
        public bool MesajGonderebilir { get; set; }
        public int OturumKullaniciId { get; set; }
        public List<DestekTalepMesajSatir> Mesajlar { get; set; } = new List<DestekTalepMesajSatir>();
    }

    public class GeriBildirimTalepModel
    {
        public int Id { get; set; }
        public byte Tip { get; set; }
        public string Baslik { get; set; }
        public string Icerik { get; set; }
        public int? GonderenKullaniciId { get; set; }
        public byte GonderenRol { get; set; }
        public string GonderenAdSoyad { get; set; }
        public string GonderenEmail { get; set; }
        public string GonderenTelefon { get; set; }
        public string KaynakSayfa { get; set; }
        public string KaynakUrl { get; set; }
        public byte Durum { get; set; }
        public byte Oncelik { get; set; }
        public int? AtananPersonelId { get; set; }
        public string AtananPersonelAd { get; set; }
        public string PersonelNotu { get; set; }
        public string Cevap { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        public string TipText
        {
            get
            {
                if (Tip == 1) return "Bug";
                if (Tip == 2) return "Istek";
                if (Tip == 3) return "Oneri";
                if (Tip == 4) return "Sikayet";
                return "Geri Bildirim";
            }
        }
        public string DurumText
        {
            get
            {
                if (Durum == 1) return "Inceleniyor";
                if (Durum == 2) return "Cozuldu";
                if (Durum == 3) return "Kapatildi";
                return "Yeni";
            }
        }
        public string OncelikText
        {
            get
            {
                if (Oncelik == 3) return "Yuksek";
                if (Oncelik == 2) return "Orta";
                return "Normal";
            }
        }
        public string GonderenRolText
        {
            get
            {
                if (GonderenRol == 0) return "Ogrenci";
                if (GonderenRol == 1) return "Kurum";
                if (GonderenRol == 2 || GonderenRol == 3) return "Personel";
                return "Misafir";
            }
        }
    }

    public class GeriBildirimListViewModel
    {
        public byte? Tip { get; set; }
        public byte? Durum { get; set; }
        public byte? Rol { get; set; }
        public byte? Oncelik { get; set; }
        public int? AtananKullaniciId { get; set; }
        public string AramaMetni { get; set; }
        public string Siralama { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }
        public PersonelSayfalamaViewModel Sayfalama { get; set; }
        public int YeniKayit { get; set; }
        public int IncelenenKayit { get; set; }
        public int CozulenKayit { get; set; }
        public int KapaliKayit { get; set; }
        public int BugSayisi { get; set; }
        public int YuksekOncelikSayisi { get; set; }
        public GeriBildirimTalepModel SeciliKayit { get; set; }
        public List<GeriBildirimTalepModel> Kayitlar { get; set; } = new List<GeriBildirimTalepModel>();
        public List<PersonelModel> Personeller { get; set; } = new List<PersonelModel>();
    }

    public class SliderYonetimViewModel
    {
        public bool TabloHazir { get; set; }
        public bool YeniKolonlarHazir { get; set; }
        public List<kursolog.Helpers.VitrinKampanyaYonetimSatir> Kampanyalar { get; set; } = new List<kursolog.Helpers.VitrinKampanyaYonetimSatir>();
    }

    public class PersonelSliderFormViewModel
    {
        public int? Id { get; set; }
        public byte Alan { get; set; } = kursolog.Helpers.VitrinKampanyaAlanlari.HomeHeroSlider;
        public string Baslik { get; set; }
        public string YonlendirmeUrl { get; set; }
        public string SliderGorselUrl { get; set; }
        public byte HedefTip { get; set; } = kursolog.Helpers.VitrinKampanyaHedefTip.TumTurkiye;
        public string HedefKodlar { get; set; }
        public DateTime BaslangicUtc { get; set; } = DateTime.UtcNow.Date;
        public DateTime BitisUtc { get; set; } = DateTime.UtcNow.Date.AddDays(7);
        public byte OlusturanRol { get; set; } = kursolog.Helpers.VitrinKampanyaOlusturanRol.Personel;
    }

    public class KuponFormViewModel
    {
        public int? Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public string Aciklama { get; set; }
        public byte IndirimTipi { get; set; } = KuponIndirimTipi.Yuzde;
        public decimal IndirimDeger { get; set; }
        public decimal? MaxIndirimTavanTry { get; set; }
        public decimal? MinSepetTutarTry { get; set; }
        public byte Finansman { get; set; } = KuponFinansman.Platform;
        public int? OlusturanKurumId { get; set; }
        public bool KurumFinansmanKilitli { get; set; }
        public DateTime? BaslangicUtc { get; set; }
        public DateTime? BitisUtc { get; set; }
        public int? ToplamKullanimLimit { get; set; }
        public int? KullaniciBasiLimit { get; set; } = 1;
        public bool KullaniciAktifEdebilir { get; set; }
        public bool Gizli { get; set; }
        public string BannerMetin { get; set; }
        public bool Aktif { get; set; } = true;
        public List<int> SeciliIlanIds { get; set; } = new List<int>();
        public List<int> SeciliKurumIds { get; set; } = new List<int>();
        public List<int> SeciliKategoriIds { get; set; } = new List<int>();
        public List<KuponHedefSatir> Hedefler { get; set; } = new List<KuponHedefSatir>();
        public List<KuponSelectItem> Kurumlar { get; set; } = new List<KuponSelectItem>();
        public List<KuponSelectItem> Kategoriler { get; set; } = new List<KuponSelectItem>();
        public List<KuponSelectItem> Ilanlar { get; set; } = new List<KuponSelectItem>();
    }

    public class KuponSelectItem
    {
        public int Id { get; set; }
        public string Ad { get; set; }
    }

    public class KuponDetayViewModel
    {
        public KuponOzet Kupon { get; set; }
        public List<KuponKullanimSatir> Kullanimlar { get; set; } = new List<KuponKullanimSatir>();
        public Dictionary<string, string> HedefAdlari { get; set; } = new Dictionary<string, string>();
    }

    public class AuthorizePersonelAttribute : AuthorizeAttribute
    {
        private static readonly HashSet<string> SifreDegisimiIzinliAksiyonlar =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Giris", "SifreDegistir", "Cikis" };

        protected override bool AuthorizeCore(System.Web.HttpContextBase httpContext)
        {
            if (httpContext.Session == null || httpContext.Session["UserId"] == null) return false;
            var rol = httpContext.Session["UserRol"] as int?;
            return rol.HasValue && rol.Value >= 2;
        }

        public override void OnAuthorization(AuthorizationContext filterContext)
        {
            base.OnAuthorization(filterContext);
            if (filterContext.Result != null) return;

            var session = filterContext.HttpContext?.Session;
            if (session?["UserId"] == null) return;
            if (!PersonelSifreHelper.OturumdaZorunluMu(session)) return;

            var controller = filterContext.ActionDescriptor.ControllerDescriptor.ControllerName;
            var action = filterContext.ActionDescriptor.ActionName;
            if (string.Equals(controller, "Personel", StringComparison.OrdinalIgnoreCase)
                && SifreDegisimiIzinliAksiyonlar.Contains(action))
                return;

            filterContext.Result = new RedirectToRouteResult(
                new System.Web.Routing.RouteValueDictionary(new { controller = "Personel", action = "SifreDegistir" }));
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            filterContext.Result = new RedirectResult("~/Personel/Giris");
        }
    }
}
