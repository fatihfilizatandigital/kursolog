using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.Mvc;
using kursolog.Helpers;
using kursolog.Models;
using Newtonsoft.Json;

namespace kursolog.Controllers
{
    public class HomeController : Controller
    {
        private static string ConnStr => Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
            ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;
        public ActionResult Index(string q = null, string sehir = null, string ilce = null, double? lat = null, double? lng = null, int? populer = null,
            int? kategoriId = null, decimal? fiyatMin = null, decimal? fiyatMax = null, int? puanMin = null, string egitim = null, string sonucTuru = null,
            int? anaKategoriId = null, int? altKategoriId = null, int? kurumId = null, string siralama = null)
        {
            if (!string.IsNullOrWhiteSpace(q) || !string.IsNullOrWhiteSpace(sehir) || !string.IsNullOrWhiteSpace(ilce) || lat.HasValue || lng.HasValue
                || fiyatMin.HasValue || fiyatMax.HasValue || puanMin.HasValue || !string.IsNullOrWhiteSpace(egitim)
                || !string.IsNullOrWhiteSpace(sonucTuru) || anaKategoriId.HasValue || altKategoriId.HasValue || kurumId.HasValue)
            {
                return RedirectToAction("Ara", new
                {
                    q,
                    sehir,
                    ilce,
                    lat,
                    lng,
                    fiyatMin,
                    fiyatMax,
                    puanMin,
                    egitim,
                    sonucTuru,
                    anaKategoriId,
                    altKategoriId,
                    kurumId,
                    siralama
                });
            }
            if (kategoriId.HasValue)
                return RedirectToRoutePermanent("KategoriKurslar", new { id = kategoriId.Value, q, sehir, ilce, lat, lng, fiyatMin, fiyatMax, puanMin, egitim });
            var populerTumListe = populer == 1;
            var tumTake = populerTumListe ? 24 : 12;
            if (puanMin.HasValue && (puanMin.Value < 1 || puanMin.Value > 5))
                puanMin = null;
            if (fiyatMin.HasValue && fiyatMax.HasValue && fiyatMin.Value > fiyatMax.Value)
            {
                var swap = fiyatMin;
                fiyatMin = fiyatMax;
                fiyatMax = swap;
            }
            var egitimNorm = string.IsNullOrWhiteSpace(egitim) ? null : egitim.Trim().ToLowerInvariant();
            var sonucTuruNorm = NormalizeResultType(sonucTuru);
            var model = new HomeIndexViewModel
            {
                AramaMetni = q,
                SecilenSehir = sehir,
                SecilenIlce = ilce,
                YakinEnlem = lat,
                YakinBoylam = lng,
                YakinKm = null,
                PopulerTumListe = populerTumListe,
                SearchFilter = new SearchFilterState
                {
                    Query = q,
                    Sehir = sehir,
                    Ilce = ilce,
                    Lat = lat,
                    Lng = lng,
                    FiyatMin = fiyatMin,
                    FiyatMax = fiyatMax,
                    PuanMin = puanMin,
                    Egitim = egitimNorm,
                    SonucTuru = sonucTuruNorm,
                    AnaKategoriId = anaKategoriId,
                    AltKategoriId = altKategoriId,
                    KurumId = kurumId
                }
            };

            try
            {
                model.Kategoriler = GetKategoriler();
                PopulateCategoryFilterOptions(model.SearchFilter, model.Kategoriler);
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    if (AuctionRepository.AcikArtirmaTablolariHazir(conn))
                        model.SpotlightAuctions = AuctionRepository.GetHomepageAuctions(conn, 2);
                }
                model.SearchMode = false;
                model.SliderKurslar = MergeHomeKursWithSponsor(VitrinKampanyaAlanlari.HomeHeroSlider, 2, 6, q, sehir, ilce, lat, lng, populerSirala: true);
                model.PopulerKurslar = MergeHomeKursWithSponsor(VitrinKampanyaAlanlari.PopulerSlider, 2, 4, q, sehir, ilce, lat, lng, populerSirala: true);
                model.TumKurslar = GetKurslar(q, tumTake, sehir, ilce, lat, lng, populerSirala: populerTumListe);
                model.BulunanKurumlar = GetKurumlarArama(q, 8);
                model.PopulerKurumlar = GetPopulerKurumlar(8);
                model.SahipOlunanKursIdleri = GetOgrenciKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
                model.FavoriKursIdleri = GetOgrenciFavoriKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
            }
            catch (Exception ex)
            {
                ViewBag.HomeDebugError = ex.GetType().FullName + ": " + ex.Message;
            }

            if (model.FavoriKursIdleri == null) model.FavoriKursIdleri = new HashSet<int>();
            if (model.SahipOlunanKursIdleri == null) model.SahipOlunanKursIdleri = new HashSet<int>();
            FavoriDurumlariniIsaretle(model.SliderKurslar, model.FavoriKursIdleri);
            FavoriDurumlariniIsaretle(model.PopulerKurslar, model.FavoriKursIdleri);
            FavoriDurumlariniIsaretle(model.TumKurslar, model.FavoriKursIdleri);
            if (model.SearchResults != null)
                FavoriDurumlariniIsaretle(model.SearchResults.Courses, model.FavoriKursIdleri);

            return View(model);
        }

        public ActionResult Ara(string q = null, string sehir = null, string ilce = null, double? lat = null, double? lng = null,
            decimal? fiyatMin = null, decimal? fiyatMax = null, int? puanMin = null, string egitim = null, string sonucTuru = null,
            int? anaKategoriId = null, int? altKategoriId = null, int? kurumId = null, string siralama = null)
        {
            if (puanMin.HasValue && (puanMin.Value < 1 || puanMin.Value > 5))
                puanMin = null;
            if (fiyatMin.HasValue && fiyatMax.HasValue && fiyatMin.Value > fiyatMax.Value)
            {
                var swap = fiyatMin;
                fiyatMin = fiyatMax;
                fiyatMax = swap;
            }

            var egitimNorm = string.IsNullOrWhiteSpace(egitim) ? null : egitim.Trim().ToLowerInvariant();
            var sonucTuruNorm = NormalizeResultType(sonucTuru);
            var sortNorm = NormalizeSortType(siralama);
            var model = new HomeIndexViewModel
            {
                SearchMode = true,
                AramaMetni = q,
                SecilenSehir = sehir,
                SecilenIlce = ilce,
                YakinEnlem = lat,
                YakinBoylam = lng,
                SearchFilter = new SearchFilterState
                {
                    Query = q,
                    Sehir = sehir,
                    Ilce = ilce,
                    Lat = lat,
                    Lng = lng,
                    FiyatMin = fiyatMin,
                    FiyatMax = fiyatMax,
                    PuanMin = puanMin,
                    Egitim = egitimNorm,
                    SonucTuru = sonucTuruNorm,
                    AnaKategoriId = anaKategoriId,
                    AltKategoriId = altKategoriId,
                    KurumId = kurumId,
                    Siralama = sortNorm
                }
            };

            try
            {
                model.Kategoriler = GetKategoriler();
                PopulateCategoryFilterOptions(model.SearchFilter, model.Kategoriler);
                model.SearchResults = SearchCoursesAndInstitutions(q, sehir, ilce, lat, lng, fiyatMin, fiyatMax, puanMin, egitimNorm, sonucTuruNorm, anaKategoriId, altKategoriId, kurumId, sortNorm);
                if (model.SearchResults != null)
                {
                    model.SearchFilter = model.SearchResults.FilterState ?? model.SearchFilter;
                    PopulateCategoryFilterOptions(model.SearchFilter, model.Kategoriler);
                }
                model.SahipOlunanKursIdleri = GetOgrenciKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
                model.FavoriKursIdleri = GetOgrenciFavoriKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
            }
            catch (Exception ex)
            {
                ViewBag.HomeDebugError = ex.GetType().FullName + ": " + ex.Message;
            }

            FavoriDurumlariniIsaretle(model.SearchResults.Courses, model.FavoriKursIdleri);
            return View("Arama", model);
        }

        public ActionResult KategoriKurslar(int id, string q = null, string sehir = null, string ilce = null, double? lat = null, double? lng = null,
            decimal? fiyatMin = null, decimal? fiyatMax = null, int? puanMin = null, string egitim = null)
        {
            var kategoriAd = GetKategoriAdById(id);
            if (string.IsNullOrEmpty(kategoriAd))
                return HttpNotFound();
            if (puanMin.HasValue && (puanMin.Value < 1 || puanMin.Value > 5))
                puanMin = null;
            if (fiyatMin.HasValue && fiyatMax.HasValue && fiyatMin.Value > fiyatMax.Value)
            {
                var t = fiyatMin;
                fiyatMin = fiyatMax;
                fiyatMax = t;
            }
            var egitimNorm = string.IsNullOrWhiteSpace(egitim) ? null : egitim.Trim().ToLowerInvariant();
            const int take = 60;
            var kurslar = GetKurslar(q ?? "", take, sehir, ilce, lat, lng, populerSirala: false, id, fiyatMin, fiyatMax, puanMin, egitimNorm);
            var vm = new KategoriKurslarViewModel
            {
                KategoriId = id,
                KategoriAd = kategoriAd,
                AramaMetni = q,
                SecilenSehir = sehir,
                SecilenIlce = ilce,
                YakinEnlem = lat,
                YakinBoylam = lng,
                FiyatMin = fiyatMin,
                FiyatMax = fiyatMax,
                PuanMin = puanMin,
                Egitim = egitimNorm,
                Kurslar = kurslar
            };
            vm.SahipOlunanKursIdleri = GetOgrenciKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
            vm.FavoriKursIdleri = GetOgrenciFavoriKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
            FavoriDurumlariniIsaretle(vm.Kurslar, vm.FavoriKursIdleri);
            ViewBag.Title = kategoriAd + " kursları";
            return View(vm);
        }

        private static HashSet<int> GetOgrenciKursIdleri(int? kullaniciId, int? rol)
        {
            var set = new HashSet<int>();
            if (!kullaniciId.HasValue || rol != 0) return set;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT KursId FROM dbo.OgrenciKurs WHERE KullaniciId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read()) set.Add(r.GetInt32(0));
                    }
                }
            }
            return set;
        }

        private static HashSet<int> GetOgrenciFavoriKursIdleri(int? kullaniciId, int? rol)
        {
            var set = new HashSet<int>();
            if (!kullaniciId.HasValue || rol != 0) return set;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursFavoriTablosuVarMi(conn)) return set;
                using (var cmd = new SqlCommand("SELECT KursId FROM dbo.KursFavori WHERE KullaniciId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read()) set.Add(r.GetInt32(0));
                    }
                }
            }
            return set;
        }

        private static void FavoriDurumlariniIsaretle(IEnumerable<KursKartModel> kurslar, HashSet<int> favoriIds)
        {
            if (kurslar == null || favoriIds == null) return;
            foreach (var kurs in kurslar)
            {
                if (kurs != null) kurs.FavorilendiMi = favoriIds.Contains(kurs.Id);
            }
        }

        private static string GetKategoriAdById(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT Ad FROM dbo.Kategori WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    var o = cmd.ExecuteScalar();
                    if (o == null || o is DBNull) return null;
                    return Convert.ToString(o);
                }
            }
        }

        private static bool KursOrtalamaPuanKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'OrtalamaPuan')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool KursFavoriTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KursFavori', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static string KursListesiEkFiltreSql(SqlConnection conn, out bool puanFiltreDestekli)
        {
            puanFiltreDestekli = KursOrtalamaPuanKolonuVarMi(conn);
            var kkTab = KursKategoriTablosuVarMi(conn);
            var kategoriSql = kkTab
                ? @"AND (
  @kid IS NULL
  OR k.KategoriId = @kid
  OR EXISTS (SELECT 1 FROM dbo.KursKategori kkfil WHERE kkfil.KursId = k.Id AND kkfil.KategoriId = @kid)
  OR EXISTS (
    SELECT 1 FROM dbo.Kategori chfil
    WHERE chfil.UstKategoriId = @kid
      AND (k.KategoriId = chfil.Id OR EXISTS (SELECT 1 FROM dbo.KursKategori kkc2 WHERE kkc2.KursId = k.Id AND kkc2.KategoriId = chfil.Id))
  )
)"
                : @"AND (
  @kid IS NULL
  OR k.KategoriId = @kid
  OR EXISTS (SELECT 1 FROM dbo.Kategori chfil WHERE chfil.UstKategoriId = @kid AND k.KategoriId = chfil.Id)
)";
            var puanSql = puanFiltreDestekli
                ? "AND (@pmin IS NULL OR (k.OrtalamaPuan IS NOT NULL AND k.OrtalamaPuan >= @pmin AND k.DegerlendirmeSayisi > 0))"
                : "";
            return kategoriSql + @"
AND (@fmin IS NULL OR k.Fiyat >= @fmin)
AND (@fmax IS NULL OR k.Fiyat <= @fmax)
" + puanSql + @"
AND (@egitim IS NULL OR @egitim = N'' OR (@egitim = N'online' AND k.Online = 1) OR (@egitim = N'orgun' AND k.Online = 0))
";
        }

        private static void KursListesiEkFiltreParametreleriEkle(SqlCommand cmd, int? kategoriId, decimal? fiyatMin, decimal? fiyatMax, int? puanMin, string egitim, bool puanFiltreDestekli)
        {
            cmd.Parameters.AddWithValue("@kid", kategoriId.HasValue ? (object)kategoriId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@fmin", fiyatMin.HasValue ? (object)fiyatMin.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@fmax", fiyatMax.HasValue ? (object)fiyatMax.Value : DBNull.Value);
            if (puanFiltreDestekli)
                cmd.Parameters.AddWithValue("@pmin", puanMin.HasValue ? (object)puanMin.Value : DBNull.Value);
            var eg = string.IsNullOrWhiteSpace(egitim) ? (object)DBNull.Value : egitim.Trim().ToLowerInvariant();
            cmd.Parameters.AddWithValue("@egitim", eg);
        }

        private static string NormalizeResultType(string sonucTuru)
        {
            var value = string.IsNullOrWhiteSpace(sonucTuru) ? string.Empty : sonucTuru.Trim().ToLowerInvariant();
            return value == "courses" || value == "kurumlar" || value == "institutions" ? value : "all";
        }

        private static string NormalizeSortType(string siralama)
        {
            var value = string.IsNullOrWhiteSpace(siralama) ? "default" : siralama.Trim().ToLowerInvariant();
            return value == "fiyat_artan" || value == "fiyat_azalan" || value == "puan" ? value : "default";
        }

        private static void PopulateCategoryFilterOptions(SearchFilterState filter, List<KategoriSidebarModel> kategoriler)
        {
            if (filter == null) return;
            var list = kategoriler ?? new List<KategoriSidebarModel>();
            filter.AnaKategoriSecenekleri = list;
            var tum = FlattenKategoriTree(list);
            KategoriSidebarModel secili = null;
            if (filter.AltKategoriId.HasValue)
                secili = tum.FirstOrDefault(x => x.Id == filter.AltKategoriId.Value);
            if (secili == null && filter.AnaKategoriId.HasValue)
                secili = tum.FirstOrDefault(x => x.Id == filter.AnaKategoriId.Value);

            if (secili == null)
            {
                filter.AltKategoriSecenekleri = list;
                filter.SeciliAnaKategoriAd = null;
                return;
            }

            var kok = secili;
            while (kok != null && kok.UstKategoriId.HasValue)
            {
                var parent = tum.FirstOrDefault(x => x.Id == kok.UstKategoriId.Value);
                if (parent == null) break;
                kok = parent;
            }
            filter.AnaKategoriId = kok != null ? (int?)kok.Id : filter.AnaKategoriId;
            filter.SeciliAnaKategoriAd = kok != null ? kok.Ad : null;
            filter.AltKategoriId = secili.Id == filter.AnaKategoriId ? (int?)null : secili.Id;
            filter.AltKategoriSecenekleri = secili.AltKategoriler ?? new List<KategoriSidebarModel>();
        }

        private static List<KategoriSidebarModel> FlattenKategoriTree(IEnumerable<KategoriSidebarModel> root)
        {
            var list = new List<KategoriSidebarModel>();
            var stack = new Stack<KategoriSidebarModel>((root ?? Enumerable.Empty<KategoriSidebarModel>()).Reverse());
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                list.Add(node);
                if (node.AltKategoriler == null) continue;
                for (var i = node.AltKategoriler.Count - 1; i >= 0; i--)
                    stack.Push(node.AltKategoriler[i]);
            }
            return list;
        }

        public ActionResult KursDetay(int id)
        {
            int? uid = Session["UserId"] as int?;
            int? rol = Session["UserRol"] as int?;
            var model = GetKursDetay(id, uid, rol);
            if (model == null) return HttpNotFound();
            if (!string.IsNullOrWhiteSpace(model.Slug))
                return RedirectToRoutePermanent("KursSlug", new { slug = model.Slug, id = model.Id });
            ViewBag.PanelKupon = ResolvePanelKuponForKurs(uid, rol, model.Id);
            return View(model);
        }

        public ActionResult Kurs(string slug, int id)
        {
            int? uid = Session["UserId"] as int?;
            int? rol = Session["UserRol"] as int?;
            var model = GetKursDetay(id, uid, rol);
            if (model == null) return HttpNotFound();
            if (!string.IsNullOrWhiteSpace(model.Slug)
                && !string.Equals((model.Slug ?? string.Empty).Trim(), (slug ?? string.Empty).Trim(), StringComparison.Ordinal))
                return RedirectToRoutePermanent("KursSlug", new { slug = model.Slug, id = model.Id });
            ViewBag.PanelKupon = ResolvePanelKuponForKurs(uid, rol, model.Id);
            return View("KursDetay", model);
        }

        private kursolog.Helpers.KuponOzet ResolvePanelKuponForKurs(int? uid, int? rol, int kursId)
        {
            if (!uid.HasValue || !rol.HasValue || rol.Value != 0) return null;
            try
            {
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    if (!kursolog.Helpers.KuponHelper.TabloVarMi(conn)) return null;
                    return kursolog.Helpers.KuponHelper.GetKursIcinPanelKuponu(conn, uid.Value, kursId);
                }
            }
            catch
            {
                return null;
            }
        }

        public ActionResult KurumDetay(int id)
        {
            var slug = GetKurumSlugById(id);
            if (!string.IsNullOrWhiteSpace(slug))
                return RedirectToRoutePermanent("KurumSlug", new { slug });
            var model = GetKurumSayfa(id);
            if (model == null) return HttpNotFound();
            return View(model);
        }

        public ActionResult Kurum(string slug)
        {
            var model = GetKurumSayfaBySlug(slug);
            if (model == null) return HttpNotFound();
            if (!string.Equals(model.Slug ?? string.Empty, (slug ?? string.Empty).Trim(), StringComparison.Ordinal))
                return RedirectToRoutePermanent("KurumSlug", new { slug = model.Slug });
            return View("KurumDetay", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIletisimGonder(int kurumId, string adSoyad, string email, string telefon, string konu, string mesaj)
        {
            adSoyad = (adSoyad ?? "").Trim();
            email = (email ?? "").Trim();
            telefon = (telefon ?? "").Trim();
            konu = (konu ?? "").Trim();
            mesaj = (mesaj ?? "").Trim();

            if (string.IsNullOrWhiteSpace(adSoyad) || string.IsNullOrWhiteSpace(mesaj))
            {
                TempData["KurumDetayMesaj"] = "Ad soyad ve mesaj alani zorunludur.";
                return KurumDetaySonrasiYonlendir(kurumId);
            }
            if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(telefon))
            {
                TempData["KurumDetayMesaj"] = "Iletisim icin e-posta veya telefon girin.";
                return KurumDetaySonrasiYonlendir(kurumId);
            }
            if (mesaj.Length > 4000) mesaj = mesaj.Substring(0, 4000);

            // Basit rate limit: ayni oturumdan 60sn icinde 1 mesaj
            var sonGonderim = Session["KurumIletisimSonGonderim"] as DateTime?;
            if (sonGonderim.HasValue && (DateTime.UtcNow - sonGonderim.Value).TotalSeconds < 60)
            {
                TempData["KurumDetayMesaj"] = "Cok kisa surede tekrar mesaj gonderiyorsunuz. Lutfen biraz bekleyin.";
                return KurumDetaySonrasiYonlendir(kurumId);
            }

            int? gonderenUid = Session["UserId"] as int?;
            var ip = Request != null && Request.UserHostAddress != null ? Request.UserHostAddress : null;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!kursolog.Helpers.KurumProfilDetayHelper.IletisimMesajTablosuVarMi(conn))
                {
                    TempData["KurumDetayMesaj"] = "Iletisim formu altyapisi henuz hazir degil.";
                    return KurumDetaySonrasiYonlendir(kurumId);
                }
                kursolog.Helpers.KurumProfilDetayHelper.IletisimMesajKaydet(conn, null, kurumId, adSoyad, email, telefon, konu, mesaj, gonderenUid, ip);
            }
            Session["KurumIletisimSonGonderim"] = DateTime.UtcNow;
            TempData["KurumDetayMesaj"] = "Mesajiniz iletildi. Kurum size geri donus yapacaktir.";
            return KurumDetaySonrasiYonlendir(kurumId);
        }

        private ActionResult KurumDetaySonrasiYonlendir(int kurumId)
        {
            var slug = GetKurumSlugById(kurumId);
            if (!string.IsNullOrWhiteSpace(slug))
                return RedirectToRoute("KurumSlug", new { slug });
            return RedirectToAction("KurumDetay", new { id = kurumId });
        }

        public ActionResult About()
        {
            ViewBag.Message = "Your application description page.";

            return View();
        }

        public ActionResult Contact()
        {
            ViewBag.Message = "Your contact page.";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GeriBildirimGonder(byte? tip, string baslik, string icerik, string adSoyad, string email, string telefon, string kaynakSayfa, string kaynakUrl)
        {
            var tipDegeri = NormalizeGeriBildirimTip(tip);
            baslik = (baslik ?? string.Empty).Trim();
            icerik = (icerik ?? string.Empty).Trim();
            adSoyad = (adSoyad ?? string.Empty).Trim();
            email = (email ?? string.Empty).Trim();
            telefon = (telefon ?? string.Empty).Trim();
            kaynakSayfa = (kaynakSayfa ?? string.Empty).Trim();
            kaynakUrl = (kaynakUrl ?? string.Empty).Trim();

            if (!tipDegeri.HasValue || string.IsNullOrWhiteSpace(baslik) || string.IsNullOrWhiteSpace(icerik) || baslik.Length > 200 || icerik.Length > 4000)
            {
                TempData["GeriBildirimHata"] = "Tip, baslik ve detay alanlarini gecerli sekilde doldürün.";
                return Redirect(GetSafeGeriBildirimRedirectUrl(kaynakUrl));
            }

            var kullaniciId = Session["UserId"] as int?;
            var kullaniciRol = Session["UserRol"] as int?;
            var oturumVar = kullaniciId.HasValue && kullaniciRol.HasValue;

            if (!oturumVar)
            {
                if (string.IsNullOrWhiteSpace(adSoyad) || string.IsNullOrWhiteSpace(email))
                {
                    TempData["GeriBildirimHata"] = "Misafir gonderimlerinde ad soyad ve e-posta zorunludur.";
                    return Redirect(GetSafeGeriBildirimRedirectUrl(kaynakUrl));
                }
            }

            if (string.IsNullOrWhiteSpace(kaynakSayfa))
            {
                kaynakSayfa = "Kursolog";
            }

            try
            {
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();

                    if (!GeriBildirimTablosuVarMi(conn))
                    {
                        TempData["GeriBildirimHata"] = "Geri bildirim modülü henüz hazir degil.";
                        return Redirect(GetSafeGeriBildirimRedirectUrl(kaynakUrl));
                    }

                    byte rolDegeri = 9;
                    byte oncelikDegeri = tipDegeri.Value == 1 || tipDegeri.Value == 4 ? (byte)2 : (byte)1;

                    if (oturumVar)
                    {
                        var profil = GetGeriBildirimGonderenProfil(conn, kullaniciId.Value, kullaniciRol.Value);
                        adSoyad = profil.Item1;
                        email = profil.Item2;
                        telefon = profil.Item3;
                        rolDegeri = (byte)kullaniciRol.Value;
                    }

                    using (var cmd = new SqlCommand(@"INSERT INTO dbo.GeriBildirimTalep
(Tip, Baslik, Icerik, GonderenKullaniciId, GonderenRol, GonderenAdSoyad, GonderenEmail, GonderenTelefon, KaynakSayfa, KaynakUrl, Durum, Oncelik)
VALUES
(@tip, @baslik, @icerik, @kullaniciId, @rol, @adSoyad, @email, @telefon, @kaynakSayfa, @kaynakUrl, 0, @oncelik)", conn))
                    {
                        cmd.Parameters.AddWithValue("@tip", tipDegeri.Value);
                        cmd.Parameters.AddWithValue("@baslik", baslik);
                        cmd.Parameters.AddWithValue("@icerik", icerik);
                        cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId.HasValue ? (object)kullaniciId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@rol", rolDegeri);
                        cmd.Parameters.AddWithValue("@adSoyad", string.IsNullOrWhiteSpace(adSoyad) ? (object)DBNull.Value : adSoyad);
                        cmd.Parameters.AddWithValue("@email", string.IsNullOrWhiteSpace(email) ? (object)DBNull.Value : email);
                        cmd.Parameters.AddWithValue("@telefon", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                        cmd.Parameters.AddWithValue("@kaynakSayfa", string.IsNullOrWhiteSpace(kaynakSayfa) ? (object)DBNull.Value : kaynakSayfa);
                        cmd.Parameters.AddWithValue("@kaynakUrl", string.IsNullOrWhiteSpace(kaynakUrl) ? (object)DBNull.Value : kaynakUrl);
                        cmd.Parameters.AddWithValue("@oncelik", oncelikDegeri);
                        cmd.ExecuteNonQuery();
                    }
                }

                TempData["GeriBildirimMesaj"] = "Geri bildiriminiz alindi. Tesekkur ederiz.";
            }
            catch
            {
                TempData["GeriBildirimHata"] = "Geri bildirim kaydedilirken bir hata olustu.";
            }

            return Redirect(GetSafeGeriBildirimRedirectUrl(kaynakUrl));
        }

        private static bool GeriBildirimTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.GeriBildirimTalep', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static byte? NormalizeGeriBildirimTip(byte? tip)
        {
            if (!tip.HasValue) return null;
            return tip.Value >= 1 && tip.Value <= 4 ? tip.Value : (byte?)null;
        }

        private Tuple<string, string, string> GetGeriBildirimGonderenProfil(SqlConnection conn, int kullaniciId, int rol)
        {
            using (var cmd = new SqlCommand(@"SELECT k.Ad, k.Soyad, k.Email, k.Telefon, ku.Ad, ku.Email, ku.Telefon
FROM dbo.Kullanici k
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
WHERE k.Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                    {
                        var sessionAd = Convert.ToString(Session["UserAd"] ?? string.Empty);
                        var sessionSoyad = Convert.ToString(Session["UserSoyad"] ?? string.Empty);
                        return Tuple.Create((sessionAd + " " + sessionSoyad).Trim(), string.Empty, string.Empty);
                    }

                    var kullaniciAdSoyad = ((r.IsDBNull(0) ? string.Empty : r.GetString(0)) + " " + (r.IsDBNull(1) ? string.Empty : r.GetString(1))).Trim();
                    var kullaniciEmail = r.IsDBNull(2) ? string.Empty : r.GetString(2);
                    var kullaniciTelefon = r.IsDBNull(3) ? string.Empty : r.GetString(3);
                    var kurumAd = r.IsDBNull(4) ? string.Empty : r.GetString(4);
                    var kurumEmail = r.IsDBNull(5) ? string.Empty : r.GetString(5);
                    var kurumTelefon = r.IsDBNull(6) ? string.Empty : r.GetString(6);

                    if (rol == 1)
                    {
                        return Tuple.Create(
                            string.IsNullOrWhiteSpace(kurumAd) ? kullaniciAdSoyad : kurumAd,
                            string.IsNullOrWhiteSpace(kurumEmail) ? kullaniciEmail : kurumEmail,
                            string.IsNullOrWhiteSpace(kurumTelefon) ? kullaniciTelefon : kurumTelefon);
                    }

                    return Tuple.Create(kullaniciAdSoyad, kullaniciEmail, kullaniciTelefon);
                }
            }
        }

        private string GetSafeGeriBildirimRedirectUrl(string kaynakUrl)
        {
            var hedef = string.IsNullOrWhiteSpace(kaynakUrl) ? null : kaynakUrl.Trim();
            if (!string.IsNullOrWhiteSpace(hedef) && Url.IsLocalUrl(hedef))
            {
                return hedef;
            }

            Uri uri;
            if (!string.IsNullOrWhiteSpace(hedef) && Uri.TryCreate(hedef, UriKind.Absolute, out uri) && Request != null && Request.Url != null &&
                string.Equals(uri.Host, Request.Url.Host, StringComparison.OrdinalIgnoreCase))
            {
                var local = uri.PathAndQuery + uri.Fragment;
                if (Url.IsLocalUrl(local))
                {
                    return local;
                }
            }

            var referrer = Request != null && Request.UrlReferrer != null ? Request.UrlReferrer.PathAndQuery : null;
            if (!string.IsNullOrWhiteSpace(referrer) && Url.IsLocalUrl(referrer))
            {
                return referrer;
            }

            return Url.Action("Index", "Home");
        }

        private static bool KursKonumKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'KonumSehir')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool KurumHazirKursKonumKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'HazirKursKonumSehir')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool SearchStopWordTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.SearchStopWord', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool SearchSynonymTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.SearchSynonym', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool SearchIntentRuleTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.SearchIntentRule', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private sealed class SearchSynonymRuleRow
        {
            public string SourceTermNormalized { get; set; }
            public string TargetTermNormalized { get; set; }
            public string MatchTipi { get; set; }
            public decimal ScoreBoost { get; set; }
        }

        private sealed class SearchIntentRuleRow
        {
            public string TermNormalized { get; set; }
            public string IntentType { get; set; }
            public string IntentValue { get; set; }
            public decimal ScoreBoost { get; set; }
        }

        private sealed class SearchDictionarySnapshot
        {
            public HashSet<string> StopWords { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<SearchSynonymRuleRow> Synonyms { get; } = new List<SearchSynonymRuleRow>();
            public List<SearchIntentRuleRow> IntentRules { get; } = new List<SearchIntentRuleRow>();
            public bool DatabaseSupportAvailable { get; set; }
        }

        private sealed class SearchCandidateCourse
        {
            public KursKartModel Card { get; set; }
            public string TitleNormalized { get; set; }
            public string DescriptionNormalized { get; set; }
            public string CategoryNormalized { get; set; }
            public string InstitutionNormalized { get; set; }
            public string LocationNormalized { get; set; }
        }

        private sealed class SearchCandidateInstitution
        {
            public KurumKartModel Card { get; set; }
            public string TitleNormalized { get; set; }
            public string DescriptionNormalized { get; set; }
        }

        private sealed class SearchAnalysis
        {
            public string OriginalQuery { get; set; }
            public string NormalizedQuery { get; set; }
            public List<string> RawTokens { get; } = new List<string>();
            public List<string> MeaningfulTokens { get; } = new List<string>();
            public Dictionary<string, decimal> ExpandedTerms { get; } = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> CorrectedTerms { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> MatchedIntentTerms { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public SearchIntentInfo IntentInfo { get; } = new SearchIntentInfo();
            public bool UsedFallback { get; set; }
            public bool DatabaseSupportAvailable { get; set; }
        }

        private static SearchDictionarySnapshot LoadSearchDictionary(SqlConnection conn)
        {
            var snapshot = new SearchDictionarySnapshot();
            foreach (var stopWord in GetDefaultSearchStopWords())
                snapshot.StopWords.Add(stopWord);
            foreach (var synonym in GetDefaultSearchSynonyms())
                snapshot.Synonyms.Add(synonym);
            foreach (var intentRule in GetDefaultSearchIntentRules())
                snapshot.IntentRules.Add(intentRule);

            var stopTab = SearchStopWordTablosuVarMi(conn);
            var synonymTab = SearchSynonymTablosuVarMi(conn);
            var intentTab = SearchIntentRuleTablosuVarMi(conn);
            snapshot.DatabaseSupportAvailable = stopTab || synonymTab || intentTab;

            if (stopTab)
            {
                using (var cmd = new SqlCommand("SELECT TermNormalized FROM dbo.SearchStopWord WHERE Aktif = 1", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var term = NormalizeSearchText(r.IsDBNull(0) ? null : r.GetString(0));
                        if (!string.IsNullOrWhiteSpace(term))
                            snapshot.StopWords.Add(term);
                    }
                }
            }

            if (synonymTab)
            {
                using (var cmd = new SqlCommand("SELECT SourceTermNormalized, TargetTermNormalized, MatchTipi, ScoreBoost FROM dbo.SearchSynonym WHERE Aktif = 1", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var source = NormalizeSearchText(r.IsDBNull(0) ? null : r.GetString(0));
                        var target = NormalizeSearchText(r.IsDBNull(1) ? null : r.GetString(1));
                        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target)) continue;
                        snapshot.Synonyms.Add(new SearchSynonymRuleRow
                        {
                            SourceTermNormalized = source,
                            TargetTermNormalized = target,
                            MatchTipi = NormalizeSearchText(r.IsDBNull(2) ? null : r.GetString(2)),
                            ScoreBoost = r.IsDBNull(3) ? 0.20m : Convert.ToDecimal(r.GetValue(3))
                        });
                    }
                }
            }

            if (intentTab)
            {
                using (var cmd = new SqlCommand("SELECT TermNormalized, IntentType, IntentValue, ScoreBoost FROM dbo.SearchIntentRule WHERE Aktif = 1", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var term = NormalizeSearchText(r.IsDBNull(0) ? null : r.GetString(0));
                        var type = NormalizeSearchText(r.IsDBNull(1) ? null : r.GetString(1));
                        var value = NormalizeSearchText(r.IsDBNull(2) ? null : r.GetString(2));
                        if (string.IsNullOrWhiteSpace(term) || string.IsNullOrWhiteSpace(type)) continue;
                        snapshot.IntentRules.Add(new SearchIntentRuleRow
                        {
                            TermNormalized = term,
                            IntentType = type,
                            IntentValue = value,
                            ScoreBoost = r.IsDBNull(3) ? 0 : Convert.ToDecimal(r.GetValue(3))
                        });
                    }
                }
            }

            return snapshot;
        }

        private static IEnumerable<string> GetDefaultSearchStopWords()
        {
            return new[]
            {
                "ve", "ile", "icin", "gibi", "olan", "bir", "bu", "su", "en",
                "kurs", "kurslar", "egitim", "egitimler", "ders", "dersler"
            };
        }

        private static IEnumerable<SearchSynonymRuleRow> GetDefaultSearchSynonyms()
        {
            return new[]
            {
                new SearchSynonymRuleRow { SourceTermNormalized = "yuzyuze", TargetTermNormalized = "orgun", MatchTipi = "intent", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "yuz yuze", TargetTermNormalized = "orgun", MatchTipi = "intent", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "yuz yüze", TargetTermNormalized = "orgun", MatchTipi = "intent", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "online", TargetTermNormalized = "uzaktan", MatchTipi = "synonym", ScoreBoost = 0.20m },
                new SearchSynonymRuleRow { SourceTermNormalized = "uzaktan", TargetTermNormalized = "online", MatchTipi = "synonym", ScoreBoost = 0.20m },
                new SearchSynonymRuleRow { SourceTermNormalized = "kaliteli", TargetTermNormalized = "guzel", MatchTipi = "synonym", ScoreBoost = 0.20m },
                new SearchSynonymRuleRow { SourceTermNormalized = "iyi", TargetTermNormalized = "guzel", MatchTipi = "synonym", ScoreBoost = 0.15m },
                new SearchSynonymRuleRow { SourceTermNormalized = "uygun", TargetTermNormalized = "ucuz", MatchTipi = "synonym", ScoreBoost = 0.15m },
                new SearchSynonymRuleRow { SourceTermNormalized = "ekonomik", TargetTermNormalized = "ucuz", MatchTipi = "synonym", ScoreBoost = 0.20m },
                new SearchSynonymRuleRow { SourceTermNormalized = "ingilice", TargetTermNormalized = "ingilizce", MatchTipi = "typo", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "matamatik", TargetTermNormalized = "matematik", MatchTipi = "typo", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "yazilm", TargetTermNormalized = "yazilim", MatchTipi = "typo", ScoreBoost = 0.45m },
                new SearchSynonymRuleRow { SourceTermNormalized = "pyhton", TargetTermNormalized = "python", MatchTipi = "typo", ScoreBoost = 0.45m }
            };
        }

        private static IEnumerable<SearchIntentRuleRow> GetDefaultSearchIntentRules()
        {
            return new[]
            {
                new SearchIntentRuleRow { TermNormalized = "online", IntentType = "education", IntentValue = "online", ScoreBoost = 0.60m },
                new SearchIntentRuleRow { TermNormalized = "uzaktan", IntentType = "education", IntentValue = "online", ScoreBoost = 0.60m },
                new SearchIntentRuleRow { TermNormalized = "orgun", IntentType = "education", IntentValue = "orgun", ScoreBoost = 0.60m },
                new SearchIntentRuleRow { TermNormalized = "yuzyuze", IntentType = "education", IntentValue = "orgun", ScoreBoost = 0.60m },
                new SearchIntentRuleRow { TermNormalized = "yuz yuze", IntentType = "education", IntentValue = "orgun", ScoreBoost = 0.60m },
                new SearchIntentRuleRow { TermNormalized = "guzel", IntentType = "quality", IntentValue = "high", ScoreBoost = 0.75m },
                new SearchIntentRuleRow { TermNormalized = "iyi", IntentType = "quality", IntentValue = "high", ScoreBoost = 0.65m },
                new SearchIntentRuleRow { TermNormalized = "kaliteli", IntentType = "quality", IntentValue = "high", ScoreBoost = 0.75m },
                new SearchIntentRuleRow { TermNormalized = "tavsiye", IntentType = "quality", IntentValue = "high", ScoreBoost = 0.55m },
                new SearchIntentRuleRow { TermNormalized = "uygun", IntentType = "price", IntentValue = "low", ScoreBoost = 0.65m },
                new SearchIntentRuleRow { TermNormalized = "ucuz", IntentType = "price", IntentValue = "low", ScoreBoost = 0.75m },
                new SearchIntentRuleRow { TermNormalized = "hesapli", IntentType = "price", IntentValue = "low", ScoreBoost = 0.70m }
            };
        }

        private static SearchAnalysis AnalyzeSearchQuery(string query, SearchDictionarySnapshot dictionary)
        {
            var analysis = new SearchAnalysis
            {
                OriginalQuery = (query ?? string.Empty).Trim(),
                NormalizedQuery = NormalizeSearchText(query),
                DatabaseSupportAvailable = dictionary != null && dictionary.DatabaseSupportAvailable
            };

            foreach (var rawToken in SplitSearchTerms(analysis.NormalizedQuery))
            {
                analysis.RawTokens.Add(rawToken);
                if (!dictionary.StopWords.Contains(rawToken))
                    analysis.MeaningfulTokens.Add(rawToken);
            }

            if (analysis.MeaningfulTokens.Count == 0 && !string.IsNullOrWhiteSpace(analysis.NormalizedQuery))
                analysis.MeaningfulTokens.AddRange(SplitSearchTerms(analysis.NormalizedQuery).Take(4));

            foreach (var token in analysis.MeaningfulTokens)
                AddExpandedTerm(analysis, token, 1m, false);

            var joinedQuery = " " + analysis.NormalizedQuery + " ";
            foreach (var synonym in dictionary.Synonyms)
            {
                var source = synonym.SourceTermNormalized;
                if (string.IsNullOrWhiteSpace(source)) continue;
                var sourceHit = analysis.MeaningfulTokens.Any(x => string.Equals(x, source, StringComparison.OrdinalIgnoreCase))
                    || joinedQuery.IndexOf(" " + source + " ", StringComparison.OrdinalIgnoreCase) >= 0
                    || analysis.NormalizedQuery.IndexOf(source, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!sourceHit) continue;
                AddExpandedTerm(analysis, synonym.TargetTermNormalized, 0.55m + synonym.ScoreBoost, string.Equals(synonym.MatchTipi, "typo", StringComparison.OrdinalIgnoreCase));
            }

            foreach (var intentRule in dictionary.IntentRules)
            {
                var term = intentRule.TermNormalized;
                if (string.IsNullOrWhiteSpace(term)) continue;
                var hit = analysis.MeaningfulTokens.Any(x => string.Equals(x, term, StringComparison.OrdinalIgnoreCase))
                    || joinedQuery.IndexOf(" " + term + " ", StringComparison.OrdinalIgnoreCase) >= 0
                    || analysis.NormalizedQuery.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!hit) continue;
                analysis.MatchedIntentTerms.Add(term);
                ApplyIntentRule(analysis.IntentInfo, intentRule);
            }

            analysis.IntentInfo.ExpandedTerms = analysis.ExpandedTerms.Keys.ToList();
            analysis.IntentInfo.CorrectedTerms = analysis.CorrectedTerms.ToList();
            analysis.IntentInfo.MatchedIntentTerms = analysis.MatchedIntentTerms.ToList();
            analysis.UsedFallback = !analysis.DatabaseSupportAvailable;
            return analysis;
        }

        private static void AddExpandedTerm(SearchAnalysis analysis, string term, decimal weight, bool corrected)
        {
            foreach (var part in SplitSearchTerms(term))
            {
                if (part.Length <= 1) continue;
                if (!analysis.ExpandedTerms.ContainsKey(part) || analysis.ExpandedTerms[part] < weight)
                    analysis.ExpandedTerms[part] = weight;
                if (corrected)
                    analysis.CorrectedTerms.Add(part);
            }
        }

        private static void ApplyIntentRule(SearchIntentInfo intentInfo, SearchIntentRuleRow rule)
        {
            var type = rule.IntentType ?? string.Empty;
            var value = rule.IntentValue ?? string.Empty;
            if (type == "education")
            {
                intentInfo.EgitimTercihi = value == "online" ? "online" : value == "orgun" ? "orgun" : intentInfo.EgitimTercihi;
            }
            else if (type == "quality" && value == "high")
            {
                intentInfo.KaliteOdakli = true;
            }
            else if (type == "price" && value == "low")
            {
                intentInfo.UygunFiyatOdakli = true;
            }
        }

        private static string NormalizeSearchText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            foreach (var ch in text.Trim().ToLowerInvariant())
            {
                switch (ch)
                {
                    case 'ç': sb.Append('c'); break;
                    case 'ğ': sb.Append('g'); break;
                    case 'ı': sb.Append('i'); break;
                    case 'ö': sb.Append('o'); break;
                    case 'ş': sb.Append('s'); break;
                    case 'ü': sb.Append('u'); break;
                    default:
                        sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
                        break;
                }
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        private static List<string> SplitSearchTerms(string text)
        {
            return string.IsNullOrWhiteSpace(text)
                ? new List<string>()
                : text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static SearchResultsViewModel SearchCoursesAndInstitutions(string q, string sehir, string ilce, double? lat, double? lng,
            decimal? fiyatMin, decimal? fiyatMax, int? puanMin, string egitim, string sonucTuru, int? anaKategoriId, int? altKategoriId, int? kurumId, string siralama)
        {
            var kategoriId = altKategoriId ?? anaKategoriId;
            var model = new SearchResultsViewModel
            {
                FilterState = new SearchFilterState
                {
                    Query = q,
                    Sehir = sehir,
                    Ilce = ilce,
                    Lat = lat,
                    Lng = lng,
                    FiyatMin = fiyatMin,
                    FiyatMax = fiyatMax,
                    PuanMin = puanMin,
                    Egitim = egitim,
                    SonucTuru = NormalizeResultType(sonucTuru),
                    AnaKategoriId = anaKategoriId,
                    AltKategoriId = altKategoriId,
                    KurumId = kurumId,
                    Siralama = NormalizeSortType(siralama)
                }
            };

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var dictionary = LoadSearchDictionary(conn);
                var analysis = AnalyzeSearchQuery(q, dictionary);
                model.IntentInfo = analysis.IntentInfo;
                model.DatabaseSupportAvailable = analysis.DatabaseSupportAvailable;
                model.UsedFallback = analysis.UsedFallback;
                model.QueryNormalized = analysis.NormalizedQuery;

                var courseCandidates = GetSearchCourseCandidates(conn, analysis, sehir, ilce, lat, lng, fiyatMin, fiyatMax, puanMin, egitim, kategoriId, kurumId);
                var institutionCandidates = GetSearchInstitutionCandidates(conn, analysis, kategoriId, kurumId);
                var queryDrivenScoring =
                    !string.IsNullOrWhiteSpace(analysis.NormalizedQuery) ||
                    (analysis.ExpandedTerms != null && analysis.ExpandedTerms.Count > 0) ||
                    analysis.IntentInfo.KaliteOdakli ||
                    analysis.IntentInfo.UygunFiyatOdakli ||
                    !string.IsNullOrWhiteSpace(analysis.IntentInfo.EgitimTercihi);
                model.FilterState.KurumSecenekleri = courseCandidates
                    .GroupBy(x => x.Card.KurumId)
                    .Select(g => new SearchFilterOption
                    {
                        Id = g.Key,
                        Ad = g.First().Card.KurumAd,
                        Sayi = g.Count()
                    })
                    .OrderByDescending(x => x.Sayi)
                    .ThenBy(x => x.Ad)
                    .ToList();

                var maxCoursePrice = courseCandidates.Count == 0 ? 0 : courseCandidates.Max(x => x.Card.Fiyat);
                foreach (var candidate in courseCandidates)
                {
                    candidate.Card.SearchScore = ScoreCourseCandidate(candidate, analysis, maxCoursePrice, sehir, ilce, egitim);
                    candidate.Card.SearchMatchSummary = BuildCourseMatchSummary(candidate, analysis);
                }
                foreach (var candidate in institutionCandidates)
                {
                    candidate.Card.SearchScore = ScoreInstitutionCandidate(candidate, analysis);
                    candidate.Card.SearchMatchSummary = BuildInstitutionMatchSummary(candidate, analysis);
                }

                var orderedCourses = courseCandidates
                    .Where(x => !queryDrivenScoring || x.Card.SearchScore > 0)
                    .OrderByDescending(x => x.Card.SearchScore)
                    .ThenByDescending(x => x.Card.KayitliOgrenciSayisi)
                    .ThenByDescending(x => x.Card.DegerlendirmeSayisi)
                    .ThenBy(x => x.Card.Fiyat)
                    .Select(x => x.Card)
                    .Take(60)
                    .ToList();
                switch (model.FilterState.Siralama)
                {
                    case "fiyat_artan":
                        orderedCourses = orderedCourses.OrderBy(x => x.Fiyat).ThenByDescending(x => x.SearchScore).ToList();
                        break;
                    case "fiyat_azalan":
                        orderedCourses = orderedCourses.OrderByDescending(x => x.Fiyat).ThenByDescending(x => x.SearchScore).ToList();
                        break;
                    case "puan":
                        orderedCourses = orderedCourses
                            .OrderByDescending(x => x.OrtalamaPuan ?? 0m)
                            .ThenByDescending(x => x.DegerlendirmeSayisi)
                            .ThenByDescending(x => x.SearchScore)
                            .ToList();
                        break;
                }

                var orderedInstitutions = institutionCandidates
                    .Where(x => !queryDrivenScoring || x.Card.SearchScore > 0)
                    .OrderByDescending(x => x.Card.SearchScore)
                    .ThenByDescending(x => x.Card.KayitliOgrenciSayisi)
                    .ThenBy(x => x.Card.Ad)
                    .Select(x => x.Card)
                    .Take(24)
                    .ToList();
                if (kurumId.HasValue)
                    orderedInstitutions = orderedInstitutions.Where(x => x.Id == kurumId.Value).ToList();

                model.TotalCourseCount = orderedCourses.Count;
                model.TotalInstitutionCount = orderedInstitutions.Count;
                if (!queryDrivenScoring && model.FilterState.KurumSecenekleri.Count > 0 && orderedInstitutions.Count == 0)
                {
                    orderedInstitutions = model.FilterState.KurumSecenekleri
                        .Select(x => new KurumKartModel
                        {
                            Id = x.Id,
                            Ad = x.Ad,
                            KayitliOgrenciSayisi = x.Sayi,
                            SearchScore = x.Sayi
                        })
                        .Take(24)
                        .ToList();
                    model.TotalInstitutionCount = orderedInstitutions.Count;
                }
                if (model.FilterState.SonucTuru == "courses")
                    orderedInstitutions.Clear();
                else if (model.FilterState.SonucTuru == "kurumlar" || model.FilterState.SonucTuru == "institutions")
                    orderedCourses.Clear();

                model.Courses = orderedCourses;
                model.Institutions = orderedInstitutions;
            }

            return model;
        }

        private static List<SearchCandidateCourse> GetSearchCourseCandidates(SqlConnection conn, SearchAnalysis analysis, string sehir, string ilce, double? userLat, double? userLng,
            decimal? fiyatMin, decimal? fiyatMax, int? puanMin, string egitim, int? kategoriId, int? kurumId)
        {
            var list = new List<SearchCandidateCourse>();
            var sehirTrim = string.IsNullOrWhiteSpace(sehir) ? null : sehir.Trim();
            var ilceTrim = string.IsNullOrWhiteSpace(ilce) ? null : ilce.Trim();
            var ekFiltre = KursListesiEkFiltreSql(conn, out var puanDestek);
            var favoriSel = KursFavoriTablosuVarMi(conn)
                ? ", (SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi"
                : ", CAST(0 AS INT) AS FavoriSayisi";
            var queryParts = new List<string>();
            var paramValues = new List<string>();
            if (!string.IsNullOrWhiteSpace(analysis.OriginalQuery))
            {
                queryParts.Add("(k.Ad LIKE @rawQ OR ISNULL(k.KisaAciklama, N'') LIKE @rawQ OR ku.Ad LIKE @rawQ OR ISNULL(cat.Ad, N'') LIKE @rawQ OR ISNULL(k.KonumSehir, N'') LIKE @rawQ OR ISNULL(k.KonumIlce, N'') LIKE @rawQ)");
                paramValues.Add("%" + analysis.OriginalQuery.Trim() + "%");
            }

            foreach (var term in analysis.ExpandedTerms.Keys.Take(12))
            {
                queryParts.Add("(k.Ad LIKE @term" + paramValues.Count + " OR ISNULL(k.KisaAciklama, N'') LIKE @term" + paramValues.Count + " OR ku.Ad LIKE @term" + paramValues.Count + " OR ISNULL(cat.Ad, N'') LIKE @term" + paramValues.Count + " OR ISNULL(k.KonumSehir, N'') LIKE @term" + paramValues.Count + " OR ISNULL(k.KonumIlce, N'') LIKE @term" + paramValues.Count + ")");
                paramValues.Add("%" + term + "%");
            }

            var whereSearch = queryParts.Count == 0 ? "1 = 1" : "(" + string.Join(" OR ", queryParts) + ")";
            var kurumSlugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
            var kursSlugSel = KursSlugSelectExpr(conn, "k.Slug", "Slug");
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT) AS ArsivlendiMi, k.ArsivTarihi"
                : ", CAST(0 AS BIT) AS ArsivlendiMi, CAST(NULL AS DATETIME) AS ArsivTarihi";
            var acikHazir = AuctionRepository.AcikArtirmaTablolariHazir(conn) && AuctionRepository.KursSatisTipiKolonuVarMi(conn);
            var ilanFiltre = IlanPublicExistsClause(conn, false);
            var auctionJoin = acikHazir ? "LEFT JOIN dbo.AcikArtirma aa ON aa.KursId = k.Id AND aa.Aktif = 1" : "";
            var auctionSel = acikHazir
                ? ", ISNULL(k.SatisTipi, 0) AS SatisTipi, aa.Id AS AuctionId, aa.Slug AS AuctionSlug, aa.BitisTarihi AS AcikArtirmaBitis"
                : ", CAST(0 AS TINYINT) AS SatisTipi, CAST(NULL AS INT) AS AuctionId, CAST(NULL AS NVARCHAR(300)) AS AuctionSlug, CAST(NULL AS DATETIME2) AS AcikArtirmaBitis";
            var mpCheckoutSelArama = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniKolonuVarMi(conn)
                ? ", CAST(ISNULL(k.MarketplaceCheckoutIzni, 1) AS BIT) AS MpCheckout"
                : ", CAST(1 AS BIT) AS MpCheckout";
            var yayinFiltre = KursListeYayinFiltresiExpr(conn, "k");
            var sql = @"SELECT TOP (180)
    k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
    ISNULL(ku.Ad, N'Kurum') AS KurumAd, " + kurumSlugSel + @",
    ISNULL(cat.Ad, N'Kategori') AS KategoriAd,
    k.KurumId,
    LTRIM(RTRIM(
        CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N''
            THEN k.KonumIlce + N', ' ELSE N'' END
        + ISNULL(k.KonumSehir, N'')
    )) AS KonumOzet,
    dist.MesafeKm,
    (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay,
    k.OrtalamaPuan,
    k.DegerlendirmeSayisi" + favoriSel + @",
    " + kursSlugSel + arsivSel + auctionSel + mpCheckoutSelArama + @"
FROM dbo.Kurs k
" + auctionJoin + @"
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
OUTER APPLY (
    SELECT CASE
        WHEN @ulat IS NULL OR @ulng IS NULL THEN NULL
        WHEN k.Online = 1 OR k.KonumEnlem IS NULL OR k.KonumBoylam IS NULL THEN NULL
        ELSE 6371.0 * ACOS(CASE WHEN c > 1.0 THEN 1.0 WHEN c < -1.0 THEN -1.0 ELSE c END)
    END AS MesafeKm
    FROM (SELECT
        COS(RADIANS(@ulat)) * COS(RADIANS(k.KonumEnlem)) * COS(RADIANS(k.KonumBoylam) - RADIANS(@ulng))
        + SIN(RADIANS(@ulat)) * SIN(RADIANS(k.KonumEnlem)) AS c) t
) dist
WHERE " + yayinFiltre + @"
  " + ilanFiltre + @"
  AND " + whereSearch + @"
  AND (@kurumId IS NULL OR k.KurumId = @kurumId)
  AND (@sehir IS NULL OR k.Online = 1 OR (k.Online = 0 AND k.KonumSehir LIKE N'%' + @sehir + N'%'))
  AND (@ilce IS NULL OR k.Online = 1 OR (k.Online = 0 AND (k.KonumIlce IS NULL OR k.KonumIlce LIKE N'%' + @ilce + N'%')))
" + ekFiltre + @"
ORDER BY (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) DESC, k.OlusturmaTarihi DESC";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@ulat", userLat.HasValue ? userLat.Value : (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@ulng", userLng.HasValue ? userLng.Value : (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@sehir", sehirTrim ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@ilce", ilceTrim ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@kurumId", kurumId.HasValue ? (object)kurumId.Value : DBNull.Value);
                for (var i = 0; i < paramValues.Count; i++)
                {
                    cmd.Parameters.AddWithValue(i == 0 && !string.IsNullOrWhiteSpace(analysis.OriginalQuery) ? "@rawQ" : "@term" + i, paramValues[i]);
                }
                KursListesiEkFiltreParametreleriEkle(cmd, kategoriId, fiyatMin, fiyatMax, puanMin, egitim, puanDestek);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var card = new KursKartModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            KisaAciklama = r.IsDBNull(2) ? "" : r.GetString(2),
                            Fiyat = r.GetDecimal(3),
                            Online = r.IsDBNull(4) || r.GetBoolean(4),
                            KapakGorsel = r.IsDBNull(5) ? "" : r.GetString(5),
                            KurumAd = r.GetString(6),
                            KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                            KategoriAd = r.GetString(8),
                            KurumId = r.GetInt32(9),
                            KonumOzet = r.IsDBNull(10) ? "" : r.GetString(10).Trim(),
                            MesafeKm = r.IsDBNull(11) ? (decimal?)null : Convert.ToDecimal(r.GetValue(11)),
                            KayitliOgrenciSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                            OrtalamaPuan = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                            DegerlendirmeSayisi = r.IsDBNull(14) ? 0 : Convert.ToInt32(r.GetValue(14)),
                            FavoriSayisi = r.IsDBNull(15) ? 0 : Convert.ToInt32(r.GetValue(15)),
                            Slug = r.IsDBNull(16) ? null : r.GetString(16),
                            ArsivlendiMi = !r.IsDBNull(17) && r.GetBoolean(17),
                            ArsivTarihi = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18),
                            SatisTipi = r.GetByte(19),
                            AcikArtirmaMi = AuctionHelper.IsAuctionSaleType(r.GetByte(19)),
                            AuctionId = r.IsDBNull(20) ? (int?)null : r.GetInt32(20),
                            AuctionSlug = r.IsDBNull(21) ? null : r.GetString(21),
                            AcikArtirmaBitisTarihi = r.IsDBNull(22) ? (DateTime?)null : r.GetDateTime(22),
                            MarketplaceCheckoutIzni = !r.IsDBNull(23) && r.GetBoolean(23)
                        };
                        list.Add(new SearchCandidateCourse
                        {
                            Card = card,
                            TitleNormalized = NormalizeSearchText(card.Ad),
                            DescriptionNormalized = NormalizeSearchText(card.KisaAciklama),
                            CategoryNormalized = NormalizeSearchText(card.KategoriAd),
                            InstitutionNormalized = NormalizeSearchText(card.KurumAd),
                            LocationNormalized = NormalizeSearchText(card.KonumOzet)
                        });
                    }
                }
            }
            return list;
        }

        private static List<SearchCandidateInstitution> GetSearchInstitutionCandidates(SqlConnection conn, SearchAnalysis analysis, int? kategoriId, int? kurumId)
        {
            var list = new List<SearchCandidateInstitution>();
            var logoSel = KurumLogoUrlSelectExpr(conn, "LogoUrl");
            var kurumOnay = KurumOnayKolonuVarMi(conn);
            var onayFiltre = kurumOnay ? "ku.OnayDurumu = 1 AND " : "";
            var kursYayinFiltre = KursListeYayinFiltresiExpr(conn, "kf");
            var kkTab = KursKategoriTablosuVarMi(conn);
            var queryParts = new List<string>();
            var paramValues = new List<string>();
            if (!string.IsNullOrWhiteSpace(analysis.OriginalQuery))
            {
                queryParts.Add("(ku.Ad LIKE @rawQ OR ISNULL(ku.Aciklama, N'') LIKE @rawQ)");
                paramValues.Add("%" + analysis.OriginalQuery.Trim() + "%");
            }
            foreach (var term in analysis.ExpandedTerms.Keys.Take(10))
            {
                queryParts.Add("(ku.Ad LIKE @term" + paramValues.Count + " OR ISNULL(ku.Aciklama, N'') LIKE @term" + paramValues.Count + ")");
                paramValues.Add("%" + term + "%");
            }
            var whereSearch = queryParts.Count == 0 ? "1 = 1" : "(" + string.Join(" OR ", queryParts) + ")";
            var slugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
            var kurumKursFiltre = KursListeYayinFiltresiExpr(conn, "kx");
            var kategoriFiltre = kkTab
                ? @"AND (
                        @kid IS NULL
                        OR kf.KategoriId = @kid
                        OR EXISTS (SELECT 1 FROM dbo.KursKategori kkf WHERE kkf.KursId = kf.Id AND kkf.KategoriId = @kid)
                        OR EXISTS (
                            SELECT 1 FROM dbo.Kategori chf
                            WHERE chf.UstKategoriId = @kid
                              AND (kf.KategoriId = chf.Id OR EXISTS (SELECT 1 FROM dbo.KursKategori kkcf WHERE kkcf.KursId = kf.Id AND kkcf.KategoriId = chf.Id))
                        )
                    )"
                : @"AND (
                        @kid IS NULL
                        OR kf.KategoriId = @kid
                        OR EXISTS (SELECT 1 FROM dbo.Kategori chf WHERE chf.UstKategoriId = @kid AND kf.KategoriId = chf.Id)
                    )";
            var ilanKf = IlanPublicExistsClause(conn, false, "kf");
            var sql = $@"SELECT TOP (80) ku.Id, ku.Ad, {slugSel}, ku.Aciklama, {logoSel},
    (SELECT COUNT(1)
     FROM dbo.OgrenciKurs ok
     INNER JOIN dbo.Kurs kx ON kx.Id = ok.KursId AND kx.KurumId = ku.Id AND {kurumKursFiltre}) AS OgrSay
FROM dbo.Kurum ku
WHERE {onayFiltre}{whereSearch}
  AND (@kurumId IS NULL OR ku.Id = @kurumId)
  AND EXISTS (
      SELECT 1
      FROM dbo.Kurs kf
      WHERE kf.KurumId = ku.Id
        AND {kursYayinFiltre}
        {kategoriFiltre}
        {ilanKf}
  )
ORDER BY ku.Ad";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId.HasValue ? (object)kurumId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@kid", kategoriId.HasValue ? (object)kategoriId.Value : DBNull.Value);
                for (var i = 0; i < paramValues.Count; i++)
                {
                    cmd.Parameters.AddWithValue(i == 0 && !string.IsNullOrWhiteSpace(analysis.OriginalQuery) ? "@rawQ" : "@term" + i, paramValues[i]);
                }
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var aciklama = r.IsDBNull(3) ? "" : r.GetString(3);
                        var card = new KurumKartModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            AciklamaOzet = aciklama.Length > 180 ? aciklama.Substring(0, 177) + "…" : aciklama,
                            LogoUrl = r.IsDBNull(4) ? null : r.GetString(4),
                            KayitliOgrenciSayisi = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5))
                        };
                        list.Add(new SearchCandidateInstitution
                        {
                            Card = card,
                            TitleNormalized = NormalizeSearchText(card.Ad),
                            DescriptionNormalized = NormalizeSearchText(aciklama)
                        });
                    }
                }
            }
            return list;
        }

        private static decimal ScoreCourseCandidate(SearchCandidateCourse candidate, SearchAnalysis analysis, decimal maxCoursePrice, string sehir, string ilce, string egitim)
        {
            var score = 0m;
            var exactPhrase = analysis.NormalizedQuery;
            if (!string.IsNullOrWhiteSpace(exactPhrase))
            {
                if (candidate.TitleNormalized.IndexOf(exactPhrase, StringComparison.OrdinalIgnoreCase) >= 0) score += 14m;
                if (candidate.CategoryNormalized.IndexOf(exactPhrase, StringComparison.OrdinalIgnoreCase) >= 0) score += 9m;
                if (candidate.InstitutionNormalized.IndexOf(exactPhrase, StringComparison.OrdinalIgnoreCase) >= 0) score += 7m;
                if (candidate.DescriptionNormalized.IndexOf(exactPhrase, StringComparison.OrdinalIgnoreCase) >= 0) score += 5m;
            }

            foreach (var pair in analysis.ExpandedTerms)
            {
                var term = pair.Key;
                var weight = pair.Value;
                if (candidate.TitleNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 8m * weight;
                if (candidate.CategoryNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 5m * weight;
                if (candidate.InstitutionNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 4m * weight;
                if (candidate.DescriptionNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 3m * weight;
                if (candidate.LocationNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 2.5m * weight;
            }

            if (analysis.IntentInfo.KaliteOdakli)
            {
                score += (candidate.Card.OrtalamaPuan ?? 0m) * 1.8m;
                score += Math.Min(candidate.Card.DegerlendirmeSayisi, 120) / 18m;
                score += Math.Min(candidate.Card.FavoriSayisi, 80) / 22m;
                score += Math.Min(candidate.Card.KayitliOgrenciSayisi, 200) / 35m;
            }

            if (analysis.IntentInfo.UygunFiyatOdakli && maxCoursePrice > 0)
            {
                var priceFactor = 1m - Math.Min(candidate.Card.Fiyat / maxCoursePrice, 1m);
                score += 5m * priceFactor;
            }

            var egitimTercihi = string.IsNullOrWhiteSpace(egitim) ? analysis.IntentInfo.EgitimTercihi : egitim;
            if (!string.IsNullOrWhiteSpace(egitimTercihi))
            {
                var matches = (egitimTercihi == "online" && candidate.Card.Online) || (egitimTercihi == "orgun" && !candidate.Card.Online);
                score += matches ? 4.5m : -3m;
            }

            if (!string.IsNullOrWhiteSpace(sehir) && candidate.LocationNormalized.IndexOf(NormalizeSearchText(sehir), StringComparison.OrdinalIgnoreCase) >= 0)
                score += 3m;
            if (!string.IsNullOrWhiteSpace(ilce) && candidate.LocationNormalized.IndexOf(NormalizeSearchText(ilce), StringComparison.OrdinalIgnoreCase) >= 0)
                score += 2m;
            if (candidate.Card.MesafeKm.HasValue)
                score += Math.Max(0m, 2m - (candidate.Card.MesafeKm.Value / 30m));

            return score;
        }

        private static decimal ScoreInstitutionCandidate(SearchCandidateInstitution candidate, SearchAnalysis analysis)
        {
            var score = 0m;
            if (!string.IsNullOrWhiteSpace(analysis.NormalizedQuery))
            {
                if (candidate.TitleNormalized.IndexOf(analysis.NormalizedQuery, StringComparison.OrdinalIgnoreCase) >= 0) score += 12m;
                if (candidate.DescriptionNormalized.IndexOf(analysis.NormalizedQuery, StringComparison.OrdinalIgnoreCase) >= 0) score += 4m;
            }
            foreach (var pair in analysis.ExpandedTerms)
            {
                var term = pair.Key;
                var weight = pair.Value;
                if (candidate.TitleNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 7m * weight;
                if (candidate.DescriptionNormalized.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) score += 3m * weight;
            }
            if (analysis.IntentInfo.KaliteOdakli)
                score += Math.Min(candidate.Card.KayitliOgrenciSayisi, 250) / 30m;
            return score;
        }

        private static string BuildCourseMatchSummary(SearchCandidateCourse candidate, SearchAnalysis analysis)
        {
            if (analysis.IntentInfo.KaliteOdakli)
                return "Kalite odakli eslesme";
            if (analysis.IntentInfo.UygunFiyatOdakli)
                return "Uygun fiyat odakli eslesme";
            if (!string.IsNullOrWhiteSpace(analysis.IntentInfo.EgitimTercihi))
                return analysis.IntentInfo.EgitimTercihi == "online" ? "Online niyetine gore eslesti" : "Orgun niyetine gore eslesti";
            if (analysis.CorrectedTerms.Count > 0)
                return "Yazim toleransli eslesme";
            return "Anahtar kelime eslesmesi";
        }

        private static string BuildInstitutionMatchSummary(SearchCandidateInstitution candidate, SearchAnalysis analysis)
        {
            if (analysis.CorrectedTerms.Count > 0)
                return "Yazim toleransli kurum eslesmesi";
            return "Kurum eslesmesi";
        }

        private List<KursKartModel> GetKurslar(string q, int take, string sehir = null, string ilce = null, double? userLat = null, double? userLng = null, bool populerSirala = false,
            int? kategoriId = null, decimal? fiyatMin = null, decimal? fiyatMax = null, int? puanMin = null, string egitim = null, HashSet<int> excludeIds = null, int? onlyKursId = null)
        {
            var list = new List<KursKartModel>();
            var sehirTrim = string.IsNullOrWhiteSpace(sehir) ? null : sehir.Trim();
            var ilceTrim = string.IsNullOrWhiteSpace(ilce) ? null : ilce.Trim();
            var orderLegacy = populerSirala
                ? @"ORDER BY (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) DESC, k.OlusturmaTarihi DESC"
                : @"ORDER BY k.OlusturmaTarihi DESC";
            // Örgün: il seçildiğinde yarıçap yok — tüm il (ve isteğe ilçe) eşleşen kurslar; sıra önce ilçe adına göre
            var orderKonumPopuler = @"ORDER BY (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) DESC,
  CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N'' THEN 0 ELSE 1 END,
  ISNULL(k.KonumIlce, N'') COLLATE Turkish_CI_AS,
  k.OlusturmaTarihi DESC";
            var orderKonumTarih = @"ORDER BY
  CASE WHEN k.Online = 0 THEN 0 ELSE 1 END,
  CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N'' THEN 0 ELSE 1 END,
  ISNULL(k.KonumIlce, N'') COLLATE Turkish_CI_AS,
  k.OlusturmaTarihi DESC";
            var orderKonum = populerSirala ? orderKonumPopuler : orderKonumTarih;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ekFiltre = KursListesiEkFiltreSql(conn, out var puanDestek);
                var favoriSel = KursFavoriTablosuVarMi(conn)
                    ? ", (SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi"
                    : ", CAST(0 AS INT) AS FavoriSayisi";
                var kurumSlugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
                var kursSlugSel = KursSlugSelectExpr(conn, "k.Slug", "Slug");
                var arsivSel = KursArsivKolonlariVarMi(conn)
                    ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT) AS ArsivlendiMi, k.ArsivTarihi"
                    : ", CAST(0 AS BIT) AS ArsivlendiMi, CAST(NULL AS DATETIME) AS ArsivTarihi";
                var yayinFiltre = KursListeYayinFiltresiExpr(conn, "k");
                var ilanFiltre = IlanPublicExistsClause(conn, true);
                var excludeSql = excludeIds != null && excludeIds.Count > 0
                    ? " AND k.Id NOT IN (" + string.Join(",", excludeIds) + ")"
                    : "";
                var idOnlySql = onlyKursId.HasValue ? " AND k.Id = @onlyKursId" : "";
                var mpCheckoutSel = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniKolonuVarMi(conn)
                    ? ", CAST(ISNULL(k.MarketplaceCheckoutIzni, 1) AS BIT) AS MpCheckout"
                    : ", CAST(1 AS BIT) AS MpCheckout";
                if (!KursKonumKolonlariVarMi(conn))
                {
                    var sqlLegacy = @"SELECT TOP (@take)
                                k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
                                ISNULL(ku.Ad, N'Kurum') AS KurumAd, " + kurumSlugSel + @",
                                ISNULL(cat.Ad, N'Kategori') AS KategoriAd,
                                k.KurumId,
                                (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay,
                                k.OrtalamaPuan,
                                k.DegerlendirmeSayisi" + favoriSel + @",
                                " + kursSlugSel + arsivSel + mpCheckoutSel + @"
                            FROM dbo.Kurs k
                            LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                            LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                            WHERE " + yayinFiltre + ilanFiltre + @"
                              AND (@q IS NULL OR k.Ad LIKE '%' + @q + '%' OR k.KisaAciklama LIKE '%' + @q + '%'
                                   OR ku.Ad LIKE '%' + @q + '%')
                            " + excludeSql + idOnlySql + ekFiltre + orderLegacy;
                    using (var cmd = new SqlCommand(sqlLegacy, conn))
                    {
                        cmd.Parameters.AddWithValue("@take", take);
                        cmd.Parameters.AddWithValue("@q", string.IsNullOrWhiteSpace(q) ? (object)DBNull.Value : q.Trim());
                        if (onlyKursId.HasValue) cmd.Parameters.AddWithValue("@onlyKursId", onlyKursId.Value);
                        KursListesiEkFiltreParametreleriEkle(cmd, kategoriId, fiyatMin, fiyatMax, puanMin, egitim, puanDestek);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                list.Add(new KursKartModel
                                {
                                    Id = r.GetInt32(0),
                                    Ad = r.GetString(1),
                                    KisaAciklama = r.IsDBNull(2) ? "" : r.GetString(2),
                                    Fiyat = r.GetDecimal(3),
                                    Online = r.IsDBNull(4) || r.GetBoolean(4),
                                    KapakGorsel = r.IsDBNull(5) ? "" : r.GetString(5),
                                    KurumAd = r.GetString(6),
                                    KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                                    KategoriAd = r.GetString(8),
                                    KurumId = r.GetInt32(9),
                                    KayitliOgrenciSayisi = r.IsDBNull(10) ? 0 : Convert.ToInt32(r.GetValue(10)),
                                    OrtalamaPuan = r.IsDBNull(11) ? (decimal?)null : r.GetDecimal(11),
                                    DegerlendirmeSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                                    FavoriSayisi = r.IsDBNull(13) ? 0 : Convert.ToInt32(r.GetValue(13)),
                                    Slug = r.IsDBNull(14) ? null : r.GetString(14),
                                    ArsivlendiMi = !r.IsDBNull(15) && r.GetBoolean(15),
                                    ArsivTarihi = r.IsDBNull(16) ? (DateTime?)null : r.GetDateTime(16),
                                    MarketplaceCheckoutIzni = !r.IsDBNull(17) && r.GetBoolean(17)
                                });
                            }
                        }
                    }
                    return list;
                }

                var sql = @"SELECT TOP (@take)
    k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
    ISNULL(ku.Ad, N'Kurum') AS KurumAd, " + kurumSlugSel + @",
    ISNULL(cat.Ad, N'Kategori') AS KategoriAd,
    k.KurumId,
    LTRIM(RTRIM(
        CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N''
            THEN k.KonumIlce + N', ' ELSE N'' END
        + ISNULL(k.KonumSehir, N'')
    )) AS KonumOzet,
    dist.MesafeKm,
    (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay,
    k.OrtalamaPuan,
    k.DegerlendirmeSayisi" + favoriSel + @",
    " + kursSlugSel + arsivSel + mpCheckoutSel + @"
FROM dbo.Kurs k
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
OUTER APPLY (
    SELECT CASE
        WHEN @ulat IS NULL OR @ulng IS NULL THEN NULL
        WHEN k.Online = 1 OR k.KonumEnlem IS NULL OR k.KonumBoylam IS NULL THEN NULL
        ELSE 6371.0 * ACOS(
            CASE WHEN c > 1.0 THEN 1.0 WHEN c < -1.0 THEN -1.0 ELSE c END)
    END AS MesafeKm
    FROM (SELECT
        COS(RADIANS(@ulat)) * COS(RADIANS(k.KonumEnlem)) * COS(RADIANS(k.KonumBoylam) - RADIANS(@ulng))
        + SIN(RADIANS(@ulat)) * SIN(RADIANS(k.KonumEnlem)) AS c) t
) dist
WHERE " + yayinFiltre + ilanFiltre + @"
  AND (@q IS NULL OR k.Ad LIKE '%' + @q + '%' OR k.KisaAciklama LIKE '%' + @q + '%'
       OR ku.Ad LIKE '%' + @q + '%')
  AND (@sehir IS NULL OR k.Online = 1 OR (k.Online = 0 AND k.KonumSehir LIKE N'%' + @sehir + N'%'))
  AND (@ilce IS NULL OR k.Online = 1 OR (k.Online = 0 AND (k.KonumIlce IS NULL OR k.KonumIlce LIKE N'%' + @ilce + N'%')))
" + excludeSql + idOnlySql + ekFiltre + orderKonum;
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@take", take);
                    cmd.Parameters.AddWithValue("@q", string.IsNullOrWhiteSpace(q) ? (object)DBNull.Value : q.Trim());
                    cmd.Parameters.AddWithValue("@sehir", sehirTrim ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ilce", ilceTrim ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ulat", userLat.HasValue ? userLat.Value : (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ulng", userLng.HasValue ? userLng.Value : (object)DBNull.Value);
                    if (onlyKursId.HasValue) cmd.Parameters.AddWithValue("@onlyKursId", onlyKursId.Value);
                    KursListesiEkFiltreParametreleriEkle(cmd, kategoriId, fiyatMin, fiyatMax, puanMin, egitim, puanDestek);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var ozet = r.IsDBNull(10) ? "" : r.GetString(10).Trim();
                            decimal? mesafe = null;
                            if (!r.IsDBNull(11))
                                mesafe = Convert.ToDecimal(r.GetValue(11));
                            list.Add(new KursKartModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                KisaAciklama = r.IsDBNull(2) ? "" : r.GetString(2),
                                Fiyat = r.GetDecimal(3),
                                Online = r.IsDBNull(4) || r.GetBoolean(4),
                                KapakGorsel = r.IsDBNull(5) ? "" : r.GetString(5),
                                KurumAd = r.GetString(6),
                                KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                                KategoriAd = r.GetString(8),
                                KurumId = r.GetInt32(9),
                                KonumOzet = ozet,
                                MesafeKm = mesafe,
                                KayitliOgrenciSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                                OrtalamaPuan = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                                DegerlendirmeSayisi = r.IsDBNull(14) ? 0 : Convert.ToInt32(r.GetValue(14)),
                                FavoriSayisi = r.IsDBNull(15) ? 0 : Convert.ToInt32(r.GetValue(15)),
                                Slug = r.IsDBNull(16) ? null : r.GetString(16),
                                ArsivlendiMi = !r.IsDBNull(17) && r.GetBoolean(17),
                                ArsivTarihi = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18),
                                MarketplaceCheckoutIzni = !r.IsDBNull(19) && r.GetBoolean(19)
                            });
                        }
                    }
                }
            }
            return list;
        }

        private List<KursKartModel> MergeHomeKursWithSponsor(byte kampanyaAlani, int maxSponsorSlots, int totalSlots, string q, string sehir, string ilce, double? lat, double? lng, bool populerSirala)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!VitrinKampanyaHelper.TabloVarMi(conn))
                    return GetKurslar(q, totalSlots, sehir, ilce, lat, lng, populerSirala);
                // Konum filtresini slot sorgusuna ge\u00e7 (yeni kolonlar varsa server-side filtreleyebilir)
                var sponsorSlots = VitrinKampanyaHelper.GetAktifSlotlar(conn, kampanyaAlani, maxSponsorSlots, sehir, ilce);
                var sponsored = new List<KursKartModel>();
                var exclude = new HashSet<int>();
                foreach (var slot in sponsorSlots)
                {
                    // Personel slider'i (KursId NULL) - kurs karti olarak gosterilemez, sadece hero gorselinde gosterilir (Index.cshtml extra slot ile)
                    if (!slot.KursId.HasValue) continue;
                    var chunk = GetKurslar(q, 1, sehir, ilce, lat, lng, populerSirala, excludeIds: exclude, onlyKursId: slot.KursId.Value);
                    if (chunk.Count == 0) continue;
                    chunk[0].SponsorluVitrin = true;
                    if (kampanyaAlani == VitrinKampanyaAlanlari.HomeHeroSlider && !string.IsNullOrWhiteSpace(slot.SliderGorselUrl))
                        chunk[0].SliderVitrinGorselUrl = slot.SliderGorselUrl.Trim();
                    sponsored.Add(chunk[0]);
                    exclude.Add(chunk[0].Id);
                }
                var need = Math.Max(0, totalSlots - sponsored.Count);
                if (need <= 0) return sponsored.Take(totalSlots).ToList();
                return sponsored.Concat(GetKurslar(q, need, sehir, ilce, lat, lng, populerSirala, excludeIds: exclude)).ToList();
            }
        }

        private List<KurumKartModel> GetPopulerKurumlar(int take)
        {
            var list = new List<KurumKartModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var logoSel = KurumLogoUrlSelectExpr(conn, "LogoUrl");
                var slugSel = KurumSlugSelectExpr(conn, "ku.Slug", "Slug");
                var kurumOnay = KurumOnayKolonuVarMi(conn);
                var yayinFiltre = KursListeYayinFiltresiExpr(conn, "k");
                var ilanPop = IlanPublicExistsClause(conn, false, "k");
                var ilanPopSfx = string.IsNullOrEmpty(ilanPop) ? "" : (" " + ilanPop);
                var onayFiltre = kurumOnay ? "WHERE ku2.OnayDurumu = 1" : "";
                var sql = $@"SELECT TOP (@take) r.Cnt, ku.Id, ku.Ad, {slugSel}, ku.Aciklama, {logoSel}
FROM (
    SELECT ku2.Id, COUNT(ok.Id) AS Cnt
    FROM dbo.Kurum ku2
    INNER JOIN dbo.Kurs k ON k.KurumId = ku2.Id AND {yayinFiltre}{ilanPopSfx}
    INNER JOIN dbo.OgrenciKurs ok ON ok.KursId = k.Id
    {onayFiltre}
    GROUP BY ku2.Id
) r
INNER JOIN dbo.Kurum ku ON ku.Id = r.Id
ORDER BY r.Cnt DESC";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@take", take);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var cnt = Convert.ToInt32(r.GetValue(0));
                            var ac = r.IsDBNull(4) ? "" : (r.GetString(4) ?? "");
                            list.Add(new KurumKartModel
                            {
                                KayitliOgrenciSayisi = cnt,
                                Id = r.GetInt32(1),
                                Ad = r.GetString(2),
                                Slug = r.IsDBNull(3) ? null : r.GetString(3),
                                AciklamaOzet = ac.Length > 160 ? ac.Substring(0, 157) + "…" : ac,
                                LogoUrl = r.IsDBNull(5) ? null : r.GetString(5)
                            });
                        }
                    }
                }
            }
            return list;
        }

        private List<KategoriSidebarModel> GetKategoriler()
        {
            var root = new List<KategoriSidebarModel>();
            var tum = new List<KategoriSidebarModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kkTab = KursKategoriTablosuVarMi(conn);
                var yayinFiltre = KursListeYayinFiltresiExpr(conn, "kurs");
                var ilanKat = IlanPublicExistsClause(conn, false, "kurs");
                var ilanKatSfx = string.IsNullOrEmpty(ilanKat) ? "" : (" " + ilanKat);
                var sql = kkTab
                    ? @"SELECT k.Id, k.Ad, k.UstKategoriId, COUNT(DISTINCT kurs.Id) AS KursSayisi
                            FROM dbo.Kategori k
                            LEFT JOIN dbo.KursKategori kk ON kk.KategoriId = k.Id
                            LEFT JOIN dbo.Kurs kurs ON kurs.Id = kk.KursId AND " + yayinFiltre + ilanKatSfx + @"
                            GROUP BY k.Id, k.Ad, k.UstKategoriId, k.Sira
                            ORDER BY k.UstKategoriId, k.Sira, k.Ad"
                    : @"SELECT k.Id, k.Ad, k.UstKategoriId, COUNT(DISTINCT kurs.Id) AS KursSayisi
                            FROM dbo.Kategori k
                            LEFT JOIN dbo.Kurs kurs ON kurs.KategoriId = k.Id AND " + yayinFiltre + ilanKatSfx + @"
                            GROUP BY k.Id, k.Ad, k.UstKategoriId, k.Sira
                            ORDER BY k.UstKategoriId, k.Sira, k.Ad";
                using (var cmd = new SqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var kat = new KategoriSidebarModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            UstKategoriId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2),
                            KursSayisi = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3))
                        };
                        tum.Add(kat);
                    }
                }
            }
            var byId = tum.ToDictionary(x => x.Id, x => x);
            foreach (var kat in tum)
            {
                if (kat.UstKategoriId.HasValue && byId.ContainsKey(kat.UstKategoriId.Value))
                    byId[kat.UstKategoriId.Value].AltKategoriler.Add(kat);
                else
                    root.Add(kat);
            }
            return root;
        }

        private static bool KursMufredatTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KursMufredat', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool KursIlanKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    COL_LENGTH(N'dbo.Kurs', N'Kontenjan') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanBaslangicTarihi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanBitisTarihi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanEkAciklama') IS NOT NULL
THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool KurumUrunTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KurumUrun', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool ObjectExists(SqlConnection conn, string tableName)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(@t, N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@t", tableName);
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static string IlanPublicExistsClause(SqlConnection conn, bool leadingSpacePrefix, string kursAlias = "k")
        {
            if (!ObjectExists(conn, "dbo.Ilan")) return "";
            var inner = "il.KursId = " + kursAlias + ".Id AND il.Aktif = 1";
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'TaslakMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                if (o != null && !(o is DBNull) && Convert.ToInt32(o) > 0) inner += " AND ISNULL(il.TaslakMi,0)=0";
            }
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'SilindiMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                if (o != null && !(o is DBNull) && Convert.ToInt32(o) > 0) inner += " AND ISNULL(il.SilindiMi,0)=0";
            }
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'OnayDurumu')", conn))
            {
                var o = cmd.ExecuteScalar();
                if (o != null && !(o is DBNull) && Convert.ToInt32(o) > 0) inner += " AND ISNULL(il.OnayDurumu,1)=1";
            }
            var prefix = leadingSpacePrefix ? " AND EXISTS" : "AND EXISTS";
            return prefix + " (SELECT 1 FROM dbo.Ilan il WHERE " + inner + ")";
        }

        private static KursKartModel KursKartOku(SqlDataReader r, bool konumK)
        {
            var kart = new KursKartModel
            {
                Id = r.GetInt32(0),
                Ad = r.GetString(1),
                KisaAciklama = r.IsDBNull(2) ? "" : r.GetString(2),
                Fiyat = r.GetDecimal(3),
                Online = r.IsDBNull(4) || r.GetBoolean(4),
                KapakGorsel = r.IsDBNull(5) ? "" : r.GetString(5),
                KurumAd = r.GetString(6),
                KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                KategoriAd = r.GetString(8),
                KurumId = r.GetInt32(9),
                KayitliOgrenciSayisi = r.GetInt32(10),
                OrtalamaPuan = r.IsDBNull(11) ? (decimal?)null : r.GetDecimal(11),
                DegerlendirmeSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                FavoriSayisi = r.IsDBNull(13) ? 0 : Convert.ToInt32(r.GetValue(13))
            };
            var mpIdx = r.FieldCount - 1;
            kart.MarketplaceCheckoutIzni = !r.IsDBNull(mpIdx) && r.GetBoolean(mpIdx);
            var slugIdx = mpIdx - 3;
            var arsivIdx = mpIdx - 2;
            var arsivTarihIdx = mpIdx - 1;
            if (konumK && !r.IsDBNull(slugIdx - 1))
                kart.KonumOzet = r.GetString(slugIdx - 1).Trim();
            kart.Slug = r.IsDBNull(slugIdx) ? null : r.GetString(slugIdx);
            kart.ArsivlendiMi = !r.IsDBNull(arsivIdx) && r.GetBoolean(arsivIdx);
            kart.ArsivTarihi = r.IsDBNull(arsivTarihIdx) ? (DateTime?)null : r.GetDateTime(arsivTarihIdx);
            return kart;
        }

        private static bool KursKategoriTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KursKategori', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool KurumOnayKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'OnayDurumu')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static void KursDetayIliskiliKurslariDoldur(SqlConnection conn, KursDetayViewModel model, int mevcutKursId, int kategoriId, int kurumId, bool online, bool konumK)
        {
            model.BenzerKurslar.Clear();
            model.KurumunDigerKurslari.Clear();
            var favoriSel = KursFavoriTablosuVarMi(conn)
                ? ", (SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi"
                : ", CAST(0 AS INT) AS FavoriSayisi";

            var slugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
            var kursSlugSel = KursSlugSelectExpr(conn, "k.Slug", "Slug");
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT) AS ArsivlendiMi, k.ArsivTarihi"
                : ", CAST(0 AS BIT) AS ArsivlendiMi, CAST(NULL AS DATETIME) AS ArsivTarihi";
            var mpSel = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniKolonuVarMi(conn)
                ? ", CAST(ISNULL(k.MarketplaceCheckoutIzni, 1) AS BIT) AS MpCheckout"
                : ", CAST(1 AS BIT) AS MpCheckout";
            var yayinFiltre = KursListeYayinFiltresiExpr(conn, "k");
            var ilanPub = IlanPublicExistsClause(conn, false);
            var ilanSuffix = string.IsNullOrEmpty(ilanPub) ? "" : (" " + ilanPub);
            var sqlOrtak = @"k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
                        ISNULL(ku.Ad, N'Kurum') AS KurumAd, " + slugSel + @", ISNULL(cat.Ad, N'Kategori') AS KategoriAd, k.KurumId,
                        (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay,
                        k.OrtalamaPuan, k.DegerlendirmeSayisi" + favoriSel;
            var konumSel = konumK
                ? @", LTRIM(RTRIM(CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N''
                            THEN k.KonumIlce + N', ' ELSE N'' END + ISNULL(k.KonumSehir, N''))) AS KonumOzet"
                : "";
            var kkTab = KursKategoriTablosuVarMi(conn);
            var kurumOnay = KurumOnayKolonuVarMi(conn);
            var kurumJoin = kurumOnay
                ? "INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId AND ku.OnayDurumu = 1"
                : "LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId";
            var benzerKategoriSql = kkTab
                ? $@"(k.KategoriId = @kat OR EXISTS (SELECT 1 FROM dbo.KursKategori kcx WHERE kcx.KursId = k.Id AND kcx.KategoriId = @kat))"
                : "k.KategoriId = @kat";

            var benzerSql = $@"SELECT TOP (5) {sqlOrtak}{konumSel}, {kursSlugSel}{arsivSel}{mpSel}
                    FROM dbo.Kurs k
                    {kurumJoin}
                    LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                    WHERE {yayinFiltre}{ilanSuffix} AND k.Id <> @id AND {benzerKategoriSql}
                    ORDER BY (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) DESC, k.OlusturmaTarihi DESC";
            using (var cmd = new SqlCommand(benzerSql, conn))
            {
                cmd.Parameters.AddWithValue("@id", mevcutKursId);
                cmd.Parameters.AddWithValue("@kat", kategoriId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) model.BenzerKurslar.Add(KursKartOku(r, konumK));
                }
            }

            if (model.BenzerKurslar.Count < 5)
            {
                var eksik = 5 - model.BenzerKurslar.Count;
                if (eksik > 0)
                {
                    var mevcutIds = string.Join(",", model.BenzerKurslar.Select(x => x.Id).Concat(new[] { mevcutKursId }).Distinct());
                    var popSql = $@"SELECT TOP ({eksik}) {sqlOrtak}{konumSel}, {kursSlugSel}{arsivSel}{mpSel}
                    FROM dbo.Kurs k
                    {kurumJoin}
                    LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                    WHERE {yayinFiltre}{ilanSuffix} AND k.Id NOT IN ({mevcutIds})
                    ORDER BY
                      CASE WHEN k.Online = @onl THEN 0 ELSE 1 END,
                      (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) DESC,
                      k.OlusturmaTarihi DESC";
                    using (var cmd = new SqlCommand(popSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@onl", online);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read()) model.BenzerKurslar.Add(KursKartOku(r, konumK));
                        }
                    }
                }
            }

            var digerSql = $@"SELECT TOP (5) {sqlOrtak}{konumSel}, {kursSlugSel}{arsivSel}{mpSel}
                    FROM dbo.Kurs k
                    {kurumJoin}
                    LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                    WHERE {yayinFiltre}{ilanSuffix} AND k.Id <> @id AND k.KurumId = @kurum
                    ORDER BY k.OlusturmaTarihi DESC";
            using (var cmd = new SqlCommand(digerSql, conn))
            {
                cmd.Parameters.AddWithValue("@id", mevcutKursId);
                cmd.Parameters.AddWithValue("@kurum", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) model.KurumunDigerKurslari.Add(KursKartOku(r, konumK));
                }
            }
        }

        private List<KurumKartModel> GetKurumlarArama(string q, int take)
        {
            var list = new List<KurumKartModel>();
            if (string.IsNullOrWhiteSpace(q)) return list;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var logoSel = KurumLogoUrlSelectExpr(conn, "LogoUrl");
                var kurumOnay = KurumOnayKolonuVarMi(conn);
                var onayFiltre = kurumOnay ? "ku.OnayDurumu = 1 AND" : "";
                var slugSel = KurumSlugSelectExpr(conn, "ku.Slug", "Slug");
                var sql = $@"SELECT TOP (@take) ku.Id, ku.Ad, {slugSel}, ku.Aciklama, {logoSel}
                            FROM dbo.Kurum ku
                            WHERE {onayFiltre}
                              (ku.Ad LIKE '%' + @q + '%' OR ku.Aciklama LIKE '%' + @q + '%')
                            ORDER BY ku.Ad";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@take", take);
                    cmd.Parameters.AddWithValue("@q", q.Trim());
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var ac = r.IsDBNull(3) ? "" : r.GetString(3);
                            list.Add(new KurumKartModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                Slug = r.IsDBNull(2) ? null : r.GetString(2),
                                AciklamaOzet = ac.Length > 160 ? ac.Substring(0, 157) + "…" : ac,
                                LogoUrl = r.IsDBNull(4) ? null : r.GetString(4)
                            });
                        }
                    }
                }
            }
            return list;
        }

        private static string KurumLogoUrlSelectExpr(SqlConnection conn, string alias = "LogoUrl")
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'LogoUrl')", conn))
            {
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull || Convert.ToInt32(o) <= 0)
                    return "CAST(NULL AS NVARCHAR(500)) AS " + alias;
            }
            return "ku.LogoUrl AS " + alias;
        }

        private static bool KurumSlugKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'Slug')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static string KurumSlugSelectExpr(SqlConnection conn, string sourceExpression, string alias)
        {
            return KurumSlugKolonuVarMi(conn)
                ? "ISNULL(" + sourceExpression + ", N'') AS " + alias
                : "CAST(N'' AS NVARCHAR(80)) AS " + alias;
        }

        private static bool KursSlugKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'Slug')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static string KursSlugSelectExpr(SqlConnection conn, string sourceExpression, string alias)
        {
            return KursSlugKolonuVarMi(conn)
                ? "ISNULL(" + sourceExpression + ", N'') AS " + alias
                : "CAST(N'' AS NVARCHAR(120)) AS " + alias;
        }

        private static bool KursArsivKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    COL_LENGTH(N'dbo.Kurs', N'ArsivlendiMi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'ArsivTarihi') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static string KursListeYayinFiltresiExpr(SqlConnection conn, string tableAlias)
        {
            var expr = KursArsivKolonlariVarMi(conn)
                ? tableAlias + ".Aktif = 1 AND ISNULL(" + tableAlias + ".ArsivlendiMi, 0) = 0"
                : tableAlias + ".Aktif = 1";
            if (KursIlanKolonlariVarMi(conn))
                expr += " AND (" + tableAlias + ".IlanBitisTarihi IS NULL OR " + tableAlias + ".IlanBitisTarihi >= GETUTCDATE())";
            return expr;
        }

        private static string KursDetayGorunurlukFiltresiExpr(SqlConnection conn, string tableAlias)
        {
            return KursArsivKolonlariVarMi(conn)
                ? "(" + tableAlias + ".Aktif = 1 OR ISNULL(" + tableAlias + ".ArsivlendiMi, 0) = 1)"
                : tableAlias + ".Aktif = 1";
        }

        private static bool KurumVitrinAciklamaKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'VitrinAciklama'", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull);
            }
        }

        private static bool KurumVitrinGaleriJsonKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'VitrinGaleriJson'", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull);
            }
        }

        private static List<string> ParseKurumVitrinGaleriJson(string json)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                var arr = JsonConvert.DeserializeObject<List<string>>(json);
                if (arr == null) return list;
                foreach (var s in arr)
                {
                    if (string.IsNullOrWhiteSpace(s)) continue;
                    var t = s.Trim();
                    if (t.IndexOf("..", StringComparison.Ordinal) >= 0) continue;
                    if (!(t.StartsWith("/Content/uploads/kurum-vitrin/", StringComparison.OrdinalIgnoreCase)
                          || t.StartsWith("/Content/uploads/kurum/", StringComparison.OrdinalIgnoreCase)))
                        continue;
                    list.Add(t);
                }
            }
            catch
            {
                /* yoksay */
            }
            return list;
        }

        private KurumSayfaViewModel GetKurumSayfa(int kurumId)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var logoSel = KurumLogoUrlSelectExpr(conn, "LogoUrl");
                var slugSel = KurumSlugSelectExpr(conn, "ku.Slug", "Slug");
                var vitrinAckK = KurumVitrinAciklamaKolonuVarMi(conn);
                var vitrinGalK = KurumVitrinGaleriJsonKolonuVarMi(conn);
                var extraSel = (vitrinAckK ? ", ku.VitrinAciklama" : "") + (vitrinGalK ? ", ku.VitrinGaleriJson" : "");
                var kurumKonumK = KurumHazirKursKonumKolonlariVarMi(conn);
                if (kurumKonumK)
                    extraSel += ", ku.HazirKursKonumSehir, ku.HazirKursKonumIlce, ku.HazirKursKonumAdres, ku.HazirKursKonumEnlem, ku.HazirKursKonumBoylam";
                var favoriSel = KursFavoriTablosuVarMi(conn)
                    ? ", (SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi"
                    : ", CAST(0 AS INT) AS FavoriSayisi";
                KurumSayfaViewModel vm = null;
                using (var cmd = new SqlCommand($@"SELECT ku.Id, ku.Ad, {slugSel}, ku.Aciklama, {logoSel}{extraSel}
                    FROM dbo.Kurum ku WHERE ku.Id = @id AND ku.OnayDurumu = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        vm = new KurumSayfaViewModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            Aciklama = r.IsDBNull(3) ? "" : r.GetString(3),
                            LogoUrl = r.IsDBNull(4) ? null : r.GetString(4)
                        };
                        var idx = 5;
                        if (vitrinAckK)
                        {
                            vm.VitrinAciklama = r.IsDBNull(idx) ? "" : r.GetString(idx);
                            idx++;
                        }
                        if (vitrinGalK)
                        {
                            var j = r.IsDBNull(idx) ? null : r.GetString(idx);
                            vm.VitrinGaleriUrls = ParseKurumVitrinGaleriJson(j);
                            idx++;
                        }
                        if (kurumKonumK)
                        {
                            vm.KonumSehir = r.IsDBNull(idx) ? null : r.GetString(idx);
                            idx++;
                            vm.KonumIlce = r.IsDBNull(idx) ? null : r.GetString(idx);
                            idx++;
                            vm.KonumAdres = r.IsDBNull(idx) ? null : r.GetString(idx);
                            idx++;
                            vm.KonumEnlem = r.IsDBNull(idx) ? (decimal?)null : r.GetDecimal(idx);
                            idx++;
                            vm.KonumBoylam = r.IsDBNull(idx) ? (decimal?)null : r.GetDecimal(idx);
                        }
                    }
                }

                var konumK = KursKonumKolonlariVarMi(conn);
                var kursSlugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
                var publicKursSlugSel = KursSlugSelectExpr(conn, "k.Slug", "Slug");
                var arsivSel = KursArsivKolonlariVarMi(conn)
                    ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT) AS ArsivlendiMi, k.ArsivTarihi"
                    : ", CAST(0 AS BIT) AS ArsivlendiMi, CAST(NULL AS DATETIME) AS ArsivTarihi";
                var yayinFiltre = KursListeYayinFiltresiExpr(conn, "k");
                var ilanPubKm = IlanPublicExistsClause(conn, false);
                var ilanSuffixKm = string.IsNullOrEmpty(ilanPubKm) ? "" : (" " + ilanPubKm);
                var kursListSql = konumK
                    ? @"SELECT k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
                        ISNULL(ku.Ad, N'') AS KurumAd, " + kursSlugSel + @", ISNULL(cat.Ad, N'') AS KategoriAd, k.KurumId,
                        k.OrtalamaPuan, k.DegerlendirmeSayisi" + favoriSel + @", " + publicKursSlugSel + arsivSel + @",
                        LTRIM(RTRIM(CASE WHEN k.Online = 0 AND k.KonumIlce IS NOT NULL AND LTRIM(RTRIM(k.KonumIlce)) <> N''
                            THEN k.KonumIlce + N', ' ELSE N'' END + ISNULL(k.KonumSehir, N''))) AS KonumOzet
                    FROM dbo.Kurs k
                    INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                    LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                    WHERE k.KurumId = @kid AND " + yayinFiltre + ilanSuffixKm + @"
                    ORDER BY k.OlusturmaTarihi DESC"
                    : @"SELECT k.Id, k.Ad, k.KisaAciklama, k.Fiyat, k.Online, k.KapakGorsel,
                        ISNULL(ku.Ad, N'') AS KurumAd, " + kursSlugSel + @", ISNULL(cat.Ad, N'') AS KategoriAd, k.KurumId,
                        k.OrtalamaPuan, k.DegerlendirmeSayisi" + favoriSel + @", " + publicKursSlugSel + arsivSel + @"
                    FROM dbo.Kurs k
                    INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                    LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                    WHERE k.KurumId = @kid AND " + yayinFiltre + ilanSuffixKm + @"
                    ORDER BY k.OlusturmaTarihi DESC";
                using (var cmd = new SqlCommand(kursListSql, conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var kart = new KursKartModel
                            {
                                Id = r.GetInt32(0),
                                Ad = r.GetString(1),
                                KisaAciklama = r.IsDBNull(2) ? "" : r.GetString(2),
                                Fiyat = r.GetDecimal(3),
                                Online = r.IsDBNull(4) || r.GetBoolean(4),
                                KapakGorsel = r.IsDBNull(5) ? "" : r.GetString(5),
                                KurumAd = r.GetString(6),
                                KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                                KategoriAd = r.GetString(8),
                                KurumId = r.GetInt32(9),
                                OrtalamaPuan = r.IsDBNull(10) ? (decimal?)null : r.GetDecimal(10),
                                DegerlendirmeSayisi = r.IsDBNull(11) ? 0 : Convert.ToInt32(r.GetValue(11)),
                                FavoriSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                                Slug = r.IsDBNull(13) ? null : r.GetString(13),
                                ArsivlendiMi = !r.IsDBNull(14) && r.GetBoolean(14),
                                ArsivTarihi = r.IsDBNull(15) ? (DateTime?)null : r.GetDateTime(15)
                            };
                            if (konumK && !r.IsDBNull(16))
                                kart.KonumOzet = r.GetString(16).Trim();
                            vm.Kurslar.Add(kart);
                        }
                    }
                }
                vm.FavoriKursIdleri = GetOgrenciFavoriKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
                vm.SahipOlunanKursIdleri = GetOgrenciKursIdleri(Session["UserId"] as int?, Session["UserRol"] as int?);
                vm.OturumOgrenciMi = (Session["UserRol"] as int?) == 0;
                vm.OturumKullaniciId = Session["UserId"] as int?;
                KurumDegerlendirmeHelper.PopulateKurumSayfa(vm, conn, Session["UserId"] as int?, Session["UserRol"] as int?);
                FavoriDurumlariniIsaretle(vm.Kurslar, vm.FavoriKursIdleri);

                // Temel iletisim (Telefon, Email, Adres) ve profil detay alanlari
                try
                {
                    using (var cmd = new SqlCommand("SELECT Telefon, Email, Adres FROM dbo.Kurum WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", vm.Id);
                        using (var r2 = cmd.ExecuteReader())
                        {
                            if (r2.Read())
                            {
                                vm.Telefon = r2.IsDBNull(0) ? null : r2.GetString(0);
                                vm.Email = r2.IsDBNull(1) ? null : r2.GetString(1);
                                vm.Adres = r2.IsDBNull(2) ? null : r2.GetString(2);
                            }
                        }
                    }
                }
                catch { /* kolonlar yoksa sessiz */ }

                if (kursolog.Helpers.KurumProfilDetayHelper.KolonlarHazirMi(conn))
                {
                    vm.ProfilDetayHazir = true;
                    var d = kursolog.Helpers.KurumProfilDetayHelper.GetDetay(conn, vm.Id);
                    vm.KapakGorselUrl = d.KapakGorselUrl;
                    vm.WebSitesi = d.WebSitesi;
                    vm.WhatsappNumara = d.WhatsappNumara;
                    vm.Instagram = d.Instagram;
                    vm.Facebook = d.Facebook;
                    vm.Youtube = d.Youtube;
                    vm.LinkedIn = d.LinkedIn;
                    vm.CalismaSaatleriJson = d.CalismaSaatleriJson;
                    vm.EmailGosterilsinMi = d.EmailGosterilsinMi;
                    vm.TelefonGosterilsinMi = d.TelefonGosterilsinMi;
                    vm.WhatsappGosterilsinMi = d.WhatsappGosterilsinMi;
                    vm.AdresGosterilsinMi = d.AdresGosterilsinMi;
                    vm.KonumGosterilsinMi = d.KonumGosterilsinMi;
                    vm.WebGosterilsinMi = d.WebGosterilsinMi;
                    vm.SosyalGosterilsinMi = d.SosyalGosterilsinMi;
                    vm.CalismaSaatleriGosterilsinMi = d.CalismaSaatleriGosterilsinMi;
                    vm.CalismaSaatleri = kursolog.Helpers.KurumProfilDetayHelper.CalismaSaatleriParse(d.CalismaSaatleriJson);
                }
                vm.IletisimFormuHazir = kursolog.Helpers.KurumProfilDetayHelper.IletisimMesajTablosuVarMi(conn);
                return vm;
            }
        }

        private KurumSayfaViewModel GetKurumSayfaBySlug(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumSlugKolonuVarMi(conn))
                    return null;

                using (var cmd = new SqlCommand(@"SELECT Id
FROM dbo.Kurum
WHERE Slug = @slug AND OnayDurumu = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@slug", slug.Trim().ToLowerInvariant());
                    var kurumIdObj = cmd.ExecuteScalar();
                    if (kurumIdObj == null || kurumIdObj is DBNull)
                        return null;
                    return GetKurumSayfa(Convert.ToInt32(kurumIdObj));
                }
            }
        }

        private string GetKurumSlugById(int kurumId)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumSlugKolonuVarMi(conn))
                    return null;

                using (var cmd = new SqlCommand(@"SELECT Slug
FROM dbo.Kurum
WHERE Id = @id AND OnayDurumu = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    return Convert.ToString(cmd.ExecuteScalar());
                }
            }
        }

        private KursDetayViewModel GetKursDetay(int id, int? oturumKullaniciId, int? oturumRol)
        {
            KursDetayViewModel model = null;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var logoSel = KurumLogoUrlSelectExpr(conn, "KurumLogoUrl");
                var kurumSlugSel = KurumSlugSelectExpr(conn, "ku.Slug", "KurumSlug");
                var kursSlugSel = KursSlugSelectExpr(conn, "k.Slug", "Slug");
                var konumK = KursKonumKolonlariVarMi(conn);
                var arsivHazir = KursArsivKolonlariVarMi(conn);
                var arsivSel = arsivHazir
                    ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT) AS ArsivlendiMi, k.ArsivTarihi"
                    : ", CAST(0 AS BIT) AS ArsivlendiMi, CAST(NULL AS DATETIME) AS ArsivTarihi";
                var favoriSel = KursFavoriTablosuVarMi(conn)
                    ? "(SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi"
                    : "CAST(0 AS INT) AS FavoriSayisi";
                var detayFiltre = KursDetayGorunurlukFiltresiExpr(conn, "k");
                var ilanPubDetay = IlanPublicExistsClause(conn, false);
                var ilanSuffixDetay = string.IsNullOrEmpty(ilanPubDetay) ? "" : (" " + ilanPubDetay);
                var kursSql = konumK
                    ? $@"SELECT k.Id, k.Ad, {kursSlugSel}, k.KisaAciklama, k.Aciklama, k.Fiyat, k.Online, k.KapakGorsel,
                                       k.KurumId, ISNULL(ku.Ad, N'Kurum') AS KurumAd, {kurumSlugSel}, ISNULL(cat.Ad, N'Kategori') AS KategoriAd,
                                       k.KategoriId, k.OrtalamaPuan, k.DegerlendirmeSayisi, {favoriSel},
                                       k.KonumSehir, k.KonumIlce, k.KonumAdres, k.KonumEnlem, k.KonumBoylam, {logoSel}{arsivSel},
                                       (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay
                                FROM dbo.Kurs k
                                LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                                LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                                WHERE k.Id = @id AND {detayFiltre}{ilanSuffixDetay}"
                    : $@"SELECT k.Id, k.Ad, {kursSlugSel}, k.KisaAciklama, k.Aciklama, k.Fiyat, k.Online, k.KapakGorsel,
                                       k.KurumId, ISNULL(ku.Ad, N'Kurum') AS KurumAd, {kurumSlugSel}, ISNULL(cat.Ad, N'Kategori') AS KategoriAd,
                                       k.KategoriId, k.OrtalamaPuan, k.DegerlendirmeSayisi, {favoriSel}, {logoSel}{arsivSel},
                                       (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrSay
                                FROM dbo.Kurs k
                                LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                                LEFT JOIN dbo.Kategori cat ON cat.Id = k.KategoriId
                                WHERE k.Id = @id AND {detayFiltre}{ilanSuffixDetay}";
                using (var cmd = new SqlCommand(kursSql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        model = new KursDetayViewModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            KisaAciklama = r.IsDBNull(3) ? "" : r.GetString(3),
                            Aciklama = r.IsDBNull(4) ? "" : r.GetString(4),
                            Fiyat = r.GetDecimal(5),
                            Online = r.IsDBNull(6) || r.GetBoolean(6),
                            KapakGorsel = r.IsDBNull(7) ? "" : r.GetString(7),
                            KurumId = r.GetInt32(8),
                            KurumAd = r.GetString(9),
                            KurumSlug = r.IsDBNull(10) ? null : r.GetString(10),
                            KategoriAd = r.GetString(11),
                            KategoriId = r.GetInt32(12),
                            OrtalamaPuan = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                            DegerlendirmeSayisi = r.IsDBNull(14) ? 0 : Convert.ToInt32(r.GetValue(14)),
                            FavoriSayisi = r.IsDBNull(15) ? 0 : Convert.ToInt32(r.GetValue(15))
                        };
                        if (konumK)
                        {
                            model.KonumSehir = r.IsDBNull(16) ? null : r.GetString(16);
                            model.KonumIlce = r.IsDBNull(17) ? null : r.GetString(17);
                            model.KonumAdres = r.IsDBNull(18) ? null : r.GetString(18);
                            model.KonumEnlem = r.IsDBNull(19) ? (decimal?)null : r.GetDecimal(19);
                            model.KonumBoylam = r.IsDBNull(20) ? (decimal?)null : r.GetDecimal(20);
                            model.KurumLogoUrl = r.IsDBNull(21) ? null : r.GetString(21);
                            model.ArsivlendiMi = !r.IsDBNull(22) && r.GetBoolean(22);
                            model.ArsivTarihi = r.IsDBNull(23) ? (DateTime?)null : r.GetDateTime(23);
                            model.KayitliOgrenciSayisi = r.GetInt32(24);
                        }
                        else
                        {
                            model.KurumLogoUrl = r.IsDBNull(16) ? null : r.GetString(16);
                            model.ArsivlendiMi = !r.IsDBNull(17) && r.GetBoolean(17);
                            model.ArsivTarihi = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18);
                            model.KayitliOgrenciSayisi = r.GetInt32(19);
                        }
                    }
                }

                model.MarketplaceCheckoutIzni = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, model.Id);

                if (AuctionRepository.KursSatisTipiKolonuVarMi(conn))
                {
                    if (AuctionRepository.AcikArtirmaTablolariHazir(conn))
                        AuctionRepository.SyncStatuses(conn);
                    using (var cmd = new SqlCommand(@"
SELECT ISNULL(k.SatisTipi, 0), a.Id, a.Slug, a.Durum
FROM dbo.Kurs k
OUTER APPLY (
    SELECT TOP 1 aa.Id, aa.Slug, aa.Durum
    FROM dbo.AcikArtirma aa
    WHERE aa.KursId = k.Id AND aa.Aktif = 1
    ORDER BY aa.Id DESC
) a
WHERE k.Id = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                model.SatisTipi = r.GetByte(0);
                                model.AcikArtirmaMi = AuctionHelper.IsAuctionSaleType(model.SatisTipi);
                                model.AuctionId = r.IsDBNull(1) ? (int?)null : r.GetInt32(1);
                                model.AuctionSlug = r.IsDBNull(2) ? null : r.GetString(2);
                                model.AcikArtirmaDurum = r.IsDBNull(3) ? (byte?)null : r.GetByte(3);
                            }
                        }
                    }

                    if (model.AcikArtirmaMi)
                        model.IlanHemenAlFiyat = AuctionRepository.GetIlanHemenAlFiyat(conn, id);
                }

                if (KursIlanKolonlariVarMi(conn))
                {
                    var urunK = KurumUrunTablosuVarMi(conn);
                    var urunJoin = urunK ? "LEFT JOIN dbo.KurumUrun ku ON ku.Id = k.UrunId" : "";
                    var urunSel = urunK ? "ISNULL(ku.Ad, N'')" : "CAST(N'' AS NVARCHAR(300))";
                    using (var cmd = new SqlCommand(@"
SELECT k.Kontenjan, k.IlanBaslangicTarihi, k.IlanBitisTarihi, k.IlanEkAciklama, " + urunSel + @"
FROM dbo.Kurs k
" + urunJoin + @"
WHERE k.Id = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                model.Kontenjan = r.IsDBNull(0) ? (int?)null : Convert.ToInt32(r.GetValue(0));
                                model.IlanBaslangicTarihi = r.IsDBNull(1) ? (DateTime?)null : r.GetDateTime(1);
                                model.IlanBitisTarihi = r.IsDBNull(2) ? (DateTime?)null : r.GetDateTime(2);
                                model.IlanEkAciklama = r.IsDBNull(3) ? null : r.GetString(3);
                                model.UrunAd = r.IsDBNull(4) ? null : r.GetString(4);
                            }
                        }
                    }
                }

                KursDetayIliskiliKurslariDoldur(conn, model, model.Id, model.KategoriId, model.KurumId, model.Online, konumK);

                if (KursMufredatTablosuVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"SELECT Id, Baslik, Aciklama, Sira, SureDakika FROM dbo.KursMufredat
                        WHERE KursId = @id ORDER BY Sira, Id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                model.Mufredat.Add(new KursDetayMufredatModel
                                {
                                    Id = r.GetInt32(0),
                                    Baslik = r.GetString(1),
                                    Aciklama = r.IsDBNull(2) ? null : r.GetString(2),
                                    Sira = r.GetInt32(3),
                                    SureDakika = r.IsDBNull(4) ? (int?)null : r.GetInt32(4)
                                });
                            }
                        }
                    }
                }

                model.OturumKullaniciId = oturumKullaniciId;
                model.OturumOgrenciMi = oturumRol == 0;
                model.SahipOlunanKursIdleri = GetOgrenciKursIdleri(oturumKullaniciId, oturumRol);
                var favoriIds = GetOgrenciFavoriKursIdleri(oturumKullaniciId, oturumRol);
                FavoriDurumlariniIsaretle(model.BenzerKurslar, favoriIds);
                FavoriDurumlariniIsaretle(model.KurumunDigerKurslari, favoriIds);
                if (oturumKullaniciId.HasValue)
                {
                    using (var cmd = new SqlCommand("SELECT 1 FROM dbo.OgrenciKurs WHERE KursId=@k AND KullaniciId=@u", conn))
                    {
                        cmd.Parameters.AddWithValue("@k", id);
                        cmd.Parameters.AddWithValue("@u", oturumKullaniciId.Value);
                        model.KursaKayitli = cmd.ExecuteScalar() != null;
                    }
                    if (model.OturumOgrenciMi && KursFavoriTablosuVarMi(conn))
                    {
                        using (var cmd = new SqlCommand("SELECT 1 FROM dbo.KursFavori WHERE KursId=@k AND KullaniciId=@u", conn))
                        {
                            cmd.Parameters.AddWithValue("@k", id);
                            cmd.Parameters.AddWithValue("@u", oturumKullaniciId.Value);
                            model.FavorilendiMi = cmd.ExecuteScalar() != null;
                        }
                    }
                }

                using (var cmd = new SqlCommand(@"SELECT ISNULL(c.Ad, N'Kategori')
                                                  FROM dbo.KursKategori kc
                                                  INNER JOIN dbo.Kategori c ON c.Id = kc.KategoriId
                                                  WHERE kc.KursId = @id
                                                  ORDER BY c.Ad", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) model.Kategoriler.Add(r.GetString(0));
                }

                using (var cmd = new SqlCommand(@"SELECT GorselUrl FROM dbo.KursGorsel WHERE KursId = @id ORDER BY Sira, Id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) model.Galeri.Add(r.GetString(0));
                }

                KursDetaySocialLoader.PopulateSocial(
                    model,
                    conn,
                    id,
                    oturumKullaniciId,
                    oturumRol,
                    refreshCourseStats: false,
                    kursaKayitliAlreadyResolved: true);
                KurumDegerlendirmeHelper.PopulateKursDetay(model, conn, oturumKullaniciId, oturumRol);
            }
            return model;
        }
    }

    public class HomeIndexViewModel
    {
        public string AramaMetni { get; set; }
        public string SecilenSehir { get; set; }
        public string SecilenIlce { get; set; }
        public double? YakinEnlem { get; set; }
        public double? YakinBoylam { get; set; }
        public int? YakinKm { get; set; }
        /// <summary>populer=1 ile açıldığında aşağıdaki liste öğrenci sayısına göre sıralanır.</summary>
        public bool PopulerTumListe { get; set; }
        public List<KategoriSidebarModel> Kategoriler { get; set; } = new List<KategoriSidebarModel>();
        public List<KursKartModel> SliderKurslar { get; set; } = new List<KursKartModel>();
        public List<KursKartModel> PopulerKurslar { get; set; } = new List<KursKartModel>();
        public List<KursKartModel> TumKurslar { get; set; } = new List<KursKartModel>();
        public List<KurumKartModel> BulunanKurumlar { get; set; } = new List<KurumKartModel>();
        public List<KurumKartModel> PopulerKurumlar { get; set; } = new List<KurumKartModel>();
        public bool SearchMode { get; set; }
        public SearchResultsViewModel SearchResults { get; set; } = new SearchResultsViewModel();
        public SearchFilterState SearchFilter { get; set; } = new SearchFilterState();
        public List<AuctionCardViewModel> SpotlightAuctions { get; set; } = new List<AuctionCardViewModel>();
        public HashSet<int> SahipOlunanKursIdleri { get; set; } = new HashSet<int>();
        public HashSet<int> FavoriKursIdleri { get; set; } = new HashSet<int>();
    }

    public class KategoriKurslarViewModel
    {
        public int KategoriId { get; set; }
        public string KategoriAd { get; set; }
        public string AramaMetni { get; set; }
        public string SecilenSehir { get; set; }
        public string SecilenIlce { get; set; }
        public double? YakinEnlem { get; set; }
        public double? YakinBoylam { get; set; }
        public decimal? FiyatMin { get; set; }
        public decimal? FiyatMax { get; set; }
        public int? PuanMin { get; set; }
        /// <summary>online | orgun</summary>
        public string Egitim { get; set; }
        public List<KursKartModel> Kurslar { get; set; } = new List<KursKartModel>();
        public HashSet<int> SahipOlunanKursIdleri { get; set; } = new HashSet<int>();
        public HashSet<int> FavoriKursIdleri { get; set; } = new HashSet<int>();
    }

    public class KategoriSidebarModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public int? UstKategoriId { get; set; }
        public int KursSayisi { get; set; }
        public List<KategoriSidebarModel> AltKategoriler { get; set; } = new List<KategoriSidebarModel>();
    }

    public class KursKartModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string KategoriAd { get; set; }
        public string KurumAd { get; set; }
        public string KurumSlug { get; set; }
        public byte SatisTipi { get; set; }
        public bool AcikArtirmaMi { get; set; }
        public int? AuctionId { get; set; }
        public string AuctionSlug { get; set; }
        public bool Online { get; set; }
        public decimal Fiyat { get; set; }
        public string KapakGorsel { get; set; }
        public int KurumId { get; set; }
        public bool ArsivlendiMi { get; set; }
        public DateTime? ArsivTarihi { get; set; }
        /// <summary>Örgün kurslar için il/ilçe özeti; liste ve arama.</summary>
        public string KonumOzet { get; set; }
        /// <summary>Kullanıcı konumu verildiğinde km cinsinden yakınlık.</summary>
        public decimal? MesafeKm { get; set; }
        /// <summary>Tüm zamanlar OgrenciKurs kayıt sayısı (liste sıralaması / rozet).</summary>
        public int KayitliOgrenciSayisi { get; set; }
        public decimal? OrtalamaPuan { get; set; }
        public int DegerlendirmeSayisi { get; set; }
        public int FavoriSayisi { get; set; }
        public bool FavorilendiMi { get; set; }
        public decimal SearchScore { get; set; }
        public string SearchMatchSummary { get; set; }
        /// <summary>Acik artirma listelerinde kalan sure (geri sayim); yalnizca arama/aday sorgularinda doldurulur.</summary>
        public DateTime? AcikArtirmaBitisTarihi { get; set; }
        /// <summary>Site icinden sepet ve odeme acik (premium ilan).</summary>
        public bool MarketplaceCheckoutIzni { get; set; } = true;
        /// <summary>Ana sayfa sponsorlu vitrin kampanyasi ile yerlestirildi.</summary>
        public bool SponsorluVitrin { get; set; }
        /// <summary>Ana sayfa hero slider icin vitrin kampanyasina ozel goruntu (yoksa KapakGorsel).</summary>
        public string SliderVitrinGorselUrl { get; set; }
    }

    public class KurumKartModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string AciklamaOzet { get; set; }
        public string LogoUrl { get; set; }
        /// <summary>Kurumun yayındaki kurslarına yapılmış toplam öğrenci kaydı (OgrenciKurs).</summary>
        public int KayitliOgrenciSayisi { get; set; }
        public decimal SearchScore { get; set; }
        public string SearchMatchSummary { get; set; }
    }

    public class SearchFilterState
    {
        public string Query { get; set; }
        public string Sehir { get; set; }
        public string Ilce { get; set; }
        public double? Lat { get; set; }
        public double? Lng { get; set; }
        public decimal? FiyatMin { get; set; }
        public decimal? FiyatMax { get; set; }
        public int? PuanMin { get; set; }
        public string Egitim { get; set; }
        public string SonucTuru { get; set; } = "all";
        public string Siralama { get; set; } = "default";
        public int? AnaKategoriId { get; set; }
        public int? AltKategoriId { get; set; }
        public int? KurumId { get; set; }
        public string SeciliAnaKategoriAd { get; set; }
        public List<KategoriSidebarModel> AnaKategoriSecenekleri { get; set; } = new List<KategoriSidebarModel>();
        public List<KategoriSidebarModel> AltKategoriSecenekleri { get; set; } = new List<KategoriSidebarModel>();
        public List<SearchFilterOption> KurumSecenekleri { get; set; } = new List<SearchFilterOption>();
    }

    public class SearchFilterOption
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public int Sayi { get; set; }
    }

    public class SearchIntentInfo
    {
        public bool KaliteOdakli { get; set; }
        public bool UygunFiyatOdakli { get; set; }
        public string EgitimTercihi { get; set; }
        public List<string> ExpandedTerms { get; set; } = new List<string>();
        public List<string> CorrectedTerms { get; set; } = new List<string>();
        public List<string> MatchedIntentTerms { get; set; } = new List<string>();
    }

    public class SearchResultsViewModel
    {
        public string QueryNormalized { get; set; }
        public SearchFilterState FilterState { get; set; } = new SearchFilterState();
        public SearchIntentInfo IntentInfo { get; set; } = new SearchIntentInfo();
        public bool DatabaseSupportAvailable { get; set; }
        public bool UsedFallback { get; set; }
        public int TotalCourseCount { get; set; }
        public int TotalInstitutionCount { get; set; }
        public List<KursKartModel> Courses { get; set; } = new List<KursKartModel>();
        public List<KurumKartModel> Institutions { get; set; } = new List<KurumKartModel>();
    }

    public class KurumSayfaViewModel : IKurumDegerlendirmeOzeti
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string Aciklama { get; set; }
        /// <summary>Ana sayfa ve kartlarda kisa ozet; vitrinde ust bolumde de kullanilir.</summary>
        public string LogoUrl { get; set; }
        /// <summary>Kurum vitrin sayfasinda gosterilen uzun metin (panelden yonetilir).</summary>
        public string VitrinAciklama { get; set; } = "";
        public List<string> VitrinGaleriUrls { get; set; } = new List<string>();
        public List<KursKartModel> Kurslar { get; set; } = new List<KursKartModel>();
        public HashSet<int> SahipOlunanKursIdleri { get; set; } = new HashSet<int>();
        public HashSet<int> FavoriKursIdleri { get; set; } = new HashSet<int>();
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public bool OturumOgrenciMi { get; set; }
        public int? OturumKullaniciId { get; set; }
        public decimal? KurumOrtalamaPuan { get; set; }
        public int KurumDegerlendirmeSayisi { get; set; }
        public List<kursolog.Controllers.KursDetayOgrenciYorumModel> KurumOgrenciYorumlari { get; set; } = new List<kursolog.Controllers.KursDetayOgrenciYorumModel>();
        public bool KurumYorumTablosuHazir { get; set; }
        public bool KurumdanSatinAlmis { get; set; }
        public bool KurumYorumBirakabilir { get; set; }

        // ----- Detay & iletisim alanlari (042) -----
        public bool ProfilDetayHazir { get; set; }
        public string KapakGorselUrl { get; set; }
        public string Telefon { get; set; }
        public string Email { get; set; }
        public string Adres { get; set; }
        public string WebSitesi { get; set; }
        public string WhatsappNumara { get; set; }
        public string Instagram { get; set; }
        public string Facebook { get; set; }
        public string Youtube { get; set; }
        public string LinkedIn { get; set; }
        public string CalismaSaatleriJson { get; set; }
        public bool EmailGosterilsinMi { get; set; }
        public bool TelefonGosterilsinMi { get; set; }
        public bool WhatsappGosterilsinMi { get; set; }
        public bool AdresGosterilsinMi { get; set; }
        public bool KonumGosterilsinMi { get; set; }
        public bool WebGosterilsinMi { get; set; }
        public bool SosyalGosterilsinMi { get; set; }
        public bool CalismaSaatleriGosterilsinMi { get; set; }
        public List<kursolog.Helpers.KurumCalismaSaatiGun> CalismaSaatleri { get; set; } = new List<kursolog.Helpers.KurumCalismaSaatiGun>();
        public bool IletisimFormuHazir { get; set; }
    }

    public class KursDetayOgrenciYorumModel
    {
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string Yorum { get; set; }
        public byte Puan { get; set; }
        public DateTime Tarih { get; set; }
    }

    public class KursDetaySoruCevapModel
    {
        public int SoruId { get; set; }
        public string Soru { get; set; }
        public string Cevap { get; set; }
    }

    public class KursDetayKendiSoruModel
    {
        public int SoruId { get; set; }
        public string Soru { get; set; }
        public string Cevap { get; set; }
        public bool Yayinlandi { get; set; }
        public DateTime SoruTarihi { get; set; }
    }

    public class KursDetayMufredatModel
    {
        public int Id { get; set; }
        public string Baslik { get; set; }
        public string Aciklama { get; set; }
        public int Sira { get; set; }
        public int? SureDakika { get; set; }
    }

    public class KursDetayViewModel : KursKartModel, IKurumDegerlendirmeOzeti
    {
        public int KategoriId { get; set; }
        public string Aciklama { get; set; }
        public List<string> Galeri { get; set; } = new List<string>();
        public List<string> Kategoriler { get; set; } = new List<string>();
        public List<KursDetayMufredatModel> Mufredat { get; set; } = new List<KursDetayMufredatModel>();
        public List<KursKartModel> BenzerKurslar { get; set; } = new List<KursKartModel>();
        public List<KursKartModel> KurumunDigerKurslari { get; set; } = new List<KursKartModel>();
        public string KurumLogoUrl { get; set; }
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public int? OturumKullaniciId { get; set; }
        public bool OturumOgrenciMi { get; set; }
        public bool KursaKayitli { get; set; }
        public HashSet<int> SahipOlunanKursIdleri { get; set; } = new HashSet<int>();
        public bool SosyalTablolarHazir { get; set; }
        public List<KursDetaySoruCevapModel> YayindakiKursSorular { get; set; } = new List<KursDetaySoruCevapModel>();
        public List<KursDetayKendiSoruModel> KendiKursSorularim { get; set; } = new List<KursDetayKendiSoruModel>();
        public List<KursDetayOgrenciYorumModel> OgrenciYorumlari { get; set; } = new List<KursDetayOgrenciYorumModel>();
        public string UrunAd { get; set; }
        public int? Kontenjan { get; set; }
        public DateTime? IlanBaslangicTarihi { get; set; }
        public DateTime? IlanBitisTarihi { get; set; }
        public string IlanEkAciklama { get; set; }
        /// <summary>Aktif acik artirma kaydinin Durum degeri (SyncStatuses sonrasi).</summary>
        public byte? AcikArtirmaDurum { get; set; }
        /// <summary>Ilanda tanimli hemen al fiyati (acik artirma).</summary>
        public decimal? IlanHemenAlFiyat { get; set; }
        public decimal? KurumOrtalamaPuan { get; set; }
        public int KurumDegerlendirmeSayisi { get; set; }
        public List<KursDetayOgrenciYorumModel> KurumOgrenciYorumlari { get; set; } = new List<KursDetayOgrenciYorumModel>();
        public bool KurumYorumTablosuHazir { get; set; }
        public bool KurumdanSatinAlmis { get; set; }
        public bool KurumYorumBirakabilir { get; set; }
    }
}