using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;
using kursolog.Attributes;
using kursolog.Helpers;
using kursolog.Models;
using Newtonsoft.Json;

namespace kursolog.Controllers
{
    /// <summary>
    /// Öğrenci/Kurum giriş, kayıt ve kurum başvurusu. Yönlendirme sayfaları: OgrenciPanel, KurumPanel, KayitBasarili, KurumBasvuruBasarili.
    /// </summary>
    public class AccountController : Controller
    {
        private enum KurumIlanListeFiltresi
        {
            Tum,
            TaslakVeyaPasif,
            Gecmis
        }

        private static string ConnStr => Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
            ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;
        private static string PublicBaseUrl => Environment.GetEnvironmentVariable("KURSOLOG_PUBLIC_BASE_URL")
            ?? ConfigurationManager.AppSettings["PublicBaseUrl"]
            ?? "https://kursolog.org";
        private const int EmailTokenExpireHours = 24;
        private const int EmailResendCooldownSeconds = 90;

        private static bool KursKonumKolonlariVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'KonumSehir')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool KurumHazirKursKonumKolonlariVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'HazirKursKonumSehir')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool DestekTalepTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.DestekTalep', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool DestekTalepGenisletmeKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.DestekTalep', N'TalepKategori')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool EmailDogrulamaKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulandi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaTokenHash') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaTokenSonGecerlilik') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDogrulamaGonderimTarihi') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool EmailDegisimKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    COL_LENGTH(N'dbo.Kullanici', N'BekleyenEmail') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimEskiTokenHash') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimYeniTokenHash') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimEskiOnaylandi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimYeniOnaylandi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimSonGecerlilik') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kullanici', N'EmailDegisimTalepTarihi') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static string KurumLogoUrlSelectForJoin(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'LogoUrl')", conn))
            {
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull || Convert.ToInt32(o) <= 0)
                    return "CAST(N'' AS NVARCHAR(500))";
            }
            return "ISNULL(ku.LogoUrl, N'')";
        }

        private static bool KurumSlugKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'Slug')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool KursSlugKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'Slug')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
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

        private static bool KurumUrunTablolariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    OBJECT_ID(N'dbo.KurumUrun', N'U') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'UrunId') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool UrunIlanV2TablolariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    OBJECT_ID(N'dbo.Urun', N'U') IS NOT NULL AND
    OBJECT_ID(N'dbo.KurumUrunYetki', N'U') IS NOT NULL AND
    OBJECT_ID(N'dbo.Ilan', N'U') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool KursIlanKolonlariVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    COL_LENGTH(N'dbo.Kurs', N'Kontenjan') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanBaslangicTarihi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanBitisTarihi') IS NOT NULL AND
    COL_LENGTH(N'dbo.Kurs', N'IlanEkAciklama') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                cmd.Transaction = tran;
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool KursGorselTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KursGorsel', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool IlanTaslakMiKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'TaslakMi')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool IlanSilindiMiKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'SilindiMi')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool IlanHemenAlFiyatKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'HemenAlFiyat')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool IlanYayinEkOdemeKolonlariVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'YayinEkUcretOdendiMi')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool UrunSilindiMiKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Urun', N'SilindiMi')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static bool UrunKurumIcinNotKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Urun', N'KurumIcinNot')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        private static string NormalizePhoneNumber(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;

            var digits = new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
            if (string.IsNullOrWhiteSpace(digits)) return null;

            if (digits.Length == 12 && digits.StartsWith("90"))
                digits = "0" + digits.Substring(2);
            else if (digits.Length == 10 && digits.StartsWith("5"))
                digits = "0" + digits;

            return digits;
        }

        private static bool KullaniciTelefonKullanimdaMi(SqlConnection conn, string phone, byte rol, int? haricKullaniciId = null)
        {
            var normalizedPhone = NormalizePhoneNumber(phone);
            if (string.IsNullOrWhiteSpace(normalizedPhone)) return false;

            using (var cmd = new SqlCommand(@"SELECT Id, Telefon
FROM dbo.Kullanici
WHERE Telefon IS NOT NULL
  AND LTRIM(RTRIM(Telefon)) <> N''
  AND Rol = @rol
  AND (@haricId IS NULL OR Id <> @haricId)", conn))
            {
                cmd.Parameters.AddWithValue("@rol", rol);
                cmd.Parameters.AddWithValue("@haricId", haricKullaniciId.HasValue ? (object)haricKullaniciId.Value : DBNull.Value);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var mevcutTelefon = r.IsDBNull(1) ? null : r.GetString(1);
                        if (string.Equals(NormalizePhoneNumber(mevcutTelefon), normalizedPhone, StringComparison.Ordinal))
                            return true;
                    }
                }
            }

            return false;
        }

        private static bool KurumBasvuruDogrulamaTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN
    OBJECT_ID(N'dbo.KurumBasvuruDogrulama', N'U') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'KurumAdi') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'Email') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'SifreHash') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'EmailDogrulamaTokenHash') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'EmailDogrulamaTokenSonGecerlilik') IS NOT NULL AND
    COL_LENGTH(N'dbo.KurumBasvuruDogrulama', N'EmailDogrulamaGonderimTarihi') IS NOT NULL
THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private const int MaxGorselBoyutuBytes = 5 * 1024 * 1024;
        private const decimal SliderHeroGunlukUcretTry = 199m;
        private const int SliderHeroMinGun = 3;
        private const int SliderHeroMaxGun = 30;

        private static decimal? ParseKoordinat(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var t = s.Trim().Replace(',', '.');
            return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : (decimal?)null;
        }

        private static DateTime? ParseDateTimeInput(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            DateTime dt;
            if (DateTime.TryParseExact(value.Trim(),
                new[] { "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "dd.MM.yyyy HH:mm", "yyyy-MM-dd HH:mm:ss" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out dt))
            {
                return dt.ToUniversalTime();
            }
            if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.AssumeLocal, out dt))
                return dt.ToUniversalTime();
            return null;
        }

        private static DateTime? ParseDateOnlyUtc(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim();
            DateTime d;
            if (DateTime.TryParseExact(value, new[] { "yyyy-MM-dd", "dd.MM.yyyy", "d.MM.yyyy" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return DateTime.SpecifyKind(d.Date, DateTimeKind.Utc);
            if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.None, out d))
                return DateTime.SpecifyKind(d.Date, DateTimeKind.Utc);
            var u = ParseDateTimeInput(value);
            return u.HasValue ? DateTime.SpecifyKind(u.Value.Date, DateTimeKind.Utc) : (DateTime?)null;
        }

        private static bool SliderHeroDonemUygunMu(DateTime basUtcGun, DateTime bitUtcHaric, out int gunSayisi, out string hata)
        {
            gunSayisi = 0;
            hata = null;
            if (basUtcGun >= bitUtcHaric)
            {
                hata = "Bitis tarihi baslangictan sonra olmalidir.";
                return false;
            }
            gunSayisi = (bitUtcHaric.Date - basUtcGun.Date).Days;
            if (gunSayisi < SliderHeroMinGun || gunSayisi > SliderHeroMaxGun)
            {
                hata = "Slider suresi " + SliderHeroMinGun + " ile " + SliderHeroMaxGun + " gun arasinda olmalidir.";
                return false;
            }
            return true;
        }

        private static List<KurumSliderKursSecenegi> KurumSliderYayinKursSecenekleri(SqlConnection conn, int kurumId)
        {
            var list = new List<KurumSliderKursSecenegi>();
            if (!UrunIlanV2TablolariVarMi(conn)) return list;
            using (var cmd = new SqlCommand(@"
SELECT DISTINCT k.Id, COALESCE(NULLIF(LTRIM(RTRIM(i.Baslik)), N''), k.Ad) AS Baslik
FROM dbo.Kurs k
INNER JOIN dbo.Ilan i ON i.KursId = k.Id AND i.KurumId = @kurumId
  AND ISNULL(i.SilindiMi,0)=0 AND ISNULL(i.TaslakMi,0)=0
WHERE k.KurumId = @kurumId AND k.Aktif = 1
ORDER BY Baslik", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(new KurumSliderKursSecenegi { KursId = r.GetInt32(0), Baslik = r.GetString(1) });
                }
            }
            return list;
        }

        private static bool SliderHeroDonemCakisiyorMu(SqlConnection conn, int kursId, DateTime basUtc, DateTime bitUtcHaric, byte alan, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN EXISTS (
  SELECT 1 FROM dbo.KursVitrinKampanya v
  WHERE v.KursId=@kursId AND v.Alan=@alan
    AND v.Durum IN (@dYayin,@dBekleme)
    AND NOT (v.BitisUtc <= @bas OR v.BaslangicUtc >= @bit)
) THEN 1 ELSE 0 END", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kursId", kursId);
                cmd.Parameters.AddWithValue("@alan", alan);
                cmd.Parameters.AddWithValue("@dYayin", VitrinKampanyaDurumlari.Yayinda);
                cmd.Parameters.AddWithValue("@dBekleme", VitrinKampanyaDurumlari.Beklemede);
                cmd.Parameters.AddWithValue("@bas", basUtc);
                cmd.Parameters.AddWithValue("@bit", bitUtcHaric);
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static int? KurumSliderKursIdDogruMu(SqlConnection conn, int kurumId, int kursId)
        {
            using (var cmd = new SqlCommand(@"
SELECT TOP 1 k.Id FROM dbo.Kurs k
INNER JOIN dbo.Ilan i ON i.KursId = k.Id AND i.KurumId = @kurumId
  AND ISNULL(i.SilindiMi,0)=0 AND ISNULL(i.TaslakMi,0)=0
WHERE k.Id=@kursId AND k.KurumId=@kurumId AND k.Aktif = 1", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                cmd.Parameters.AddWithValue("@kursId", kursId);
                var o = cmd.ExecuteScalar();
                return o == null || o is DBNull ? (int?)null : Convert.ToInt32(o);
            }
        }

        /// <summary>Yeni veya ödenmemiş ilan kaydında yayın öncesi ödeme adımına düşülsün mü.</summary>
        private static bool KurumIlanYayinOdemeBeklet(bool yayinEkKolonlariVar, bool taslakMi, decimal toplamTry, bool ilanKaydiZatenOdendi)
        {
            return yayinEkKolonlariVar && !taslakMi && toplamTry > 0m && !ilanKaydiZatenOdendi;
        }

        private static int? ParseNullableInt(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            int result;
            return int.TryParse(value, out result) ? (int?)result : null;
        }

        private static Dictionary<int, int?> GetKategoriUstMap(SqlConnection conn)
        {
            var map = new Dictionary<int, int?>();
            using (var cmd = new SqlCommand("SELECT Id, UstKategoriId FROM dbo.Kategori", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    map[r.GetInt32(0)] = r.IsDBNull(1) ? (int?)null : r.GetInt32(1);
                }
            }
            return map;
        }

        private static void AddKategoriVeUstlerini(int kategoriId, Dictionary<int, int?> ustMap, HashSet<int> seen, List<int> result)
        {
            int? ustId;
            if (ustMap.TryGetValue(kategoriId, out ustId) && ustId.HasValue)
            {
                AddKategoriVeUstlerini(ustId.Value, ustMap, seen, result);
            }

            if (seen.Add(kategoriId))
            {
                result.Add(kategoriId);
            }
        }

        private static List<int> NormalizeKategoriIds(SqlConnection conn, IEnumerable<int> kategoriIds)
        {
            var result = new List<int>();
            var seen = new HashSet<int>();
            var ustMap = GetKategoriUstMap(conn);
            foreach (var kategoriId in kategoriIds ?? Enumerable.Empty<int>())
            {
                if (!ustMap.ContainsKey(kategoriId)) continue;
                AddKategoriVeUstlerini(kategoriId, ustMap, seen, result);
            }
            return result;
        }

        private static int ResolveAnaKategoriId(SqlConnection conn, IEnumerable<int> kategoriIds, int fallbackKategoriId)
        {
            var normalized = (kategoriIds ?? Enumerable.Empty<int>()).Distinct().ToList();
            if (normalized.Count == 0) return fallbackKategoriId;

            var ustMap = GetKategoriUstMap(conn);
            foreach (var kategoriId in normalized)
            {
                int? ustId;
                if (ustMap.TryGetValue(kategoriId, out ustId) && !ustId.HasValue)
                {
                    return kategoriId;
                }
            }

            return normalized[0];
        }

        private static string GenerateEmailVerificationToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static string HashEmailVerificationToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(token.Trim());
                return Convert.ToBase64String(sha.ComputeHash(bytes));
            }
        }

        private static string GenerateVerificationCode()
        {
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            var value = Math.Abs(BitConverter.ToInt32(bytes, 0)) % 1000000;
            return value.ToString("D6");
        }

        private static int GetRemainingCooldownSeconds(DateTime? sentAtUtc)
        {
            if (!sentAtUtc.HasValue) return 0;
            var remaining = (int)Math.Ceiling(sentAtUtc.Value.AddSeconds(EmailResendCooldownSeconds).Subtract(DateTime.UtcNow).TotalSeconds);
            return remaining > 0 ? remaining : 0;
        }

        private static bool KurumSlugKullanimdaMi(SqlConnection conn, string slug, int? kurumId = null)
        {
            using (var cmd = new SqlCommand(@"SELECT COUNT(1)
FROM dbo.Kurum
WHERE Slug = @slug
  AND (@id IS NULL OR Id <> @id)", conn))
            {
                cmd.Parameters.AddWithValue("@slug", slug);
                cmd.Parameters.AddWithValue("@id", kurumId.HasValue ? (object)kurumId.Value : DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0;
            }
        }

        private static string BuildUniqueKurumSlug(SqlConnection conn, string rawValue, int? kurumId = null)
        {
            var baseSlug = KurumSlugHelper.NormalizeSlug(rawValue);
            if (string.IsNullOrWhiteSpace(baseSlug) || baseSlug.Length < KurumSlugHelper.MinSlugLength)
                baseSlug = "kurum";
            if (KurumSlugHelper.IsReserved(baseSlug))
                baseSlug = KurumSlugHelper.EnsureWithinLength(baseSlug, kurumId ?? 1);

            var candidate = baseSlug;
            var suffix = 2;
            while (KurumSlugKullanimdaMi(conn, candidate, kurumId))
            {
                candidate = KurumSlugHelper.EnsureWithinLength(baseSlug, suffix);
                suffix++;
            }
            return candidate;
        }

        private static bool KursSlugKullanimdaMi(SqlConnection conn, string slug, int? kursId = null, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(@"SELECT COUNT(1)
FROM dbo.Kurs
WHERE Slug = @slug
  AND (@id IS NULL OR Id <> @id)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@slug", slug);
                cmd.Parameters.AddWithValue("@id", kursId.HasValue ? (object)kursId.Value : DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0;
            }
        }

        private static string BuildUniqueKursSlug(SqlConnection conn, string rawValue, int? kursId = null, SqlTransaction tran = null)
        {
            var baseSlug = KursSlugHelper.NormalizeSlug(rawValue);
            if (string.IsNullOrWhiteSpace(baseSlug) || baseSlug.Length < KursSlugHelper.MinSlugLength)
                baseSlug = "kurs";
            if (KursSlugHelper.IsReserved(baseSlug))
                baseSlug = KursSlugHelper.EnsureWithinLength(baseSlug, kursId ?? 1);

            var candidate = baseSlug;
            var suffix = 2;
            while (KursSlugKullanimdaMi(conn, candidate, kursId, tran))
            {
                candidate = KursSlugHelper.EnsureWithinLength(baseSlug, suffix);
                suffix++;
            }
            return candidate;
        }

        private void SetPendingVerificationUiState(string email, int remainingSeconds)
        {
            TempData["BekleyenDoğrulamaEmail"] = email;
            TempData["DoğrulamaTekrarBeklemeSn"] = remainingSeconds > 0 ? remainingSeconds : 0;
        }

        private void SetPendingKurumVerificationUiState(string email, int remainingSeconds)
        {
            TempData["BekleyenKurumDoğrulamaEmail"] = email;
            TempData["KurumDoğrulamaTekrarBeklemeSn"] = remainingSeconds > 0 ? remainingSeconds : 0;
        }

        private ActionResult RedirectToVerificationSource(string kaynak)
        {
            return string.Equals(kaynak, "kayit", StringComparison.OrdinalIgnoreCase)
                ? RedirectToAction("KayitBasarili")
                : RedirectToAction("Login", new { tab = "giris" });
        }

        private ActionResult RedirectToKurumVerificationSource(string kaynak)
        {
            return string.Equals(kaynak, "kurum-basvuru", StringComparison.OrdinalIgnoreCase)
                ? RedirectToAction("KurumBasvuruBasarili")
                : RedirectToAction("Login", new { tab = "giris" });
        }

        private string BuildEmailVerificationUrl(string email, string token)
        {
            var baseUrl = PublicBaseUrl.TrimEnd('/');
            return baseUrl + Url.Action("EmailDogrula", "Account", new
            {
                email = email,
                token = token
            });
        }

        private string BuildKurumBasvuruVerificationUrl(string email, string token)
        {
            var baseUrl = PublicBaseUrl.TrimEnd('/');
            return baseUrl + Url.Action("KurumBasvuruEmailDogrula", "Account", new
            {
                email = email,
                token = token
            });
        }

        private static void SendVerificationEmail(string toEmail, string fullName, string verifyUrl)
        {
            var host = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_HOST")
                ?? ConfigurationManager.AppSettings["SmtpHost"]
                ?? "mail.kursolog.org";
            var portRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PORT")
                ?? ConfigurationManager.AppSettings["SmtpPort"]
                ?? "465";
            var user = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_USER")
                ?? ConfigurationManager.AppSettings["SmtpUser"]
                ?? "no-reply@kursolog.org";
            var pass = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PASS")
                ?? ConfigurationManager.AppSettings["SmtpPass"]
                ?? "";
            var from = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_FROM")
                ?? ConfigurationManager.AppSettings["SmtpFrom"]
                ?? "no-reply@kursolog.org";
            var enableSslRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_SSL")
                ?? ConfigurationManager.AppSettings["SmtpEnableSsl"]
                ?? "true";
            var timeoutRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_TIMEOUT_MS")
                ?? ConfigurationManager.AppSettings["SmtpTimeoutMs"]
                ?? "15000";

            int port;
            if (!int.TryParse(portRaw, out port))
                port = 465;
            bool enableSsl;
            if (!bool.TryParse(enableSslRaw, out enableSsl))
                enableSsl = true;
            int timeoutMs;
            if (!int.TryParse(timeoutRaw, out timeoutMs) || timeoutMs < 1000)
                timeoutMs = 15000;

            using (var message = new MailMessage())
            {
                message.From = new MailAddress(from, "Kursolog");
                message.To.Add(new MailAddress(toEmail));
                message.Subject = "Kursolog e-posta doğrulama";
                message.IsBodyHtml = true;
                var ad = HttpUtility.HtmlEncode(string.IsNullOrWhiteSpace(fullName) ? "Merhaba" : fullName.Trim());
                var safeUrl = HttpUtility.HtmlAttributeEncode(verifyUrl);
                message.Body = @"<div style='font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1a1a1a'>
<p>" + ad + @",</p>
<p>Kursolog hesabını etkinleştirmek için aşağıdaki butona tıkla:</p>
<p><a href='" + safeUrl + @"' style='display:inline-block;background:#6f42c1;color:#fff;text-decoration:none;padding:12px 18px;border-radius:8px;font-weight:600'>E-postamı doğrula</a></p>
<p>Bağlantı 24 saat boyunca geçerlidir.</p>
<p>Buton çalışmazsa bu bağlantıyı tarayıcına yapıştırabilirsin:<br/><a href='" + safeUrl + @"'>" + HttpUtility.HtmlEncode(verifyUrl) + @"</a></p>
<p>Kursolog</p>
</div>";

                using (var client = new SmtpClient(host, port))
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    client.EnableSsl = enableSsl;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(user, pass);
                    client.Timeout = timeoutMs;
                    client.Send(message);
                }
            }
        }

        private void SendVerificationEmailAndStoreToken(SqlConnection conn, int userId, string email, string fullName)
        {
            var token = GenerateEmailVerificationToken();
            var tokenHash = HashEmailVerificationToken(token);
            var expiresAt = DateTime.UtcNow.AddHours(EmailTokenExpireHours);

            using (var cmd = new SqlCommand(@"UPDATE dbo.Kullanici
SET EmailDogrulamaTokenHash = @hash,
    EmailDogrulamaTokenSonGecerlilik = @exp,
    EmailDogrulamaGonderimTarihi = GETUTCDATE()
WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                cmd.Parameters.AddWithValue("@hash", (object)tokenHash ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@exp", expiresAt);
                cmd.ExecuteNonQuery();
            }

            var verifyUrl = BuildEmailVerificationUrl(email, token);
            try
            {
                SendVerificationEmail(email, fullName, verifyUrl);
            }
            catch (Exception)
            {
                throw;
            }
        }

        private static void SendInstitutionApplicationVerificationEmail(string toEmail, string kurumAdi, string verifyUrl)
        {
            var host = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_HOST")
                ?? ConfigurationManager.AppSettings["SmtpHost"]
                ?? "mail.kursolog.org";
            var portRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PORT")
                ?? ConfigurationManager.AppSettings["SmtpPort"]
                ?? "465";
            var user = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_USER")
                ?? ConfigurationManager.AppSettings["SmtpUser"]
                ?? "no-reply@kursolog.org";
            var pass = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PASS")
                ?? ConfigurationManager.AppSettings["SmtpPass"]
                ?? "";
            var from = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_FROM")
                ?? ConfigurationManager.AppSettings["SmtpFrom"]
                ?? "no-reply@kursolog.org";
            var enableSslRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_SSL")
                ?? ConfigurationManager.AppSettings["SmtpEnableSsl"]
                ?? "true";
            var timeoutRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_TIMEOUT_MS")
                ?? ConfigurationManager.AppSettings["SmtpTimeoutMs"]
                ?? "15000";

            int port;
            if (!int.TryParse(portRaw, out port))
                port = 465;
            bool enableSsl;
            if (!bool.TryParse(enableSslRaw, out enableSsl))
                enableSsl = true;
            int timeoutMs;
            if (!int.TryParse(timeoutRaw, out timeoutMs) || timeoutMs < 1000)
                timeoutMs = 15000;

            using (var message = new MailMessage())
            {
                message.From = new MailAddress(from, "Kursolog");
                message.To.Add(new MailAddress(toEmail));
                message.Subject = "Kursolog kurum basvurusu e-posta onayi";
                message.IsBodyHtml = true;
                var safeKurumAdi = HttpUtility.HtmlEncode(string.IsNullOrWhiteSpace(kurumAdi) ? "Kurum" : kurumAdi.Trim());
                var safeUrl = HttpUtility.HtmlAttributeEncode(verifyUrl);
                message.Body = @"<div style='font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1a1a1a'>
<p>" + safeKurumAdi + @" yetkilisi,</p>
<p>Kurum basvurunuzu sisteme iletmeden once e-posta adresinizi dogrulamaniz gerekiyor.</p>
<p><a href='" + safeUrl + @"' style='display:inline-block;background:#6f42c1;color:#fff;text-decoration:none;padding:12px 18px;border-radius:8px;font-weight:600'>E-postami dogrula ve basvuruyu tamamla</a></p>
<p>Baglanti 24 saat boyunca gecerlidir.</p>
<p>Buton calismazsa bu baglantiyi tarayiciniza yapistirabilirsiniz:<br/><a href='" + safeUrl + @"'>" + HttpUtility.HtmlEncode(verifyUrl) + @"</a></p>
<p>Kursolog</p>
</div>";

                using (var client = new SmtpClient(host, port))
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    client.EnableSsl = enableSsl;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(user, pass);
                    client.Timeout = timeoutMs;
                    client.Send(message);
                }
            }
        }

        private void QueueInstitutionApplicationVerification(SqlConnection conn, string kurumAdi, string vergiNo, string email, string telefon, string adres, string aciklama, string sifreHash)
        {
            var token = GenerateEmailVerificationToken();
            var tokenHash = HashEmailVerificationToken(token);
            var expiresAt = DateTime.UtcNow.AddHours(EmailTokenExpireHours);

            using (var cmd = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.KurumBasvuruDogrulama WHERE Email = @email)
BEGIN
    UPDATE dbo.KurumBasvuruDogrulama
    SET KurumAdi = @kurumAdi,
        VergiNo = @vergiNo,
        Telefon = @telefon,
        Adres = @adres,
        Aciklama = @aciklama,
        SifreHash = @sifreHash,
        EmailDogrulamaTokenHash = @hash,
        EmailDogrulamaTokenSonGecerlilik = @exp,
        EmailDogrulamaGonderimTarihi = GETUTCDATE(),
        DogrulamaTarihi = NULL,
        GuncellemeTarihi = GETUTCDATE()
    WHERE Email = @email;
END
ELSE
BEGIN
    INSERT INTO dbo.KurumBasvuruDogrulama
        (KurumAdi, VergiNo, Email, Telefon, Adres, Aciklama, SifreHash, EmailDogrulamaTokenHash, EmailDogrulamaTokenSonGecerlilik, EmailDogrulamaGonderimTarihi)
    VALUES
        (@kurumAdi, @vergiNo, @email, @telefon, @adres, @aciklama, @sifreHash, @hash, @exp, GETUTCDATE());
END", conn))
            {
                cmd.Parameters.AddWithValue("@kurumAdi", kurumAdi);
                cmd.Parameters.AddWithValue("@vergiNo", string.IsNullOrWhiteSpace(vergiNo) ? (object)DBNull.Value : vergiNo);
                cmd.Parameters.AddWithValue("@email", email);
                cmd.Parameters.AddWithValue("@telefon", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres);
                cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama);
                cmd.Parameters.AddWithValue("@sifreHash", sifreHash);
                cmd.Parameters.AddWithValue("@hash", tokenHash);
                cmd.Parameters.AddWithValue("@exp", expiresAt);
                cmd.ExecuteNonQuery();
            }

            SendInstitutionApplicationVerificationEmail(email, kurumAdi, BuildKurumBasvuruVerificationUrl(email, token));
        }

        private static void SendEmailChangeCodeEmail(string toEmail, string fullName, string code, string modeLabel)
        {
            var host = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_HOST")
                ?? ConfigurationManager.AppSettings["SmtpHost"]
                ?? "srvm13.trwww.com";
            var portRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PORT")
                ?? ConfigurationManager.AppSettings["SmtpPort"]
                ?? "587";
            var user = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_USER")
                ?? ConfigurationManager.AppSettings["SmtpUser"]
                ?? "no-reply@kursolog.org";
            var pass = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_PASS")
                ?? ConfigurationManager.AppSettings["SmtpPass"]
                ?? "";
            var from = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_FROM")
                ?? ConfigurationManager.AppSettings["SmtpFrom"]
                ?? "no-reply@kursolog.org";
            var enableSslRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_SSL")
                ?? ConfigurationManager.AppSettings["SmtpEnableSsl"]
                ?? "true";
            var timeoutRaw = Environment.GetEnvironmentVariable("KURSOLOG_SMTP_TIMEOUT_MS")
                ?? ConfigurationManager.AppSettings["SmtpTimeoutMs"]
                ?? "8000";

            int port;
            if (!int.TryParse(portRaw, out port)) port = 587;
            bool enableSsl;
            if (!bool.TryParse(enableSslRaw, out enableSsl)) enableSsl = true;
            int timeoutMs;
            if (!int.TryParse(timeoutRaw, out timeoutMs) || timeoutMs < 1000) timeoutMs = 8000;

            using (var message = new MailMessage())
            {
                message.From = new MailAddress(from, "Kursolog");
                message.To.Add(new MailAddress(toEmail));
                message.Subject = "Kursolog e-posta degisikligi onay kodu";
                message.IsBodyHtml = true;
                var ad = HttpUtility.HtmlEncode(string.IsNullOrWhiteSpace(fullName) ? "Merhaba" : fullName.Trim());
                var mode = HttpUtility.HtmlEncode(modeLabel);
                var safeCode = HttpUtility.HtmlEncode(code);
                message.Body = @"<div style='font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1a1a1a'>
<p>" + ad + @",</p>
<p>" + mode + @" için onay kodunuz:</p>
<p style='font-size:28px;font-weight:700;letter-spacing:4px'>" + safeCode + @"</p>
<p>Kodu profil sayfanızdaki ilgili alana girerek işlemi tamamlayabilirsiniz.</p>
<p>Bu kod 24 saat geçerlidir.</p>
<p>Kursolog</p>
</div>";

                using (var client = new SmtpClient(host, port))
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    client.EnableSsl = enableSsl;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(user, pass);
                    client.Timeout = timeoutMs;
                    client.Send(message);
                }
            }
        }

        private static void ClearPendingEmailChange(SqlConnection conn, int userId)
        {
            using (var cmd = new SqlCommand(@"UPDATE dbo.Kullanici
SET BekleyenEmail = NULL,
    EmailDegisimEskiTokenHash = NULL,
    EmailDegisimYeniTokenHash = NULL,
    EmailDegisimEskiOnaylandi = 0,
    EmailDegisimYeniOnaylandi = 0,
    EmailDegisimSonGecerlilik = NULL,
    EmailDegisimTalepTarihi = NULL
WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                cmd.ExecuteNonQuery();
            }
        }

        private void StartPendingEmailChange(SqlConnection conn, int userId, string currentEmail, string newEmail, string fullName)
        {
            var oldCode = GenerateVerificationCode();
            var newCode = GenerateVerificationCode();
            var oldHash = HashEmailVerificationToken(oldCode);
            var newHash = HashEmailVerificationToken(newCode);
            var expiresAt = DateTime.UtcNow.AddHours(EmailTokenExpireHours);

            using (var cmd = new SqlCommand(@"UPDATE dbo.Kullanici
SET BekleyenEmail = @newEmail,
    EmailDegisimEskiTokenHash = @oldHash,
    EmailDegisimYeniTokenHash = @newHash,
    EmailDegisimEskiOnaylandi = 0,
    EmailDegisimYeniOnaylandi = 0,
    EmailDegisimSonGecerlilik = @exp,
    EmailDegisimTalepTarihi = GETUTCDATE()
WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                cmd.Parameters.AddWithValue("@newEmail", newEmail);
                cmd.Parameters.AddWithValue("@oldHash", oldHash);
                cmd.Parameters.AddWithValue("@newHash", newHash);
                cmd.Parameters.AddWithValue("@exp", expiresAt);
                cmd.ExecuteNonQuery();
            }

            SendEmailChangeCodeEmail(
                currentEmail,
                fullName,
                oldCode,
                "mevcut e-posta adresi onayi");

            SendEmailChangeCodeEmail(
                newEmail,
                fullName,
                newCode,
                "yeni e-posta adresi onayi");
        }

        private static int GetEmailChangeCooldownSeconds(DateTime? requestedAtUtc)
        {
            return GetRemainingCooldownSeconds(requestedAtUtc);
        }

        private void ConfirmPendingEmailChange(SqlConnection conn, int userId, int rol, int? kurumId, string oldCode, string newCode)
        {
            string pendingEmail;
            string oldHash;
            string newHash;
            bool oldApproved;
            bool newApproved;
            DateTime? expiresAt;

            using (var cmd = new SqlCommand(@"SELECT BekleyenEmail, EmailDegisimEskiTokenHash, EmailDegisimYeniTokenHash,
EmailDegisimEskiOnaylandi, EmailDegisimYeniOnaylandi, EmailDegisimSonGecerlilik
FROM dbo.Kullanici WHERE Id = @id AND Aktif = 1", conn))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                        throw new InvalidOperationException("Kullanici bulunamadi.");

                    pendingEmail = r.IsDBNull(0) ? null : r.GetString(0);
                    oldHash = r.IsDBNull(1) ? null : r.GetString(1);
                    newHash = r.IsDBNull(2) ? null : r.GetString(2);
                    oldApproved = !r.IsDBNull(3) && r.GetBoolean(3);
                    newApproved = !r.IsDBNull(4) && r.GetBoolean(4);
                    expiresAt = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5);
                }
            }

            if (string.IsNullOrWhiteSpace(pendingEmail) || !expiresAt.HasValue || expiresAt.Value < DateTime.UtcNow)
            {
                ClearPendingEmailChange(conn, userId);
                throw new InvalidOperationException("Bekleyen e-posta degisikligi gecersiz veya suresi dolmus.");
            }

            if (!oldApproved)
            {
                var oldCodeHash = HashEmailVerificationToken(oldCode);
                if (string.IsNullOrWhiteSpace(oldCodeHash) || oldCodeHash != oldHash)
                    throw new InvalidOperationException("Mevcut e-posta kodu hatali.");
            }

            if (!newApproved)
            {
                var newCodeHash = HashEmailVerificationToken(newCode);
                if (string.IsNullOrWhiteSpace(newCodeHash) || newCodeHash != newHash)
                    throw new InvalidOperationException("Yeni e-posta kodu hatali.");
            }

            using (var tran = conn.BeginTransaction())
            {
                using (var cmd = new SqlCommand(@"UPDATE dbo.Kullanici
SET Email = @newEmail,
    EmailDogrulandi = 1,
    EmailDogrulamaTarihi = GETUTCDATE(),
    BekleyenEmail = NULL,
    EmailDegisimEskiTokenHash = NULL,
    EmailDegisimYeniTokenHash = NULL,
    EmailDegisimEskiOnaylandi = 0,
    EmailDegisimYeniOnaylandi = 0,
    EmailDegisimSonGecerlilik = NULL,
    EmailDegisimTalepTarihi = NULL
WHERE Id = @id", conn, tran))
                {
                    cmd.Parameters.AddWithValue("@id", userId);
                    cmd.Parameters.AddWithValue("@newEmail", pendingEmail);
                    cmd.ExecuteNonQuery();
                }

                if (rol == 1 && kurumId.HasValue)
                {
                    using (var cmd = new SqlCommand("UPDATE dbo.Kurum SET Email=@email WHERE Id=@kid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@email", pendingEmail);
                        cmd.Parameters.AddWithValue("@kid", kurumId.Value);
                        cmd.ExecuteNonQuery();
                    }
                }

                tran.Commit();
            }
        }

        private string GorselDogrulamaHatasi(HttpPostedFileBase file, string alanAdi, bool zorunluMu = false)
        {
            if (file == null || file.ContentLength <= 0)
            {
                return zorunluMu ? alanAdi + " zorunludur." : null;
            }

            if (file.ContentLength > MaxGorselBoyutuBytes)
            {
                return alanAdi + " en fazla 5 MB olabilir.";
            }

            var ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            if (string.IsNullOrEmpty(ext) || !IzinVerilenUzantilar.Contains(ext))
            {
                return alanAdi + " yalnizca jpg, jpeg, png, gif veya webp olabilir.";
            }

            var mime = (file.ContentType ?? "").ToLowerInvariant();
            if (!(mime.Contains("jpeg") || mime.Contains("jpg") || mime.Contains("png") || mime.Contains("gif") || mime.Contains("webp")))
            {
                return alanAdi + " yalnizca jpg, jpeg, png, gif veya webp olabilir.";
            }

            return null;
        }

        private HazirKurumKonumModel GetHazirKurumKonum(SqlConnection conn, int kurumId)
        {
            if (!KurumHazirKursKonumKolonlariVarMi(conn)) return null;

            using (var cmd = new SqlCommand(@"SELECT HazirKursKonumSehir, HazirKursKonumIlce, HazirKursKonumAdres, HazirKursKonumEnlem, HazirKursKonumBoylam
FROM dbo.Kurum WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;

                    var model = new HazirKurumKonumModel
                    {
                        Sehir = r.IsDBNull(0) ? null : r.GetString(0),
                        Ilce = r.IsDBNull(1) ? null : r.GetString(1),
                        Adres = r.IsDBNull(2) ? null : r.GetString(2),
                        Enlem = r.IsDBNull(3) ? (decimal?)null : r.GetDecimal(3),
                        Boylam = r.IsDBNull(4) ? (decimal?)null : r.GetDecimal(4)
                    };

                    return string.IsNullOrWhiteSpace(model.Sehir) ? null : model;
                }
            }
        }

        private void HazirKurumKonumViewBagAta(HazirKurumKonumModel model)
        {
            ViewBag.HazirKurumKonumVar = model != null && !string.IsNullOrWhiteSpace(model.Sehir);
            ViewBag.HazirKurumKonumSehir = model?.Sehir ?? "";
            ViewBag.HazirKurumKonumIlce = model?.Ilce ?? "";
            ViewBag.HazirKurumKonumAdres = model?.Adres ?? "";
            ViewBag.HazirKurumKonumEnlem = model?.Enlem;
            ViewBag.HazirKurumKonumBoylam = model?.Boylam;
        }

        private static void HazirKurumKonumKaydet(SqlConnection conn, int kurumId, string sehir, string ilce, string adres, decimal? enlem, decimal? boylam, SqlTransaction tran = null)
        {
            if (!KurumHazirKursKonumKolonlariVarMi(conn, tran) || string.IsNullOrWhiteSpace(sehir)) return;

            using (var cmd = new SqlCommand(@"UPDATE dbo.Kurum
SET HazirKursKonumSehir=@sehir,
    HazirKursKonumIlce=@ilce,
    HazirKursKonumAdres=@adres,
    HazirKursKonumEnlem=@enlem,
    HazirKursKonumBoylam=@boylam,
    GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                cmd.Parameters.AddWithValue("@sehir", sehir.Trim());
                cmd.Parameters.AddWithValue("@ilce", string.IsNullOrWhiteSpace(ilce) ? (object)DBNull.Value : ilce.Trim());
                cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres.Trim());
                cmd.Parameters.AddWithValue("@enlem", enlem.HasValue ? (object)enlem.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@boylam", boylam.HasValue ? (object)boylam.Value : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        private void PrepareKurumKonumFormViewBag(SqlConnection conn, HazirKurumKonumModel hazir, string formSehir, string formIlce, string formAdres, decimal? formEnlem, decimal? formBoylam, bool? varsayilanKaydet, bool ilanModu)
        {
            HazirKurumKonumViewBagAta(hazir);
            ViewBag.KonumKolonuHazir = KurumHazirKursKonumKolonlariVarMi(conn) && KursKonumKolonlariVarMi(conn);
            ViewBag.FormKonumSehir = formSehir ?? "";
            ViewBag.FormKonumIlce = formIlce ?? "";
            ViewBag.FormKonumAdres = formAdres ?? "";
            ViewBag.FormKonumEnlem = formEnlem;
            ViewBag.FormKonumBoylam = formBoylam;
            ViewBag.FormVarsayilanKonumuKaydet = varsayilanKaydet == true;
            ViewBag.KonumShowHazirBtn = ilanModu;
            ViewBag.KonumShowVarsayilanKaydet = ilanModu;
            if (ilanModu)
            {
                ViewBag.KonumPanelBaslik = "Örgün ders yeri";
                ViewBag.KonumPanelAciklama = "Kurum konumunu tek tuşla uygulayabilir veya haritadan farklı bir adres seçebilirsiniz. Haritadan seçimde il ve ilçe otomatik güncellenir.";
            }
            else
            {
                ViewBag.KonumPanelBaslik = "Kurum konumu";
                ViewBag.KonumPanelAciklama = "Bu konum kurum sayfanızda görünür ve örgün ilanlarda varsayılan olarak önerilir.";
                ViewBag.KonumShowHazirBtn = false;
            }
        }

        private static void LoadKursKonumIntoIlanForm(SqlConnection conn, KurumIlanFormModel model, int kursId)
        {
            if (!KursKonumKolonlariVarMi(conn)) return;
            using (var cmd = new SqlCommand(@"SELECT KonumSehir, KonumIlce, KonumAdres, KonumEnlem, KonumBoylam
FROM dbo.Kurs WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    model.KonumSehir = r.IsDBNull(0) ? null : r.GetString(0);
                    model.KonumIlce = r.IsDBNull(1) ? null : r.GetString(1);
                    model.KonumAdres = r.IsDBNull(2) ? null : r.GetString(2);
                    model.KonumEnlem = r.IsDBNull(3) ? (decimal?)null : r.GetDecimal(3);
                    model.KonumBoylam = r.IsDBNull(4) ? (decimal?)null : r.GetDecimal(4);
                }
            }
        }

        private bool ValidateIlanKonum(SqlConnection conn, KurumIlanFormModel model, bool isOnline, out ActionResult errorView)
        {
            errorView = null;
            if (isOnline || !KursKonumKolonlariVarMi(conn)) return true;
            if (!string.IsNullOrWhiteSpace(model.KonumSehir)) return true;
            TempData["KurumKursMesaj"] = "Örgün ilanlar için il (şehir) bilgisi zorunludur.";
            ViewBag.IlanYayinEkOdemeKolonu = IlanYayinEkOdemeKolonlariVarMi(conn);
            ViewBag.SliderGunlukTry = SliderHeroGunlukUcretTry;
            PrepareKurumKonumFormViewBag(conn, GetHazirKurumKonum(conn, (int)Session["KurumId"]), model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, model.VarsayilanKonumuKaydet, true);
            errorView = View(model);
            return false;
        }

        private void PrepKurumIlanFormViewBags(SqlConnection conn, KurumIlanFormModel model)
        {
            ViewBag.IlanYayinEkOdemeKolonu = IlanYayinEkOdemeKolonlariVarMi(conn);
            ViewBag.SliderGunlukTry = SliderHeroGunlukUcretTry;
            ViewBag.IlanReklamOzellikTablosu = IlanReklamOzellikHelper.TabloVarMi(conn);
            if (model.Id > 0 && IlanReklamOzellikHelper.TabloVarMi(conn))
                ViewBag.IlanReklamlar = IlanReklamOzellikHelper.GetForIlan(conn, model.Id);
            IlanSureKontenjanHelper.ViewBagDoldur(this, model.IlanBaslangicTarihi, model.IlanBitisTarihi, model.Kontenjan);
        }

        private bool TryApplyIlanSureKontenjan(KurumIlanFormModel model, out int fiyatGun)
        {
            fiyatGun = 0;
            var sk = IlanSureKontenjanHelper.FormdanUygula(Request, model.Kontenjan, model.IlanBaslangicTarihi, model.IlanBitisTarihi);
            if (!sk.Basarili)
            {
                TempData["KurumKursMesaj"] = sk.Hata;
                return false;
            }
            model.Kontenjan = sk.Kontenjan;
            model.IlanBaslangicTarihi = sk.IlanBaslangicTarihi;
            model.IlanBitisTarihi = sk.IlanBitisTarihi;
            fiyatGun = sk.FiyatlandirmaGun;
            return true;
        }

        private void AfterIlanKonumKaydi(SqlConnection conn, int kurumId, KurumIlanFormModel model, SqlTransaction tran = null)
        {
            if (model.Online || !KurumHazirKursKonumKolonlariVarMi(conn, tran) || !model.VarsayilanKonumuKaydet) return;
            if (string.IsNullOrWhiteSpace(model.KonumSehir)) return;
            HazirKurumKonumKaydet(conn, kurumId, model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, tran);
        }

        private static byte ParseReklamOdemeModu(System.Web.HttpRequestBase request)
        {
            byte m;
            if (byte.TryParse(request.Form["ReklamOdemeModu"], out m) && m <= IlanReklamOdemeModu.IlanSureBoyunca)
                return m;
            return IlanReklamOdemeModu.PesinToplu;
        }

        private void SyncIlanReklamFromRequest(SqlConnection conn, SqlTransaction tran, int ilanId, bool mp, bool slider, int ilanGun)
        {
            if (!IlanReklamOzellikHelper.TabloVarMi(conn, tran)) return;
            var modu = ParseReklamOdemeModu(Request);
            int? mpGun = null;
            int? slGun = null;
            int mg;
            if (int.TryParse(Request.Form["MpReklamGun"], out mg) && mg > 0)
                mpGun = IlanReklamOzellikHelper.MaxReklamGun(ilanGun, mg);
            int sg;
            if (int.TryParse(Request.Form["SliderReklamGun"], out sg) && sg > 0)
                slGun = IlanReklamOzellikHelper.MaxReklamGun(ilanGun, sg);

            if (mp)
            {
                if (!mpGun.HasValue)
                    mpGun = ilanGun > 0 ? (int?)ilanGun : null;
                var top = IlanYayinEkstraHelper.MarketplaceTutarTry(true, ilanGun);
                var gunSay = mpGun.GetValueOrDefault(ilanGun > 0 ? ilanGun : 1);
                if (gunSay < 1) gunSay = 1;
                var gunluk = Math.Round(top / gunSay, 2, MidpointRounding.AwayFromZero);
                IlanReklamOzellikHelper.UpsertPlan(conn, tran, ilanId, IlanReklamOzellikKodu.Marketplace, true, mpGun, modu, top, gunluk);
            }
            if (slider)
            {
                if (!slGun.HasValue)
                    slGun = ilanGun > 0 ? IlanYayinEkstraHelper.SliderFaturalandirmaGunSayisi(ilanGun) : 3;
                var top = IlanYayinEkstraHelper.SliderTutarTry(true, ilanGun, SliderHeroGunlukUcretTry);
                var gunSay = slGun.Value;
                if (gunSay < 1) gunSay = 1;
                var gunluk = Math.Round(top / gunSay, 2, MidpointRounding.AwayFromZero);
                IlanReklamOzellikHelper.UpsertPlan(conn, tran, ilanId, IlanReklamOzellikKodu.Slider, true, slGun, modu, top, gunluk);
            }
        }

        private static decimal HesaplaReklamPesinOdeme(SqlConnection conn, int ilanId, int ilanGun, decimal fallbackToplam, bool isAuction = false)
        {
            decimal aaUcret = IlanYayinEkstraHelper.AcikArtirmaTutarTry(isAuction);
            if (!IlanReklamOzellikHelper.TabloVarMi(conn)) return fallbackToplam;
            var reklamlar = IlanReklamOzellikHelper.GetForIlan(conn, ilanId);
            if (reklamlar.Count == 0) return Math.Max(fallbackToplam, aaUcret);
            decimal t = 0m;
            foreach (var r in reklamlar)
            {
                var gun = r.PlanlananGun ?? (ilanGun > 0 ? ilanGun : 1);
                t += IlanReklamOzellikHelper.PesinTahsilat(r.ToplamAnlasilanTry, r.OdemeModu, gun);
            }
            t += aaUcret;
            return t > 0m ? t : fallbackToplam;
        }

        private void AktifEtReklamlarAfterPayment(SqlConnection conn, SqlTransaction tran, int ilanId, int ilanGun, int? kullaniciId, int kurumId)
        {
            if (!IlanReklamOzellikHelper.TabloVarMi(conn, tran)) return;
            var bas = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);
            foreach (var r in IlanReklamOzellikHelper.GetForIlan(conn, ilanId, tran))
            {
                var gun = r.PlanlananGun ?? (ilanGun > 0 ? ilanGun : 0);
                var pesin = IlanReklamOzellikHelper.PesinTahsilat(r.ToplamAnlasilanTry, r.OdemeModu, gun > 0 ? gun : 1);
                if (pesin > 0m)
                {
                    using (var upd = new SqlCommand("UPDATE dbo.IlanReklamOzellik SET OdenenTry = OdenenTry + @p WHERE Id = @id", conn, tran))
                    {
                        upd.Parameters.AddWithValue("@p", pesin);
                        upd.Parameters.AddWithValue("@id", r.Id);
                        upd.ExecuteNonQuery();
                    }
                }
                IlanReklamOzellikHelper.AktiveEt(conn, tran, r.Id, gun, bas);
            }
        }

        private static void GetKursKonumSqlParams(bool isOnline, bool konumK, KurumIlanFormModel form,
            out object ks, out object ki, out object ka, out object ke, out object kb)
        {
            if (isOnline || !konumK || string.IsNullOrWhiteSpace(form.KonumSehir))
            {
                ks = ki = ka = ke = kb = DBNull.Value;
                return;
            }
            ks = form.KonumSehir.Trim();
            ki = string.IsNullOrWhiteSpace(form.KonumIlce) ? (object)DBNull.Value : form.KonumIlce.Trim();
            ka = string.IsNullOrWhiteSpace(form.KonumAdres) ? (object)DBNull.Value : form.KonumAdres.Trim();
            ke = form.KonumEnlem.HasValue ? (object)form.KonumEnlem.Value : DBNull.Value;
            kb = form.KonumBoylam.HasValue ? (object)form.KonumBoylam.Value : DBNull.Value;
        }

        [HttpGet]
        public ActionResult Login(string tab = null)
        {
            ViewBag.ActiveTab = tab ?? "giriş";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(string epostaVeyaTelefon, string sifre, string girisTipi = "ogrenci")
        {
            if (string.IsNullOrWhiteSpace(epostaVeyaTelefon) || string.IsNullOrWhiteSpace(sifre))
            {
                TempData["LoginHata"] = "E-posta/telefon ve şifre girin.";
                return RedirectToAction("Login", new { tab = "giris" });
            }

            var rol = girisTipi == "kurum" ? 1 : 0; // 0=Öğrenci, 1=Kurum
            int kullaniciId = 0;
            string ad = null, soyad = null, profilFotoUrl = null;
            int? kurumId = null;
            string email = null;
            bool emailDogrulandi = true;
            DateTime? emailDogrulamaGonderimTarihi = null;
            var kullaniciBulundu = false;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string sql;
                var profilFotoKolonuHazir = KullaniciProfilFotoUrlKolonuVarMi(conn);
                var emailDogrulamaHazir = EmailDogrulamaKolonlariVarMi(conn);
                var kurumBasvuruDogrulamaHazir = KurumBasvuruDogrulamaTablosuVarMi(conn);
                if (rol == 0)
                {
                    sql = @"SELECT Id, Ad, Soyad, KurumId, Email" + (profilFotoKolonuHazir ? ", ProfilFotoUrl" : "") + (emailDogrulamaHazir ? ", EmailDogrulandi, EmailDogrulamaGonderimTarihi" : "") + @" FROM dbo.Kullanici 
                            WHERE (Email = @p OR Telefon = @p) AND Rol = 0 AND Aktif = 1";
                }
                else
                {
                    sql = @"SELECT Id, Ad, Soyad, KurumId, Email" + (profilFotoKolonuHazir ? ", ProfilFotoUrl" : "") + @" FROM dbo.Kullanici 
                            WHERE Email = @p AND Rol = 1 AND Aktif = 1";
                }

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@p", epostaVeyaTelefon.Trim());
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            kullaniciBulundu = false;
                        }
                        else
                        {
                            kullaniciBulundu = true;
                            kullaniciId = r.GetInt32(0);
                            ad = r.GetString(1);
                            soyad = r.GetString(2);
                            if (!r.IsDBNull(3)) kurumId = r.GetInt32(3);
                            email = r.IsDBNull(4) ? null : r.GetString(4);
                            var profilIndex = 5;
                            if (profilFotoKolonuHazir && !r.IsDBNull(profilIndex)) profilFotoUrl = r.GetString(profilIndex);
                            if (rol == 0 && emailDogrulamaHazir)
                            {
                                var emailDogrulamaIndex = profilFotoKolonuHazir ? 6 : 5;
                                emailDogrulandi = !r.IsDBNull(emailDogrulamaIndex) && r.GetBoolean(emailDogrulamaIndex);
                                var emailGonderimIndex = emailDogrulamaIndex + 1;
                                emailDogrulamaGonderimTarihi = r.IsDBNull(emailGonderimIndex) ? (DateTime?)null : r.GetDateTime(emailGonderimIndex);
                            }
                        }
                    }
                }

                if (!kullaniciBulundu)
                {
                    if (rol == 1 && kurumBasvuruDogrulamaHazir)
                    {
                        using (var cmd = new SqlCommand(@"SELECT EmailDogrulamaGonderimTarihi
FROM dbo.KurumBasvuruDogrulama
WHERE Email = @email", conn))
                        {
                            cmd.Parameters.AddWithValue("@email", epostaVeyaTelefon.Trim());
                            var sentAtObj = cmd.ExecuteScalar();
                            if (sentAtObj != null && !(sentAtObj is DBNull))
                            {
                                TempData["LoginHata"] = "Kurum başvürünuz için e-posta doğrulamasi bekleniyor. Mail onayindan sonra başvürünuz sisteme dusecek.";
                                SetPendingKurumVerificationUiState(epostaVeyaTelefon.Trim(), GetRemainingCooldownSeconds(Convert.ToDateTime(sentAtObj)));
                                return RedirectToAction("Login", new { tab = "giris" });
                            }
                        }
                    }

                    TempData["LoginHata"] = rol == 0 ? "E-posta/telefon veya şifre hatalı." : "Kurum girişi bulunamadı veya şifre hatalı.";
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                string sifreHash;
                using (var cmd = new SqlCommand("SELECT SifreHash FROM dbo.Kullanici WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    sifreHash = (string)cmd.ExecuteScalar();
                }

                if (!SifreHelper.Dogrula(sifre, sifreHash))
                {
                    TempData["LoginHata"] = "E-posta/telefon veya şifre hatalı.";
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                if (rol == 0 && emailDogrulamaHazir && !emailDogrulandi)
                {
                    TempData["LoginHata"] = "Giriş yapmadan önce e-posta adresinizi doğrulamanız gerekiyor.";
                    SetPendingVerificationUiState(email, GetRemainingCooldownSeconds(emailDogrulamaGonderimTarihi));
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SonGirisTarihi = GETUTCDATE() WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.ExecuteNonQuery();
                }
            }

            Session["UserId"] = kullaniciId;
            Session["UserAd"] = ad;
            Session["UserSoyad"] = soyad;
            Session["UserRol"] = rol;
            Session["UserProfilFotoUrl"] = profilFotoUrl;
            if (kurumId.HasValue) Session["KurumId"] = kurumId.Value;

            if (rol == 1)
            {
                return RedirectToAction("KurumPanel");
            }
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(string ad, string soyad, string eposta, string telefon, string sifre)
        {
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad) || string.IsNullOrWhiteSpace(eposta) || string.IsNullOrWhiteSpace(sifre))
            {
                TempData["KayıtHata"] = "Ad, soyad, e-posta ve şifre zorunludur.";
                return RedirectToAction("Login", new { tab = "kayit" });
            }

            eposta = eposta.Trim();
            telefon = string.IsNullOrWhiteSpace(telefon) ? null : telefon.Trim();
            if (sifre.Length < 6)
            {
                TempData["KayıtHata"] = "Şifre en az 6 karakter olmalıdır.";
                return RedirectToAction("Login", new { tab = "kayit" });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDogrulamaKolonlariVarMi(conn))
                {
                    TempData["KayıtHata"] = "E-posta doğrulama altyapısı hazır değil. App_Data/014_Email_Doğrulama.sql betiğini çalıştırın.";
                    return RedirectToAction("Login", new { tab = "kayit" });
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Email = @e", conn))
                {
                    cmd.Parameters.AddWithValue("@e", eposta);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["KayıtHata"] = "Bu e-posta adresi zaten kayıtlı.";
                        return RedirectToAction("Login", new { tab = "kayit" });
                    }
                }
                if (KullaniciTelefonKullanimdaMi(conn, telefon, 0))
                {
                    TempData["KayıtHata"] = "Bu telefon numarası başka bir öğrenci hesabında kullanılıyor.";
                    return RedirectToAction("Login", new { tab = "kayit" });
                }

                var sifreHash = SifreHelper.Hashle(sifre);
                var sql = @"INSERT INTO dbo.Kullanici (Ad, Soyad, Email, Telefon, SifreHash, Rol, Aktif, EmailDogrulandi) 
                            VALUES (@ad, @soyad, @email, @tel, @hash, 0, 1, 0);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";
                int kullaniciId;
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@soyad", soyad.Trim());
                    cmd.Parameters.AddWithValue("@email", eposta);
                    cmd.Parameters.AddWithValue("@tel", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                    cmd.Parameters.AddWithValue("@hash", sifreHash);
                    kullaniciId = Convert.ToInt32(cmd.ExecuteScalar());
                }

                try
                {
                    SendVerificationEmailAndStoreToken(conn, kullaniciId, eposta, (ad + " " + soyad).Trim());
                }
                catch (Exception ex)
                {
                    TempData["KayıtUyari"] = "Hesap oluşturuldu fakat doğrulama e-postası şu anda gönderilemedi. Giriş ekranından tekrar deneyebilirsiniz. Teknik detay: " + ex.Message;
                }
            }

            SetPendingVerificationUiState(eposta, EmailResendCooldownSeconds);
            return RedirectToAction("KayitBasarili");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBasvuru(string kurumAdi, string vergiNo, string eposta, string telefon, string sifre, string adres, string aciklama)
        {
            if (string.IsNullOrWhiteSpace(kurumAdi) || string.IsNullOrWhiteSpace(eposta))
            {
                TempData["KurumHata"] = "Kurum adı ve e-posta zorunludur.";
                return RedirectToAction("Login", new { tab = "kurum" });
            }
            if (string.IsNullOrWhiteSpace(sifre) || sifre.Length < 6)
            {
                TempData["KurumHata"] = "Şifre en az 6 karakter olmalıdır.";
                return RedirectToAction("Login", new { tab = "kurum" });
            }

            eposta = eposta.Trim();
            kurumAdi = kurumAdi.Trim();
            vergiNo = string.IsNullOrWhiteSpace(vergiNo) ? null : vergiNo.Trim();
            telefon = string.IsNullOrWhiteSpace(telefon) ? null : telefon.Trim();
            adres = string.IsNullOrWhiteSpace(adres) ? null : adres.Trim();
            aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim();
            var sifreHash = SifreHelper.Hashle(sifre);
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBasvuruDogrulamaTablosuVarMi(conn))
                {
                    TempData["KurumHata"] = "Kurum başvuru e-posta doğrulama altyapisi hazir degil. App_Data/017_Kurum_Başvuru_Email_Doğrulama.sql betiğini çalıştırin.";
                    return RedirectToAction("Login", new { tab = "kurum" });
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Email = @e", conn))
                {
                    cmd.Parameters.AddWithValue("@e", eposta);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["KurumHata"] = "Bu e-posta adresi zaten kullaniliyor.";
                        return RedirectToAction("Login", new { tab = "kurum" });
                    }
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kurum WHERE Email = @e", conn))
                {
                    cmd.Parameters.AddWithValue("@e", eposta);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["KurumHata"] = "Bu e-posta adresiyle daha once kurum başvurusu yapilmis.";
                        return RedirectToAction("Login", new { tab = "kurum" });
                    }
                }
                if (KullaniciTelefonKullanimdaMi(conn, telefon, 1))
                {
                    TempData["KurumHata"] = "Bu telefon numarası başka bir kurum hesabında kullanılıyor.";
                    return RedirectToAction("Login", new { tab = "kurum" });
                }

                DateTime? oncekiGonderim = null;
                using (var cmd = new SqlCommand("SELECT EmailDogrulamaGonderimTarihi FROM dbo.KurumBasvuruDogrulama WHERE Email = @e", conn))
                {
                    cmd.Parameters.AddWithValue("@e", eposta);
                    var o = cmd.ExecuteScalar();
                    if (o != null && !(o is DBNull))
                        oncekiGonderim = Convert.ToDateTime(o);
                }

                var beklemeSn = GetRemainingCooldownSeconds(oncekiGonderim);
                if (beklemeSn > 0)
                {
                    using (var cmd = new SqlCommand(@"
UPDATE dbo.KurumBasvuruDogrulama
SET KurumAdi = @kurumAdi,
    VergiNo = @vergiNo,
    Telefon = @telefon,
    Adres = @adres,
    Aciklama = @aciklama,
    SifreHash = @sifreHash,
    GuncellemeTarihi = GETUTCDATE()
WHERE Email = @email", conn))
                    {
                        cmd.Parameters.AddWithValue("@kurumAdi", kurumAdi);
                        cmd.Parameters.AddWithValue("@vergiNo", string.IsNullOrWhiteSpace(vergiNo) ? (object)DBNull.Value : vergiNo);
                        cmd.Parameters.AddWithValue("@telefon", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                        cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres);
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama);
                        cmd.Parameters.AddWithValue("@sifreHash", sifreHash);
                        cmd.Parameters.AddWithValue("@email", eposta);
                        cmd.ExecuteNonQuery();
                    }

                    TempData["KurumBaşvuruUyari"] = "Doğrulama e-postasi zaten gonderildi. Tekrar istemek için biraz bekleyin.";
                    SetPendingKurumVerificationUiState(eposta, beklemeSn);
                    return RedirectToAction("KurumBasvuruBasarili");
                }

                try
                {
                    QueueInstitutionApplicationVerification(conn, kurumAdi, vergiNo, eposta, telefon, adres, aciklama, sifreHash);
                    TempData["KurumBaşvuruMesaj"] = "E-posta onayi tamamlandiginda kurum başvürünuz inceleme sirasina alinacak.";
                }
                catch (Exception ex)
                {
                    TempData["KurumBaşvuruUyari"] = "Doğrulama e-postasi simdilik gonderilemedi. Daha sonra tekrar deneyin. Teknik detay: " + ex.Message;
                }
            }

            SetPendingKurumVerificationUiState(eposta, EmailResendCooldownSeconds);
            return RedirectToAction("KurumBasvuruBasarili");
        }

        [HttpGet]
        public ActionResult EmailDogrula(string email, string token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["LoginHata"] = "Doğrulama bağlantısı geçersiz.";
                return RedirectToAction("Login", new { tab = "giris" });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDogrulamaKolonlariVarMi(conn))
                {
                    TempData["LoginHata"] = "E-posta doğrulama altyapısı hazır değil.";
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                using (var cmd = new SqlCommand(@"SELECT Id, Ad, Soyad, EmailDogrulandi, EmailDogrulamaTokenHash, EmailDogrulamaTokenSonGecerlilik
FROM dbo.Kullanici
WHERE Email = @email AND Rol = 0 AND Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email.Trim());
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["LoginHata"] = "Doğrulanacak hesap bulunamadı.";
                            return RedirectToAction("Login", new { tab = "giris" });
                        }

                        var userId = r.GetInt32(0);
                        var fullName = ((r.IsDBNull(1) ? "" : r.GetString(1)) + " " + (r.IsDBNull(2) ? "" : r.GetString(2))).Trim();
                        var alreadyVerified = !r.IsDBNull(3) && r.GetBoolean(3);
                        var tokenHash = r.IsDBNull(4) ? null : r.GetString(4);
                        var expiresAt = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5);

                        if (alreadyVerified)
                        {
                            TempData["KayıtMesaj"] = "E-posta adresiniz zaten doğrulanmış.";
                            return RedirectToAction("Login", new { tab = "giris" });
                        }

                        if (string.IsNullOrWhiteSpace(tokenHash) || !expiresAt.HasValue || expiresAt.Value < DateTime.UtcNow || tokenHash != HashEmailVerificationToken(token))
                        {
                            TempData["LoginHata"] = "Doğrulama bağlantısı geçersiz veya süresi dolmuş.";
                            SetPendingVerificationUiState(email.Trim(), 0);
                            return RedirectToAction("Login", new { tab = "giris" });
                        }

                        r.Close();

                        using (var upd = new SqlCommand(@"UPDATE dbo.Kullanici
SET EmailDogrulandi = 1,
    EmailDogrulamaTokenHash = NULL,
    EmailDogrulamaTokenSonGecerlilik = NULL,
    EmailDogrulamaTarihi = GETUTCDATE()
WHERE Id = @id", conn))
                        {
                            upd.Parameters.AddWithValue("@id", userId);
                            upd.ExecuteNonQuery();
                        }

                        TempData["KayıtMesaj"] = string.IsNullOrWhiteSpace(fullName)
                            ? "E-posta adresiniz doğrulandı. Artık giriş yapabilirsiniz."
                            : fullName + ", e-posta adresiniz doğrulandı. Artık giriş yapabilirsiniz.";
                        return RedirectToAction("Login", new { tab = "giris" });
                    }
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EmailDogrulamaTekrarGonder(string email, string kaynak = null)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["LoginHata"] = "Doğrulama e-postası için bir e-posta adresi girin.";
                return RedirectToVerificationSource(kaynak);
            }

            email = email.Trim();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDogrulamaKolonlariVarMi(conn))
                {
                    TempData["LoginHata"] = "E-posta doğrulama altyapısı hazır değil.";
                    return RedirectToVerificationSource(kaynak);
                }

                using (var cmd = new SqlCommand(@"SELECT Id, Ad, Soyad, EmailDogrulandi, EmailDogrulamaGonderimTarihi
FROM dbo.Kullanici
WHERE Email = @email AND Rol = 0 AND Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["LoginHata"] = "Bu e-posta ile kayıtlı öğrenci hesabı bulunamadı.";
                            return RedirectToVerificationSource(kaynak);
                        }

                        var userId = r.GetInt32(0);
                        var fullName = ((r.IsDBNull(1) ? "" : r.GetString(1)) + " " + (r.IsDBNull(2) ? "" : r.GetString(2))).Trim();
                        var alreadyVerified = !r.IsDBNull(3) && r.GetBoolean(3);
                        var gonderimTarihi = r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4);
                        if (alreadyVerified)
                        {
                            TempData["KayıtMesaj"] = "Bu e-posta adresi zaten doğrulanmış.";
                            return RedirectToVerificationSource(kaynak);
                        }

                        var beklemeSn = GetRemainingCooldownSeconds(gonderimTarihi);
                        if (beklemeSn > 0)
                        {
                            TempData["KayıtUyari"] = "Yeni kod istemek için biraz bekleyin.";
                            SetPendingVerificationUiState(email, beklemeSn);
                            return RedirectToVerificationSource(kaynak);
                        }

                        r.Close();
                        try
                        {
                            SendVerificationEmailAndStoreToken(conn, userId, email, fullName);
                            TempData["KayıtMesaj"] = "Doğrulama e-postası tekrar gönderildi.";
                        }
                        catch (Exception ex)
                        {
                            TempData["LoginHata"] = "Doğrulama e-postası gönderilemedi. Teknik detay: " + ex.Message;
                        }
                        SetPendingVerificationUiState(email, EmailResendCooldownSeconds);
                        return RedirectToVerificationSource(kaynak);
                    }
                }
            }
        }

        [HttpGet]
        public ActionResult KurumBasvuruEmailDogrula(string email, string token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["LoginHata"] = "Kurum başvuru doğrulama bağlantısi gecersiz.";
                return RedirectToAction("Login", new { tab = "giris" });
            }

            email = email.Trim();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBasvuruDogrulamaTablosuVarMi(conn))
                {
                    TempData["LoginHata"] = "Kurum başvuru doğrulama altyapisi hazir degil.";
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                string kurumAdi = null;
                string vergiNo = null;
                string telefon = null;
                string adres = null;
                string aciklama = null;
                string sifreHash = null;
                string tokenHash = null;
                DateTime? expiresAt = null;

                using (var cmd = new SqlCommand(@"SELECT KurumAdi, VergiNo, Telefon, Adres, Aciklama, SifreHash,
EmailDogrulamaTokenHash, EmailDogrulamaTokenSonGecerlilik
FROM dbo.KurumBasvuruDogrulama
WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["LoginHata"] = "Bekleyen kurum başvuru doğrulamasi bulunamadı.";
                            return RedirectToAction("Login", new { tab = "giris" });
                        }

                        kurumAdi = r.GetString(0);
                        vergiNo = r.IsDBNull(1) ? null : r.GetString(1);
                        telefon = r.IsDBNull(2) ? null : r.GetString(2);
                        adres = r.IsDBNull(3) ? null : r.GetString(3);
                        aciklama = r.IsDBNull(4) ? null : r.GetString(4);
                        sifreHash = r.GetString(5);
                        tokenHash = r.IsDBNull(6) ? null : r.GetString(6);
                        expiresAt = r.IsDBNull(7) ? (DateTime?)null : r.GetDateTime(7);
                    }
                }

                if (string.IsNullOrWhiteSpace(tokenHash) || !expiresAt.HasValue || expiresAt.Value < DateTime.UtcNow || tokenHash != HashEmailVerificationToken(token))
                {
                    TempData["LoginHata"] = "Kurum başvuru doğrulama bağlantısi gecersiz veya suresi dolmus.";
                    SetPendingKurumVerificationUiState(email, 0);
                    return RedirectToAction("Login", new { tab = "giris" });
                }

                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["LoginHata"] = "Bu e-posta adresi zaten kullaniliyor.";
                        return RedirectToAction("Login", new { tab = "giris" });
                    }
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kurum WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["LoginHata"] = "Bu e-posta adresiyle daha once kurum başvurusu oluşturulmuş.";
                        return RedirectToAction("Login", new { tab = "giris" });
                    }
                }

                var slugHazir = KurumSlugKolonuVarMi(conn);
                var slug = slugHazir ? BuildUniqueKurumSlug(conn, kurumAdi) : null;

                using (var tran = conn.BeginTransaction())
                {
                    using (var cmd = new SqlCommand(
                        slugHazir
                            ? @"INSERT INTO dbo.Kurum (Ad, VergiNo, Email, Telefon, Adres, Aciklama, OnayDurumu, SifreHash, Slug)
VALUES (@ad, @vergiNo, @email, @telefon, @adres, @aciklama, 0, @sifreHash, @slug)"
                            : @"INSERT INTO dbo.Kurum (Ad, VergiNo, Email, Telefon, Adres, Aciklama, OnayDurumu, SifreHash)
VALUES (@ad, @vergiNo, @email, @telefon, @adres, @aciklama, 0, @sifreHash)", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@ad", kurumAdi);
                        cmd.Parameters.AddWithValue("@vergiNo", string.IsNullOrWhiteSpace(vergiNo) ? (object)DBNull.Value : vergiNo);
                        cmd.Parameters.AddWithValue("@email", email);
                        cmd.Parameters.AddWithValue("@telefon", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                        cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres);
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama);
                        cmd.Parameters.AddWithValue("@sifreHash", sifreHash);
                        if (slugHazir) cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand("DELETE FROM dbo.KurumBasvuruDogrulama WHERE Email = @email", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@email", email);
                        cmd.ExecuteNonQuery();
                    }

                    tran.Commit();
                }

                TempData["KayıtMesaj"] = "E-posta doğrulandi. Kurum başvürünuz inceleme sirasina alindi.";
                return RedirectToAction("Login", new { tab = "giris" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBasvuruDogrulamaTekrarGonder(string email, string kaynak = null)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["KurumHata"] = "Doğrulama e-postasi için bir e-posta adresi girin.";
                return RedirectToKurumVerificationSource(kaynak);
            }

            email = email.Trim();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBasvuruDogrulamaTablosuVarMi(conn))
                {
                    TempData["KurumHata"] = "Kurum başvuru doğrulama altyapisi hazir degil.";
                    return RedirectToKurumVerificationSource(kaynak);
                }

                string kurumAdi = null;
                string vergiNo = null;
                string telefon = null;
                string adres = null;
                string aciklama = null;
                string sifreHash = null;
                DateTime? sentAt = null;

                using (var cmd = new SqlCommand(@"SELECT KurumAdi, VergiNo, Telefon, Adres, Aciklama, SifreHash, EmailDogrulamaGonderimTarihi
FROM dbo.KurumBasvuruDogrulama
WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["KurumHata"] = "Bekleyen kurum başvurusu doğrulamasi bulunamadı.";
                            return RedirectToKurumVerificationSource(kaynak);
                        }

                        kurumAdi = r.GetString(0);
                        vergiNo = r.IsDBNull(1) ? null : r.GetString(1);
                        telefon = r.IsDBNull(2) ? null : r.GetString(2);
                        adres = r.IsDBNull(3) ? null : r.GetString(3);
                        aciklama = r.IsDBNull(4) ? null : r.GetString(4);
                        sifreHash = r.GetString(5);
                        sentAt = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6);
                    }
                }

                var beklemeSn = GetRemainingCooldownSeconds(sentAt);
                if (beklemeSn > 0)
                {
                    TempData["KurumBaşvuruUyari"] = "Yeni doğrulama e-postasi için biraz bekleyin.";
                    SetPendingKurumVerificationUiState(email, beklemeSn);
                    return RedirectToKurumVerificationSource(kaynak);
                }

                try
                {
                    QueueInstitutionApplicationVerification(conn, kurumAdi, vergiNo, email, telefon, adres, aciklama, sifreHash);
                    TempData["KurumBaşvuruMesaj"] = "Kurum başvuru doğrulama e-postasi tekrar gonderildi.";
                }
                catch (Exception ex)
                {
                    TempData["KurumHata"] = "Doğrulama e-postasi gonderilemedi. Teknik detay: " + ex.Message;
                }

                SetPendingKurumVerificationUiState(email, EmailResendCooldownSeconds);
                return RedirectToKurumVerificationSource(kaynak);
            }
        }

        [AuthorizeSession]
        public ActionResult OgrenciPanel()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            ViewBag.Ad = Session["UserAd"];
            ViewBag.Soyad = Session["UserSoyad"];
            ViewBag.KayitliKursSayisi = 0;
            ViewBag.SepetUrunSayisi = 0;
            ViewBag.SoruSayisi = 0;
            ViewBag.CevaplananSoruSayisi = 0;
            ViewBag.FavoriSayisi = 0;
            ViewBag.OkunmamisMesajSayisi = 0;

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.OgrenciKurs WHERE KullaniciId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    ViewBag.KayitliKursSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                }

                using (var cmd = new SqlCommand(@"SELECT ISNULL(SUM(sk.Adet), 0)
FROM dbo.Sepet s
LEFT JOIN dbo.SepetKalem sk ON sk.SepetId = s.Id
WHERE s.KullaniciId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    ViewBag.SepetUrunSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                }

                if (KursFavoriTablosuVarMi(conn))
                {
                    using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KursFavori WHERE KullaniciId = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", kullaniciId);
                        ViewBag.FavoriSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }
                }

                if (KursSoruYorumTablolariVarMi(conn))
                {
                    using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KursSoru WHERE SoranKullaniciId = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", kullaniciId);
                        ViewBag.SoruSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }

                    using (var cmd = new SqlCommand(@"SELECT COUNT(1)
FROM dbo.KursSoru
WHERE SoranKullaniciId = @id
  AND KurumCevapMetni IS NOT NULL
  AND LTRIM(RTRIM(KurumCevapMetni)) <> N''", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", kullaniciId);
                        ViewBag.CevaplananSoruSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }
                }

                if (KursOgrenciMesajTablosuVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"
SELECT COUNT(1)
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE m.AliciKullaniciId = @id
  AND g.KurumId = k.KurumId
  AND g.Rol = 1
  AND m.Okundu = 0", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", kullaniciId);
                        ViewBag.OkunmamisMesajSayisi = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }
                }
            }

            return View();
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult OgrenciProfil()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            var model = new OgrenciProfilViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var profilFotoKolonuHazir = KullaniciProfilFotoUrlKolonuVarMi(conn);
                var emailDegisimHazir = EmailDegisimKolonlariVarMi(conn);
                using (var cmd = new SqlCommand(@"
SELECT k.Id, k.Ad, k.Soyad, k.Email, k.Telefon, k.KayitTarihi, k.SonGirisTarihi,
       (SELECT COUNT(1) FROM dbo.OgrenciKurs ok WHERE ok.KullaniciId = k.Id)" +
       (emailDegisimHazir ? ", k.BekleyenEmail, k.EmailDegisimTalepTarihi, k.EmailDegisimEskiOnaylandi, k.EmailDegisimYeniOnaylandi" : "") +
       (profilFotoKolonuHazir ? ", k.ProfilFotoUrl" : "") + @"
FROM dbo.Kullanici k WHERE k.Id = @id AND k.Rol = 0 AND k.Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();
                        model.Id = r.GetInt32(0);
                        model.Ad = r.GetString(1);
                        model.Soyad = r.GetString(2);
                        model.Email = r.GetString(3);
                        model.Telefon = r.IsDBNull(4) ? null : r.GetString(4);
                        model.KayitTarihi = r.GetDateTime(5);
                        model.SonGirisTarihi = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6);
                        model.KayitliKursSayisi = r.GetInt32(7);
                        var idx = 8;
                        if (emailDegisimHazir)
                        {
                            model.BekleyenEmail = r.IsDBNull(idx) ? null : r.GetString(idx);
                            model.EmailDegisimTalepTarihi = r.IsDBNull(idx + 1) ? (DateTime?)null : r.GetDateTime(idx + 1);
                            model.EmailDegisimEskiOnaylandi = !r.IsDBNull(idx + 2) && r.GetBoolean(idx + 2);
                            model.EmailDegisimYeniOnaylandi = !r.IsDBNull(idx + 3) && r.GetBoolean(idx + 3);
                            model.EmailKodTekrarBeklemeSn = GetEmailChangeCooldownSeconds(model.EmailDegisimTalepTarihi);
                            idx += 4;
                        }
                        if (profilFotoKolonuHazir && !r.IsDBNull(idx)) model.ProfilFotoUrl = r.GetString(idx);
                    }
                }
            }
            return View(model);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciProfil(string ad, string soyad, string email, string telefon, HttpPostedFileBase profilFotoDosya)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad) || string.IsNullOrWhiteSpace(email))
            {
                TempData["OgrenciProfilMesaj"] = "Ad, soyad ve e-posta zorunludur.";
                return RedirectToAction("OgrenciProfil");
            }
            ad = ad.Trim();
            soyad = soyad.Trim();
            email = email.Trim();
            telefon = string.IsNullOrWhiteSpace(telefon) ? null : telefon.Trim();
            string profilFotoYol = null;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var profilFotoKolonuHazir = KullaniciProfilFotoUrlKolonuVarMi(conn);
                var emailDegisimHazir = EmailDegisimKolonlariVarMi(conn);
                if (profilFotoDosya != null && profilFotoDosya.ContentLength > 0)
                {
                    profilFotoYol = DosyaKaydet(profilFotoDosya, "ogrenci");
                    if (profilFotoYol == null)
                    {
                        TempData["OgrenciProfilMesaj"] = "Profil fotografi gecerli bir resim dosyasi olmali (jpg, png, gif).";
                        return RedirectToAction("OgrenciProfil");
                    }
                }
                string mevcutEmail;
                using (var cmd = new SqlCommand("SELECT Email FROM dbo.Kullanici WHERE Id = @id AND Rol = 0", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    mevcutEmail = Convert.ToString(cmd.ExecuteScalar());
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Email = @e AND Id <> @id", conn))
                {
                    cmd.Parameters.AddWithValue("@e", email);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["OgrenciProfilMesaj"] = "Bu e-posta adresi başka bir hesapta kullanılıyor.";
                        return RedirectToAction("OgrenciProfil");
                    }
                }
                if (KullaniciTelefonKullanimdaMi(conn, telefon, 0, kullaniciId))
                {
                    TempData["OgrenciProfilMesaj"] = "Bu telefon numarası başka bir öğrenci hesabında kullanılıyor.";
                    return RedirectToAction("OgrenciProfil");
                }
                var emailDegisecek = !string.Equals(mevcutEmail ?? "", email, StringComparison.OrdinalIgnoreCase);
                using (var cmd = new SqlCommand(profilFotoKolonuHazir && profilFotoYol != null
                    ? @"UPDATE dbo.Kullanici SET Ad = @ad, Soyad = @soyad, Telefon = @tel, ProfilFotoUrl = @foto WHERE Id = @id AND Rol = 0"
                    : @"UPDATE dbo.Kullanici SET Ad = @ad, Soyad = @soyad, Telefon = @tel WHERE Id = @id AND Rol = 0", conn))
                {
                    cmd.Parameters.AddWithValue("@ad", ad);
                    cmd.Parameters.AddWithValue("@soyad", soyad);
                    cmd.Parameters.AddWithValue("@tel", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                    if (profilFotoKolonuHazir && profilFotoYol != null) cmd.Parameters.AddWithValue("@foto", profilFotoYol);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    if (cmd.ExecuteNonQuery() == 0) return HttpNotFound();
                }
                if (emailDegisecek)
                {
                    if (!emailDegisimHazir)
                    {
                        TempData["OgrenciProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil. App_Data/015_Email_Degisikligi_Doğrulama.sql betiğini çalıştırın.";
                        return RedirectToAction("OgrenciProfil");
                    }
                    StartPendingEmailChange(conn, kullaniciId, mevcutEmail, email, (ad + " " + soyad).Trim());
                    TempData["OgrenciProfilMesaj"] = "E-posta değişikliği başlatıldı. Eski ve yeni e-posta adreslerinize gönderilen kodları profil ekranındaki alanlara girerek onaylayın.";
                }
            }
            Session["UserAd"] = ad;
            Session["UserSoyad"] = soyad;
            if (profilFotoYol != null) Session["UserProfilFotoUrl"] = profilFotoYol;
            if (TempData["OgrenciProfilMesaj"] == null)
                TempData["OgrenciProfilMesaj"] = "Profiliniz güncellendi.";
            return RedirectToAction("OgrenciProfil");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciEmailDegisikliginiOnayla(string eskiEmailKodu, string yeniEmailKodu)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            eskiEmailKodu = (eskiEmailKodu ?? "").Trim();
            yeniEmailKodu = (yeniEmailKodu ?? "").Trim();
            if (eskiEmailKodu.Length != 6 || yeniEmailKodu.Length != 6)
            {
                TempData["OgrenciProfilMesaj"] = "Iki e-posta için de 6 haneli kod girin.";
                return RedirectToAction("OgrenciProfil");
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDegisimKolonlariVarMi(conn))
                {
                    TempData["OgrenciProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil.";
                    return RedirectToAction("OgrenciProfil");
                }

                try
                {
                    ConfirmPendingEmailChange(conn, kullaniciId, 0, null, eskiEmailKodu, yeniEmailKodu);
                    TempData["OgrenciProfilMesaj"] = "E-posta değişikliği tamamlandı.";
                }
                catch (Exception ex)
                {
                    TempData["OgrenciProfilMesaj"] = ex.Message;
                }
            }
            return RedirectToAction("OgrenciProfil");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciEmailDegisikliginiIptalEt()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (EmailDegisimKolonlariVarMi(conn))
                    ClearPendingEmailChange(conn, kullaniciId);
            }
            TempData["OgrenciProfilMesaj"] = "Bekleyen e-posta değişikliği iptal edildi.";
            return RedirectToAction("OgrenciProfil");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciEmailDegisikligiKodlariniTekrarGonder()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDegisimKolonlariVarMi(conn))
                {
                    TempData["OgrenciProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil.";
                    return RedirectToAction("OgrenciProfil");
                }

                using (var cmd = new SqlCommand(@"SELECT Email, BekleyenEmail, EmailDegisimTalepTarihi, Ad, Soyad
FROM dbo.Kullanici WHERE Id = @id AND Rol = 0 AND Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["OgrenciProfilMesaj"] = "Kullanici bulunamadı.";
                            return RedirectToAction("OgrenciProfil");
                        }

                        var mevcutEmail = r.IsDBNull(0) ? null : r.GetString(0);
                        var bekleyenEmail = r.IsDBNull(1) ? null : r.GetString(1);
                        var talepTarihi = r.IsDBNull(2) ? (DateTime?)null : r.GetDateTime(2);
                        var fullName = ((r.IsDBNull(3) ? "" : r.GetString(3)) + " " + (r.IsDBNull(4) ? "" : r.GetString(4))).Trim();

                        if (string.IsNullOrWhiteSpace(bekleyenEmail))
                        {
                            TempData["OgrenciProfilMesaj"] = "Tekrar gonderilecek bekleyen bir e-posta degisikligi yok.";
                            return RedirectToAction("OgrenciProfil");
                        }

                        var beklemeSn = GetEmailChangeCooldownSeconds(talepTarihi);
                        if (beklemeSn > 0)
                        {
                            TempData["OgrenciProfilMesaj"] = "Kodlari tekrar gondermek için " + beklemeSn + " saniye bekleyin.";
                            return RedirectToAction("OgrenciProfil");
                        }

                        r.Close();
                        StartPendingEmailChange(conn, kullaniciId, mevcutEmail, bekleyenEmail, fullName);
                        TempData["OgrenciProfilMesaj"] = "Kodlar tekrar gonderildi.";
                        return RedirectToAction("OgrenciProfil");
                    }
                }
            }
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciSifreDegistir(string mevcutSifre, string yeniSifre, string yeniSifreTekrar)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            if (string.IsNullOrWhiteSpace(mevcutSifre) || string.IsNullOrWhiteSpace(yeniSifre))
            {
                TempData["OgrenciProfilMesaj"] = "Mevcut ve yeni şifre girin.";
                return RedirectToAction("OgrenciProfil");
            }
            if (yeniSifre.Length < 6)
            {
                TempData["OgrenciProfilMesaj"] = "Yeni şifre en az 6 karakter olmalıdır.";
                return RedirectToAction("OgrenciProfil");
            }
            if (yeniSifre != yeniSifreTekrar)
            {
                TempData["OgrenciProfilMesaj"] = "Yeni şifre tekrarı eşleşmiyor.";
                return RedirectToAction("OgrenciProfil");
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string hash;
                using (var cmd = new SqlCommand("SELECT SifreHash FROM dbo.Kullanici WHERE Id = @id AND Rol = 0", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    hash = cmd.ExecuteScalar() as string;
                }
                if (string.IsNullOrEmpty(hash) || !SifreHelper.Dogrula(mevcutSifre, hash))
                {
                    TempData["OgrenciProfilMesaj"] = "Mevcut şifre hatalı.";
                    return RedirectToAction("OgrenciProfil");
                }
                var yeniHash = SifreHelper.Hashle(yeniSifre);
                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SifreHash = @h WHERE Id = @id AND Rol = 0", conn))
                {
                    cmd.Parameters.AddWithValue("@h", yeniHash);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["OgrenciProfilMesaj"] = "Şifreniz güncellendi.";
            return RedirectToAction("OgrenciProfil");
        }

        [AuthorizeKurum]
        public ActionResult KurumPanel()
        {
            ViewBag.Ad = Session["UserAd"];
            ViewBag.Soyad = Session["UserSoyad"];
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var ozet = new KurumPanelViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var liste = GetKurslarForKurum(conn, kurumId, kurumUserId);
                ozet.ToplamKurs = liste.Count;
                ozet.YayindaKurs = liste.Count(x => x.Aktif);
                ozet.AcikArtirmaKurs = liste.Count(x => x.AcikArtirmaMi);
                ozet.BekleyenYayinTalebi = liste.Count(x => x.SonOnayDurumu == 0);
                ozet.SonDurumuRed = liste.Count(x => x.SonOnayDurumu == 2);
                ozet.SonKurslar = liste.Take(5).ToList();
                ozet.MesajTablosuHazir = KursOgrenciMesajTablosuVarMi(conn);
                ozet.FavoriTablosuHazir = KursFavoriTablosuVarMi(conn);
                ozet.YorumTablosuHazir = KursYorumTablosuVarMi(conn);
                ozet.ToplamSatisGeliri = KurumToplamSatisGeliri(conn, kurumId);
                ozet.SonYediGunSiparisSayisi = KurumSonGunSiparisSayisi(conn, kurumId, 7);
                ozet.ToplamOgrenciSayisi = liste.Sum(x => x.OgrenciSayisi);
                ozet.ToplamFavoriSayisi = liste.Sum(x => x.FavoriSayisi);
                ozet.ToplamYorumSayisi = liste.Sum(x => x.DegerlendirmeSayisi);
                ozet.YanitBekleyenSoruSayisi = liste.Sum(x => x.BekleyenSoruSayisi);
                var puanToplami = liste.Sum(x => (x.OrtalamaPuan ?? 0m) * x.DegerlendirmeSayisi);
                var puanAdedi = liste.Sum(x => x.DegerlendirmeSayisi);
                ozet.OrtalamaPuan = puanAdedi > 0 ? Math.Round(puanToplami / puanAdedi, 1) : 0m;
                ozet.PopulerKurslar = liste
                    .OrderByDescending(x => x.FavoriSayisi)
                    .ThenByDescending(x => x.DegerlendirmeSayisi)
                    .ThenByDescending(x => x.OgrenciSayisi)
                    .Take(4)
                    .ToList();
                ozet.DikkatGerektirenKurslar = liste
                    .Where(x => x.BekleyenSoruSayisi > 0 || x.OkunmamisMesajSayisi > 0 || x.SonOnayDurumu == 0 || x.SonOnayDurumu == 2)
                    .OrderByDescending(x => x.BekleyenSoruSayisi)
                    .ThenByDescending(x => x.OkunmamisMesajSayisi)
                    .ThenByDescending(x => x.SonOnayDurumu == 2 ? 1 : 0)
                    .ThenBy(x => x.Aktif ? 0 : 1)
                    .Take(4)
                    .ToList();
                if (ozet.DikkatGerektirenKurslar.Count == 0)
                    ozet.DikkatGerektirenKurslar = liste.Take(4).ToList();
                if (ozet.MesajTablosuHazir)
                {
                    ozet.OkunmamisMesajSayisi = KurumKullaniciOkunmamisMesaj(conn, kurumUserId);
                    ozet.SonMesajlar = GetKurumMesajOzetleri(conn, kurumId, kurumUserId).Take(4).ToList();
                }
            }
            return View(ozet);
        }

        [AuthorizeKurum]
        public ActionResult KurumSatisOzeti()
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var model = new KurumSatisOzetiViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var liste = GetKurslarForKurum(conn, kurumId, kurumUserId);
                model.ToplamGelir = KurumToplamSatisGeliri(conn, kurumId);
                model.SonOtuzGunGelir = KurumDonemSatisGeliri(conn, kurumId, 30);
                model.TamamlananSiparisSayisi = KurumTamamlananSiparisSayisi(conn, kurumId);
                model.SonYediGunSiparis = KurumSonGunSiparisSayisi(conn, kurumId, 7);
                model.ToplamOgrenciSayisi = liste.Sum(x => x.OgrenciSayisi);
                model.ToplamFavoriSayisi = liste.Sum(x => x.FavoriSayisi);
                model.ToplamYorumSayisi = liste.Sum(x => x.DegerlendirmeSayisi);
                model.YanitBekleyenSoruSayisi = liste.Sum(x => x.BekleyenSoruSayisi);
                model.FavoriTablosuHazir = KursFavoriTablosuVarMi(conn);
                model.YorumTablosuHazir = KursYorumTablosuVarMi(conn);
                model.MesajTablosuHazir = KursOgrenciMesajTablosuVarMi(conn);
                var puanToplami = liste.Sum(x => (x.OrtalamaPuan ?? 0m) * x.DegerlendirmeSayisi);
                var puanAdedi = liste.Sum(x => x.DegerlendirmeSayisi);
                model.OrtalamaPuan = puanAdedi > 0 ? Math.Round(puanToplami / puanAdedi, 1) : 0m;
                model.EnCokFavorilenenKurslar = liste
                    .OrderByDescending(x => x.FavoriSayisi)
                    .ThenByDescending(x => x.OgrenciSayisi)
                    .Take(5)
                    .ToList();
                model.EnCokYorumAlanKurslar = liste
                    .Where(x => x.DegerlendirmeSayisi > 0)
                    .OrderByDescending(x => x.DegerlendirmeSayisi)
                    .ThenByDescending(x => x.OrtalamaPuan ?? 0m)
                    .Take(5)
                    .ToList();
                if (model.MesajTablosuHazir)
                    model.MesajHareketi = GetKurumMesajOzetleri(conn, kurumId, kurumUserId).Take(6).ToList();
                using (var cmd = new SqlCommand(@"
SELECT k.Id, k.Ad, SUM(sk.Adet) AS Adet, SUM(sk.Adet * sk.Fiyat) AS Gelir
FROM dbo.SiparisKalem sk
INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
INNER JOIN dbo.Siparis s ON s.Id = sk.SiparisId AND s.Durum = 1
WHERE k.KurumId = @kid
GROUP BY k.Id, k.Ad
ORDER BY Gelir DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.KursBazli.Add(new KurumKursSatisSatiriModel
                            {
                                KursId = r.GetInt32(0),
                                KursAd = r.GetString(1),
                                SatilanAdet = Convert.ToInt32(r.GetValue(2)),
                                Gelir = r.GetDecimal(3)
                            });
                        }
                    }
                }
                using (var cmd = new SqlCommand(@"
SELECT TOP 40 s.Id, s.OlusturmaTarihi, u.Ad, u.Soyad,
    (SELECT ISNULL(SUM(sk2.Adet * sk2.Fiyat), 0) FROM dbo.SiparisKalem sk2
     INNER JOIN dbo.Kurs k2 ON k2.Id = sk2.KursId
     WHERE sk2.SiparisId = s.Id AND k2.KurumId = @kid) AS KurumPayi
FROM dbo.Siparis s
INNER JOIN dbo.Kullanici u ON u.Id = s.KullaniciId
WHERE s.Durum = 1 AND EXISTS (
    SELECT 1 FROM dbo.SiparisKalem sk
    INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
    WHERE sk.SiparisId = s.Id AND k.KurumId = @kid)
ORDER BY s.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var pay = r.GetDecimal(4);
                            if (pay <= 0) continue;
                            model.SonSiparisler.Add(new KurumSonSiparisSatiriModel
                            {
                                SiparisId = r.GetInt32(0),
                                OlusturmaTarihi = r.GetDateTime(1),
                                OgrenciAdSoyad = r.GetString(2) + " " + r.GetString(3),
                                KurumPayi = pay
                            });
                        }
                    }
                }
            }
            return View(model);
        }

        [AuthorizeKurum]
        public ActionResult KurumMesajlar()
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var list = new List<KurumMesajOzetSatiriModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!MesajlasmaAltyapisiHazir(conn))
                {
                    TempData["KurumKursMesaj"] = "Mesajlaşma tablosu henüz yok.";
                    return RedirectToAction("KurumPanel");
                }
                list = GetKurumMesajOzetleri(conn, kurumId, kurumUserId);
            }
            return View(list);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumDestek(int? id)
        {
            var model = BuildDestekMerkeziModel((int)Session["UserId"], 1, id);
            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumDestekEkle(string kategori, string hazirBaslik, string baslik, string icerik, string kaynakUrl)
        {
            return CreateDestekTalepForCurrentUser("KurumDestek", 1, "KurumDestekMesaj", kategori, hazirBaslik, baslik, icerik, kaynakUrl);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumDestekMesajGonder(int id, string icerik)
        {
            return DestekMesajGonderForCurrentUser("KurumDestek", 1, "KurumDestekMesaj", id, icerik);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumProfil()
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = (int)Session["UserId"];
            var model = new KurumProfilViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.LogoKolonuHazir = KurumLogoUrlKolonuVarMi(conn);
                model.SlugKolonuHazir = KurumSlugKolonuVarMi(conn);
                var emailDegisimHazir = EmailDegisimKolonlariVarMi(conn);
                using (var cmd = new SqlCommand(@"SELECT ku.Ad, ku.VergiNo, ku.Email, ku.Telefon, ku.Adres, ku.Aciklama" +
                    (model.SlugKolonuHazir ? ", ku.Slug" : "") +
                    (model.LogoKolonuHazir ? ", ku.LogoUrl" : "") + " FROM dbo.Kurum ku WHERE ku.Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();
                        model.Ad = r.GetString(0);
                        model.VergiNo = r.IsDBNull(1) ? null : r.GetString(1);
                        model.Email = r.GetString(2);
                        model.Telefon = r.IsDBNull(3) ? null : r.GetString(3);
                        model.Adres = r.IsDBNull(4) ? null : r.GetString(4);
                        model.Aciklama = r.IsDBNull(5) ? null : r.GetString(5);
                        var idx = 6;
                        if (model.SlugKolonuHazir)
                        {
                            model.Slug = r.IsDBNull(idx) ? null : r.GetString(idx);
                            idx++;
                        }
                        if (model.LogoKolonuHazir && !r.IsDBNull(idx)) model.LogoUrl = r.GetString(idx);
                    }
                }
                var hazirKonum = GetHazirKurumKonum(conn, kurumId);
                model.KonumKolonuHazir = KurumHazirKursKonumKolonlariVarMi(conn) && KursKonumKolonlariVarMi(conn);
                if (hazirKonum != null)
                {
                    model.KonumSehir = hazirKonum.Sehir;
                    model.KonumIlce = hazirKonum.Ilce;
                    model.KonumAdres = hazirKonum.Adres;
                    model.KonumEnlem = hazirKonum.Enlem;
                    model.KonumBoylam = hazirKonum.Boylam;
                }
                PrepareKurumKonumFormViewBag(conn, hazirKonum, model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, false, false);
                using (var cmd = new SqlCommand("SELECT Email, Telefon FROM dbo.Kullanici WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            if (!r.IsDBNull(0)) model.Email = r.GetString(0);
                            if (!r.IsDBNull(1)) model.Telefon = r.GetString(1);
                        }
                    }
                }
                if (emailDegisimHazir)
                {
                    using (var cmd = new SqlCommand(@"SELECT BekleyenEmail, EmailDegisimTalepTarihi, EmailDegisimEskiOnaylandi, EmailDegisimYeniOnaylandi
FROM dbo.Kullanici WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", kullaniciId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                model.BekleyenEmail = r.IsDBNull(0) ? null : r.GetString(0);
                                model.EmailDegisimTalepTarihi = r.IsDBNull(1) ? (DateTime?)null : r.GetDateTime(1);
                                model.EmailDegisimEskiOnaylandi = !r.IsDBNull(2) && r.GetBoolean(2);
                                model.EmailDegisimYeniOnaylandi = !r.IsDBNull(3) && r.GetBoolean(3);
                                model.EmailKodTekrarBeklemeSn = GetEmailChangeCooldownSeconds(model.EmailDegisimTalepTarihi);
                            }
                        }
                    }
                }

                // 042: Profil detay alanlari
                if (KurumProfilDetayHelper.KolonlarHazirMi(conn))
                {
                    model.DetayKolonlariHazir = true;
                    var d = KurumProfilDetayHelper.GetDetay(conn, kurumId);
                    model.KapakGorselUrl = d.KapakGorselUrl;
                    model.WebSitesi = d.WebSitesi;
                    model.WhatsappNumara = d.WhatsappNumara;
                    model.Instagram = d.Instagram;
                    model.Facebook = d.Facebook;
                    model.Youtube = d.Youtube;
                    model.LinkedIn = d.LinkedIn;
                    model.EmailGosterilsinMi = d.EmailGosterilsinMi;
                    model.TelefonGosterilsinMi = d.TelefonGosterilsinMi;
                    model.WhatsappGosterilsinMi = d.WhatsappGosterilsinMi;
                    model.AdresGosterilsinMi = d.AdresGosterilsinMi;
                    model.KonumGosterilsinMi = d.KonumGosterilsinMi;
                    model.WebGosterilsinMi = d.WebGosterilsinMi;
                    model.SosyalGosterilsinMi = d.SosyalGosterilsinMi;
                    model.CalismaSaatleriGosterilsinMi = d.CalismaSaatleriGosterilsinMi;
                    model.CalismaSaatleri = KurumProfilDetayHelper.CalismaSaatleriParse(d.CalismaSaatleriJson);
                }
                else
                {
                    model.CalismaSaatleri = KurumProfilDetayHelper.CalismaSaatleriParse(null);
                }
            }
            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumProfil(string ad, string vergiNo, string email, string telefon, string adres, string aciklama, string slug, HttpPostedFileBase logoDosya,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam,
            HttpPostedFileBase kapakDosya, string webSitesi, string whatsappNumara, string instagram, string facebook, string youtube, string linkedIn)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = (int)Session["UserId"];
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(email))
            {
                TempData["KurumProfilMesaj"] = "Kurum adı ve e-posta zorunludur.";
                return RedirectToAction("KurumProfil");
            }
            email = email.Trim();
            ad = ad.Trim();
            telefon = string.IsNullOrWhiteSpace(telefon) ? null : telefon.Trim();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var logoHazir = KurumLogoUrlKolonuVarMi(conn);
                var slugHazir = KurumSlugKolonuVarMi(conn);
                var emailDegisimHazir = EmailDegisimKolonlariVarMi(conn);
                var normalizedSlug = slugHazir ? KurumSlugHelper.NormalizeSlug(slug) : null;
                if (slugHazir)
                {
                    if (string.IsNullOrWhiteSpace(normalizedSlug) || normalizedSlug.Length < KurumSlugHelper.MinSlugLength)
                    {
                        TempData["KurumProfilMesaj"] = "Link adi en az " + KurumSlugHelper.MinSlugLength + " karakter olmali.";
                        return RedirectToAction("KurumProfil");
                    }
                    if (!KurumSlugHelper.IsValid(normalizedSlug))
                    {
                        TempData["KurumProfilMesaj"] = "Link adi yalnizca kucuk harf, rakam ve tire icerebilir; basta veya sonda tire olamaz.";
                        return RedirectToAction("KurumProfil");
                    }
                    if (KurumSlugKullanimdaMi(conn, normalizedSlug, kurumId))
                    {
                        TempData["KurumProfilMesaj"] = "Bu link adi zaten kullanimda.";
                        return RedirectToAction("KurumProfil");
                    }
                }
                string logoYol = null;
                if (logoDosya != null && logoDosya.ContentLength > 0)
                {
                    logoYol = DosyaKaydet(logoDosya, "kurum");
                    if (logoYol == null)
                    {
                        TempData["KurumProfilMesaj"] = "Logo geçerli bir resim dosyası olmalıdır (jpg, png, gif).";
                        return RedirectToAction("KurumProfil");
                    }
                }
                string mevcutEmail;
                using (var cmd = new SqlCommand("SELECT Email FROM dbo.Kullanici WHERE Id=@id AND KurumId=@kid AND Rol=1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    mevcutEmail = Convert.ToString(cmd.ExecuteScalar());
                }
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Email=@email AND Id<>@id", conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    if (cmd.ExecuteScalar() != null)
                    {
                        TempData["KurumProfilMesaj"] = "Bu e-posta adresi başka bir hesapta kullanılıyor.";
                        return RedirectToAction("KurumProfil");
                    }
                }
                if (KullaniciTelefonKullanimdaMi(conn, telefon, 1, kullaniciId))
                {
                    TempData["KurumProfilMesaj"] = "Bu telefon numarası başka bir kurum hesabında kullanılıyor.";
                    return RedirectToAction("KurumProfil");
                }
                var emailDegisecek = !string.Equals(mevcutEmail ?? "", email, StringComparison.OrdinalIgnoreCase);
                using (var cmd = new SqlCommand(
                    (logoHazir && logoYol != null
                        ? @"UPDATE dbo.Kurum SET Ad=@ad, VergiNo=@vergi, Telefon=@tel, Adres=@adres, Aciklama=@ack, GuncellemeTarihi=GETUTCDATE(), LogoUrl=@logo"
                        : @"UPDATE dbo.Kurum SET Ad=@ad, VergiNo=@vergi, Telefon=@tel, Adres=@adres, Aciklama=@ack, GuncellemeTarihi=GETUTCDATE()") +
                    (slugHazir ? ", Slug=@slug WHERE Id=@id" : " WHERE Id=@id"), conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    cmd.Parameters.AddWithValue("@ad", ad);
                    cmd.Parameters.AddWithValue("@vergi", string.IsNullOrWhiteSpace(vergiNo) ? (object)DBNull.Value : vergiNo.Trim());
                    cmd.Parameters.AddWithValue("@tel", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                    cmd.Parameters.AddWithValue("@adres", string.IsNullOrWhiteSpace(adres) ? (object)DBNull.Value : adres.Trim());
                    cmd.Parameters.AddWithValue("@ack", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    if (logoHazir && logoYol != null) cmd.Parameters.AddWithValue("@logo", logoYol);
                    if (slugHazir) cmd.Parameters.AddWithValue("@slug", normalizedSlug);
                    cmd.ExecuteNonQuery();
                }
                if (KurumHazirKursKonumKolonlariVarMi(conn) && !string.IsNullOrWhiteSpace(konumSehir))
                {
                    var en = ParseKoordinat(konumEnlem);
                    var boy = ParseKoordinat(konumBoylam);
                    HazirKurumKonumKaydet(conn, kurumId, konumSehir, konumIlce, konumAdres, en, boy);
                }
                using (var cmd = new SqlCommand(@"UPDATE dbo.Kullanici SET Telefon=@tel WHERE Id=@id AND KurumId=@kid AND Rol=1", conn))
                {
                    cmd.Parameters.AddWithValue("@tel", string.IsNullOrWhiteSpace(telefon) ? (object)DBNull.Value : telefon);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    cmd.ExecuteNonQuery();
                }

                // 042: Profil detay alanlari + gorunurluk + calisma saatleri
                if (KurumProfilDetayHelper.KolonlarHazirMi(conn))
                {
                    string kapakYol = null;
                    if (kapakDosya != null && kapakDosya.ContentLength > 0)
                    {
                        kapakYol = DosyaKaydet(kapakDosya, "kurum-vitrin");
                        if (kapakYol == null)
                        {
                            TempData["KurumProfilMesaj"] = "Kapak gorseli gecerli bir resim dosyasi olmalidir.";
                            return RedirectToAction("KurumProfil");
                        }
                    }

                    var mevcutDetay = KurumProfilDetayHelper.GetDetay(conn, kurumId);
                    var gunler = new List<Helpers.KurumCalismaSaatiGun>();
                    for (var i = 0; i < Helpers.KurumProfilDetayHelper.GunKodlari.Length; i++)
                    {
                        var kod = Helpers.KurumProfilDetayHelper.GunKodlari[i];
                        gunler.Add(new Helpers.KurumCalismaSaatiGun
                        {
                            GunKodu = kod,
                            GunAdi = Helpers.KurumProfilDetayHelper.GunAdlari[i],
                            Kapali = string.Equals(Request.Form["cs_" + kod + "_kapali"], "true", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(Request.Form["cs_" + kod + "_kapali"], "on", StringComparison.OrdinalIgnoreCase),
                            Acilis = Request.Form["cs_" + kod + "_acilis"],
                            Kapanis = Request.Form["cs_" + kod + "_kapanis"]
                        });
                    }

                    var detay = new Helpers.KurumProfilDetayBilgi
                    {
                        KapakGorselUrl = !string.IsNullOrEmpty(kapakYol) ? kapakYol : mevcutDetay.KapakGorselUrl,
                        WebSitesi = webSitesi,
                        WhatsappNumara = whatsappNumara,
                        Instagram = instagram,
                        Facebook = facebook,
                        Youtube = youtube,
                        LinkedIn = linkedIn,
                        CalismaSaatleriJson = Helpers.KurumProfilDetayHelper.CalismaSaatleriSerialize(gunler),
                        EmailGosterilsinMi = FormBoolValue("EmailGosterilsinMi", true),
                        TelefonGosterilsinMi = FormBoolValue("TelefonGosterilsinMi", true),
                        WhatsappGosterilsinMi = FormBoolValue("WhatsappGosterilsinMi", true),
                        AdresGosterilsinMi = FormBoolValue("AdresGosterilsinMi", true),
                        KonumGosterilsinMi = FormBoolValue("KonumGosterilsinMi", true),
                        WebGosterilsinMi = FormBoolValue("WebGosterilsinMi", true),
                        SosyalGosterilsinMi = FormBoolValue("SosyalGosterilsinMi", true),
                        CalismaSaatleriGosterilsinMi = FormBoolValue("CalismaSaatleriGosterilsinMi", true)
                    };
                    KurumProfilDetayHelper.UpdateDetay(conn, null, kurumId, detay);
                }

                if (emailDegisecek)
                {
                    if (!emailDegisimHazir)
                    {
                        TempData["KurumProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil. App_Data/015_Email_Degisikligi_Doğrulama.sql betiğini çalıştırın.";
                        return RedirectToAction("KurumProfil");
                    }
                    StartPendingEmailChange(conn, kullaniciId, mevcutEmail, email, ad);
                    TempData["KurumProfilMesaj"] = "E-posta değişikliği başlatıldı. Eski ve yeni e-posta adreslerinize gönderilen kodları profil ekranındaki alanlara girerek onaylayın.";
                }
            }
            if (TempData["KurumProfilMesaj"] == null)
                TempData["KurumProfilMesaj"] = "Profil güncellendi.";
            return RedirectToAction("KurumProfil");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumEmailDegisikliginiOnayla(string eskiEmailKodu, string yeniEmailKodu)
        {
            var kullaniciId = (int)Session["UserId"];
            var kurumId = (int)Session["KurumId"];
            eskiEmailKodu = (eskiEmailKodu ?? "").Trim();
            yeniEmailKodu = (yeniEmailKodu ?? "").Trim();
            if (eskiEmailKodu.Length != 6 || yeniEmailKodu.Length != 6)
            {
                TempData["KurumProfilMesaj"] = "Iki e-posta için de 6 haneli kod girin.";
                return RedirectToAction("KurumProfil");
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDegisimKolonlariVarMi(conn))
                {
                    TempData["KurumProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil.";
                    return RedirectToAction("KurumProfil");
                }

                try
                {
                    ConfirmPendingEmailChange(conn, kullaniciId, 1, kurumId, eskiEmailKodu, yeniEmailKodu);
                    TempData["KurumProfilMesaj"] = "E-posta değişikliği tamamlandı.";
                }
                catch (Exception ex)
                {
                    TempData["KurumProfilMesaj"] = ex.Message;
                }
            }
            return RedirectToAction("KurumProfil");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumEmailDegisikliginiIptalEt()
        {
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (EmailDegisimKolonlariVarMi(conn))
                    ClearPendingEmailChange(conn, kullaniciId);
            }
            TempData["KurumProfilMesaj"] = "Bekleyen e-posta değişikliği iptal edildi.";
            return RedirectToAction("KurumProfil");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumEmailDegisikligiKodlariniTekrarGonder()
        {
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!EmailDegisimKolonlariVarMi(conn))
                {
                    TempData["KurumProfilMesaj"] = "E-posta değişiklik doğrulama altyapısı hazır değil.";
                    return RedirectToAction("KurumProfil");
                }

                using (var cmd = new SqlCommand(@"SELECT Email, BekleyenEmail, EmailDegisimTalepTarihi, Ad
FROM dbo.Kullanici WHERE Id = @id AND Rol = 1 AND Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            TempData["KurumProfilMesaj"] = "Kullanici bulunamadı.";
                            return RedirectToAction("KurumProfil");
                        }

                        var mevcutEmail = r.IsDBNull(0) ? null : r.GetString(0);
                        var bekleyenEmail = r.IsDBNull(1) ? null : r.GetString(1);
                        var talepTarihi = r.IsDBNull(2) ? (DateTime?)null : r.GetDateTime(2);
                        var fullName = r.IsDBNull(3) ? "" : r.GetString(3);

                        if (string.IsNullOrWhiteSpace(bekleyenEmail))
                        {
                            TempData["KurumProfilMesaj"] = "Tekrar gonderilecek bekleyen bir e-posta degisikligi yok.";
                            return RedirectToAction("KurumProfil");
                        }

                        var beklemeSn = GetEmailChangeCooldownSeconds(talepTarihi);
                        if (beklemeSn > 0)
                        {
                            TempData["KurumProfilMesaj"] = "Kodlari tekrar gondermek için " + beklemeSn + " saniye bekleyin.";
                            return RedirectToAction("KurumProfil");
                        }

                        r.Close();
                        StartPendingEmailChange(conn, kullaniciId, mevcutEmail, bekleyenEmail, fullName);
                        TempData["KurumProfilMesaj"] = "Kodlar tekrar gonderildi.";
                        return RedirectToAction("KurumProfil");
                    }
                }
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumSifreDegistir(string mevcutSifre, string yeniSifre, string yeniSifreTekrar)
        {
            var kullaniciId = (int)Session["UserId"];
            if (string.IsNullOrWhiteSpace(mevcutSifre) || string.IsNullOrWhiteSpace(yeniSifre))
            {
                TempData["KurumProfilMesaj"] = "Mevcut ve yeni şifre girin.";
                return RedirectToAction("KurumProfil");
            }
            if (yeniSifre.Length < 6)
            {
                TempData["KurumProfilMesaj"] = "Yeni şifre en az 6 karakter olmalıdır.";
                return RedirectToAction("KurumProfil");
            }
            if (yeniSifre != yeniSifreTekrar)
            {
                TempData["KurumProfilMesaj"] = "Yeni şifre tekrarı eşleşmiyor.";
                return RedirectToAction("KurumProfil");
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string hash;
                using (var cmd = new SqlCommand("SELECT SifreHash FROM dbo.Kullanici WHERE Id=@id AND Rol=1", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    hash = cmd.ExecuteScalar() as string;
                }
                if (!SifreHelper.Dogrula(mevcutSifre, hash))
                {
                    TempData["KurumProfilMesaj"] = "Mevcut şifre hatalı.";
                    return RedirectToAction("KurumProfil");
                }
                var yeniHash = SifreHelper.Hashle(yeniSifre);
                using (var cmd = new SqlCommand("UPDATE dbo.Kullanici SET SifreHash=@h WHERE Id=@id AND Rol=1", conn))
                {
                    cmd.Parameters.AddWithValue("@h", yeniHash);
                    cmd.Parameters.AddWithValue("@id", kullaniciId);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["KurumProfilMesaj"] = "Şifreniz güncellendi.";
            return RedirectToAction("KurumProfil");
        }

        private const int KurumVitrinAciklamaMaxLen = 8000;
        private const int KurumVitrinGaleriMaxAdet = 12;

        private static bool KurumVitrinAciklamaKolonuVarMi(SqlConnection conn)
        {
            // NVARCHAR(MAX) icin COL_LENGTH -1 doner; sys.columns ile kontrol edilir.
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

        private static bool GuvenliKurumVitrinGorselUrlMi(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            var t = url.Trim();
            if (t.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            return t.StartsWith("/Content/uploads/kurum-vitrin/", StringComparison.OrdinalIgnoreCase)
                   || t.StartsWith("/Content/uploads/kurum/", StringComparison.OrdinalIgnoreCase);
        }

        private static List<string> ParseKurumVitrinGaleriJsonYerel(string json)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                var arr = JsonConvert.DeserializeObject<List<string>>(json);
                if (arr == null) return list;
                foreach (var s in arr)
                {
                    if (GuvenliKurumVitrinGorselUrlMi(s)) list.Add(s.Trim());
                }
            }
            catch
            {
                /* yoksay */
            }
            return list;
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumVitrin()
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumVitrinViewModel { KurumId = kurumId };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (KurumSlugKolonuVarMi(conn))
                {
                    using (var slugCmd = new SqlCommand("SELECT Slug FROM dbo.Kurum WHERE Id=@id", conn))
                    {
                        slugCmd.Parameters.AddWithValue("@id", kurumId);
                        model.KurumSlug = Convert.ToString(slugCmd.ExecuteScalar());
                    }
                }
                model.VitrinModuluHazir = KurumVitrinAciklamaKolonuVarMi(conn) && KurumVitrinGaleriJsonKolonuVarMi(conn);
                if (!model.VitrinModuluHazir) return View(model);

                var sel = "SELECT ku.VitrinAciklama, ku.VitrinGaleriJson FROM dbo.Kurum ku WHERE ku.Id=@id";
                using (var cmd = new SqlCommand(sel, conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return HttpNotFound();
                        model.VitrinAciklama = r.IsDBNull(0) ? "" : r.GetString(0);
                        var j = r.IsDBNull(1) ? null : r.GetString(1);
                        model.GaleriUrls = ParseKurumVitrinGaleriJsonYerel(j);
                    }
                }
            }
            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumVitrin(string vitrinAciklama, string[] korunanGorsel,
            HttpPostedFileBase vitrinYeni1, HttpPostedFileBase vitrinYeni2, HttpPostedFileBase vitrinYeni3,
            HttpPostedFileBase vitrinYeni4, HttpPostedFileBase vitrinYeni5, HttpPostedFileBase vitrinYeni6)
        {
            var kurumId = (int)Session["KurumId"];
            vitrinAciklama = vitrinAciklama ?? "";
            if (vitrinAciklama.Length > KurumVitrinAciklamaMaxLen)
            {
                TempData["KurumVitrinMesaj"] = "Vitrin aciklamasi en fazla " + KurumVitrinAciklamaMaxLen + " karakter olabilir.";
                return RedirectToAction("KurumVitrin");
            }

            var yeniDosyalar = new[] { vitrinYeni1, vitrinYeni2, vitrinYeni3, vitrinYeni4, vitrinYeni5, vitrinYeni6 };
            for (var i = 0; i < yeniDosyalar.Length; i++)
            {
                var h = GorselDogrulamaHatasi(yeniDosyalar[i], "Yeni gorsel " + (i + 1));
                if (h != null)
                {
                    TempData["KurumVitrinMesaj"] = h;
                    return RedirectToAction("KurumVitrin");
                }
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumVitrinAciklamaKolonuVarMi(conn) || !KurumVitrinGaleriJsonKolonuVarMi(conn))
                {
                    TempData["KurumVitrinMesaj"] = "Vitrin modülü için App_Data/012_Kurum_Vitrin_Sayfa.sql betiğini çalıştırin.";
                    return RedirectToAction("KurumVitrin");
                }

                var list = new List<string>();
                if (korunanGorsel != null)
                {
                    foreach (var u in korunanGorsel)
                    {
                        if (!GuvenliKurumVitrinGorselUrlMi(u)) continue;
                        if (list.Count >= KurumVitrinGaleriMaxAdet) break;
                        list.Add(u.Trim());
                    }
                }

                foreach (var f in yeniDosyalar)
                {
                    if (f == null || f.ContentLength <= 0) continue;
                    if (list.Count >= KurumVitrinGaleriMaxAdet) break;
                    var yol = DosyaKaydet(f, "kurum-vitrin");
                    if (yol == null)
                    {
                        TempData["KurumVitrinMesaj"] = "Bir görsel yuklenemedi; dosya turu ve boyutunu kontrol edin.";
                        return RedirectToAction("KurumVitrin");
                    }
                    list.Add(yol);
                }

                var json = JsonConvert.SerializeObject(list);
                using (var cmd = new SqlCommand(
                    @"UPDATE dbo.Kurum SET VitrinAciklama=@a, VitrinGaleriJson=@g, GuncellemeTarihi=GETUTCDATE() WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    cmd.Parameters.AddWithValue("@a", string.IsNullOrWhiteSpace(vitrinAciklama) ? (object)DBNull.Value : vitrinAciklama.Trim());
                    cmd.Parameters.AddWithValue("@g", list.Count == 0 ? (object)DBNull.Value : json);
                    if (cmd.ExecuteNonQuery() == 0) return HttpNotFound();
                }
            }

            TempData["KurumVitrinMesaj"] = "Kurum sayfanız güncellendi. Aşağıdaki önizleme linkinden kontrol edebilirsiniz.";
            return RedirectToAction("KurumVitrin");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumBuyume()
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumBuyumeViewModel();
            ViewBag.Title = "Büyüme merkezi";
            ViewBag.KurumPageTitle = "Büyüme merkezi";
            ViewBag.KurumPageDescription = "Premium ılan, müzayede, ana sayfa slider ve kurum vitrinini tek ekrandan özetleyin; detay için ilgili modüllere gidin.";
            ViewBag.KurumPageKicker = "Paketler ve reklamlar";

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                PopulateKurumBuyumeHub(conn, kurumId, model);
            }

            return View(model);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumBakiye()
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumBakiyeViewModel { MinBakiyeLimit = KurumBakiyeHelper.MinBakiyeLimit };
            ViewBag.KurumPageTitle = "Kurum bakiyesi";
            ViewBag.KurumPageDescription = "Satis gelirleri, reklam harcamalari, yukleme ve cekim islemlerinizi yonetin.";
            ViewBag.KurumPageKicker = "Cuzdan";

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.BakiyeTablosuHazir = KurumBakiyeHelper.TabloVarMi(conn);
                if (model.BakiyeTablosuHazir)
                {
                    KurumBakiyeHelper.SerbestBekleyenleriIsle(conn, kurumId, Session["UserId"] as int?);
                    model.Bakiye = KurumBakiyeHelper.GetBakiye(conn, kurumId);
                    model.BekleyenBakiye = KurumBakiyeHelper.GetBekleyenBakiye(conn, kurumId);
                    model.Hareketler = KurumBakiyeHelper.GetHareketler(conn, kurumId, 40);
                    if (KurumBakiyeHelper.BekleyenTabloVarMi(conn))
                        model.BekleyenKayitlar = KurumBakiyeHelper.GetBekleyenKayitlar(conn, kurumId, 25);
                }
            }

            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBekleyenIadeTalep(int bekleyenId, string aciklama)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string mesaj;
                if (!KurumBakiyeHelper.IadeTalebiOlustur(conn, kurumId, bekleyenId, aciklama, out mesaj))
                    TempData["KurumBakiyeMesaj"] = mesaj;
                else
                    TempData["KurumBakiyeMesaj"] = "Iade talebiniz personele iletildi.";
            }
            return RedirectToAction("KurumBakiye");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanReklamUzat(int ilanId, int reklamId, int ekGun)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ilan = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == ilanId);
                if (ilan == null) return HttpNotFound();
                var ilanGun = IlanYayinEkstraHelper.IlanFiyatlandirmaGunSayisi(ilan.IlanBaslangicTarihi, ilan.IlanBitisTarihi);
                IlanReklamOzellikHelper.UzatGun(conn, null, reklamId, ekGun, ilanGun);
            }
            TempData["KurumKursMesaj"] = "Reklam süresi uzatıldı. Ek ücret günlük kesinti veya sonraki ödemede tahsil edilir.";
            return RedirectToAction("KurumIlanDuzenle", new { id = ilanId });
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanReklamErkenSon(int ilanId, int reklamId)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = Session["UserId"] as int?;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ilan = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == ilanId);
                if (ilan == null) return HttpNotFound();
                var r = IlanReklamOzellikHelper.GetForIlan(conn, ilanId).FirstOrDefault(x => x.Id == reklamId);
                if (r == null) return HttpNotFound();
                var iade = IlanReklamOzellikHelper.IadeTutariHesapla(r) ?? 0m;
                SqlTransaction tran = null;
                try
                {
                    tran = conn.BeginTransaction();
                    IlanReklamOzellikHelper.ErkenSonlandir(conn, tran, reklamId);
                    if (iade > 0m)
                        KurumBakiyeHelper.ReklamIadeUygula(conn, tran, kurumId, iade, reklamId, kullaniciId,
                            "Erken sonlandirma iadesi " + r.OzellikKodu + " ilan #" + ilanId);
                    tran.Commit();
                }
                catch
                {
                    if (tran != null) try { tran.Rollback(); } catch { }
                    throw;
                }
            }
            TempData["KurumKursMesaj"] = "Reklam erken sonlandırıldı; kalan tutar bakiyeye yansıtıldı.";
            return RedirectToAction("KurumIlanDuzenle", new { id = ilanId });
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBakiyeYukle(decimal tutar)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = Session["UserId"] as int?;
            if (tutar < 10m || tutar > 100000m)
            {
                TempData["KurumBakiyeMesaj"] = "Yukleme tutari 10 TL ile 100.000 TL arasinda olmalidir.";
                return RedirectToAction("KurumBakiye");
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBakiyeHelper.TabloVarMi(conn))
                {
                    TempData["KurumBakiyeMesaj"] = "Bakiye modulu aktif degil.";
                    return RedirectToAction("KurumBakiye");
                }

                var sonuc = KurumBakiyeHelper.UygulaHareket(conn, null, kurumId, tutar,
                    KurumBakiyeHareketTipi.BakiyeYukleme, "Yukleme", null,
                    "Simule bakiye yukleme", kullaniciId);
                TempData["KurumBakiyeMesaj"] = sonuc.Basarili
                    ? "Bakiye yuklendi. Yeni bakiye: " + sonuc.YeniBakiye.ToString("0.##") + " TL"
                    : (sonuc.Mesaj ?? "Yukleme basarisiz.");
            }

            return RedirectToAction("KurumBakiye");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumBakiyeCek(decimal tutar)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = Session["UserId"] as int?;
            if (tutar <= 0m)
            {
                TempData["KurumBakiyeMesaj"] = "Gecerli bir cekim tutari girin.";
                return RedirectToAction("KurumBakiye");
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumBakiyeHelper.TabloVarMi(conn))
                {
                    TempData["KurumBakiyeMesaj"] = "Bakiye modulu aktif degil.";
                    return RedirectToAction("KurumBakiye");
                }

                var mevcut = KurumBakiyeHelper.GetBakiye(conn, kurumId);
                if (tutar > mevcut)
                {
                    TempData["KurumBakiyeMesaj"] = "Cekim tutari mevcut bakiyeden fazla olamaz.";
                    return RedirectToAction("KurumBakiye");
                }

                var sonuc = KurumBakiyeHelper.UygulaHareket(conn, null, kurumId, -tutar,
                    KurumBakiyeHareketTipi.BakiyeCekim, "Cekim", null,
                    "Kurum bakiye cekim talebi", kullaniciId);
                TempData["KurumBakiyeMesaj"] = sonuc.Basarili
                    ? "Cekim kaydedildi. Yeni bakiye: " + sonuc.YeniBakiye.ToString("0.##") + " TL"
                    : (sonuc.Mesaj ?? "Cekim basarisiz.");
            }

            return RedirectToAction("KurumBakiye");
        }

        #region Kurum kupon yonetimi

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKuponlar()
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Kuponlarim";
            ViewBag.KurumPageDescription = "Ilanlariniz icin indirim kuponlari olusturup yonetin.";
            ViewBag.KurumPageKicker = "Kuponlar";
            var list = new List<KuponOzet>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                ViewBag.TabloHazir = KuponHelper.TabloVarMi(conn);
                if ((bool)ViewBag.TabloHazir)
                    list = KuponHelper.ListKuponlar(conn, kurumId);
            }
            return View(list);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKuponEkle()
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Yeni kupon";
            ViewBag.KurumPageDescription = "Kupon tanimi, indirim, tarih ve kapsam ayarlari.";
            ViewBag.KurumPageKicker = "Kuponlar";
            var m = BuildKurumKuponFormViewModel(null, kurumId);
            return View("KurumKuponForm", m);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKuponEkle(KurumKuponFormViewModel model)
        {
            var kurumId = (int)Session["KurumId"];
            var userId = Session["UserId"] as int?;
            ViewBag.KurumPageTitle = "Yeni kupon";
            ViewBag.KurumPageKicker = "Kuponlar";
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KuponHelper.TabloVarMi(conn))
                {
                    TempData["KurumKuponMesaj"] = "Kupon modulu aktif degil.";
                    return RedirectToAction("KurumKuponlar");
                }
                ApplyKurumKuponHedefler(model, conn, kurumId);
                if (!ValidateKurumKuponForm(model, conn, kurumId, out var hata))
                {
                    BuildKurumKuponFormLists(model, conn, kurumId);
                    TempData["KurumKuponMesaj"] = hata;
                    return View("KurumKuponForm", model);
                }
                var kod = string.IsNullOrWhiteSpace(model.Kod)
                    ? KuponHelper.GenerateUniqueKod(conn)
                    : KuponHelper.NormalizeKod(model.Kod);
                if (KuponHelper.GetByKod(conn, kod) != null)
                {
                    ModelState.AddModelError("Kod", "Bu kod zaten kullaniliyor.");
                    BuildKurumKuponFormLists(model, conn, kurumId);
                    return View("KurumKuponForm", model);
                }
                var k = new KuponOzet
                {
                    Kod = kod,
                    Ad = (model.Ad ?? "").Trim(),
                    Aciklama = model.Aciklama,
                    IndirimTipi = model.IndirimTipi,
                    IndirimDeger = model.IndirimDeger,
                    MaxIndirimTavanTry = model.MaxIndirimTavanTry,
                    MinSepetTutarTry = model.MinSepetTutarTry,
                    Finansman = KuponFinansman.Kurum,
                    OlusturanKurumId = kurumId,
                    BaslangicUtc = model.BaslangicUtc,
                    BitisUtc = model.BitisUtc,
                    ToplamKullanimLimit = model.ToplamKullanimLimit,
                    KullaniciBasiLimit = model.KullaniciBasiLimit,
                    KullaniciAktifEdebilir = model.KullaniciAktifEdebilir,
                    Gizli = model.Gizli,
                    BannerMetin = model.BannerMetin,
                    Aktif = model.Aktif
                };
                var newId = KuponHelper.InsertKupon(conn, null, k, userId);
                KuponHelper.SetHedefler(conn, null, newId, model.Hedefler);
                TempData["KurumKuponMesaj"] = "Kupon olusturuldu: " + kod;
                return RedirectToAction("KurumKuponDetay", new { id = newId });
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKuponDuzenle(int id)
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Kupon duzenle";
            ViewBag.KurumPageKicker = "Kuponlar";
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = KuponHelper.GetById(conn, id);
                if (k == null || k.OlusturanKurumId != kurumId) return HttpNotFound();
                var m = BuildKurumKuponFormViewModel(k, kurumId);
                return View("KurumKuponForm", m);
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKuponDuzenle(KurumKuponFormViewModel model)
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Kupon duzenle";
            ViewBag.KurumPageKicker = "Kuponlar";
            if (!model.Id.HasValue) return HttpNotFound();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var mevcut = KuponHelper.GetById(conn, model.Id.Value);
                if (mevcut == null || mevcut.OlusturanKurumId != kurumId) return HttpNotFound();
                ApplyKurumKuponHedefler(model, conn, kurumId);
                if (!ValidateKurumKuponForm(model, conn, kurumId, out var hata))
                {
                    BuildKurumKuponFormLists(model, conn, kurumId);
                    TempData["KurumKuponMesaj"] = hata;
                    return View("KurumKuponForm", model);
                }
                var kod = string.IsNullOrWhiteSpace(model.Kod) ? mevcut.Kod : KuponHelper.NormalizeKod(model.Kod);
                var dupe = KuponHelper.GetByKod(conn, kod);
                if (dupe != null && dupe.Id != model.Id.Value)
                {
                    ModelState.AddModelError("Kod", "Bu kod baska bir kuponda kullaniliyor.");
                    BuildKurumKuponFormLists(model, conn, kurumId);
                    return View("KurumKuponForm", model);
                }
                var k = new KuponOzet
                {
                    Id = model.Id.Value,
                    Kod = kod,
                    Ad = (model.Ad ?? "").Trim(),
                    Aciklama = model.Aciklama,
                    IndirimTipi = model.IndirimTipi,
                    IndirimDeger = model.IndirimDeger,
                    MaxIndirimTavanTry = model.MaxIndirimTavanTry,
                    MinSepetTutarTry = model.MinSepetTutarTry,
                    Finansman = KuponFinansman.Kurum,
                    OlusturanKurumId = kurumId,
                    BaslangicUtc = model.BaslangicUtc,
                    BitisUtc = model.BitisUtc,
                    ToplamKullanimLimit = model.ToplamKullanimLimit,
                    KullaniciBasiLimit = model.KullaniciBasiLimit,
                    KullaniciAktifEdebilir = model.KullaniciAktifEdebilir,
                    Gizli = model.Gizli,
                    BannerMetin = model.BannerMetin,
                    Aktif = model.Aktif
                };
                KuponHelper.UpdateKupon(conn, null, k);
                KuponHelper.SetHedefler(conn, null, model.Id.Value, model.Hedefler);
                TempData["KurumKuponMesaj"] = "Kupon guncellendi.";
                return RedirectToAction("KurumKuponDetay", new { id = model.Id.Value });
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKuponSil(int id)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = KuponHelper.GetById(conn, id);
                if (k == null || k.OlusturanKurumId != kurumId) return HttpNotFound();
                KuponHelper.SoftDelete(conn, id);
            }
            TempData["KurumKuponMesaj"] = "Kupon silindi.";
            return RedirectToAction("KurumKuponlar");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKuponDetay(int id)
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Kupon detayi";
            ViewBag.KurumPageKicker = "Kuponlar";
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var k = KuponHelper.GetById(conn, id);
                if (k == null || k.OlusturanKurumId != kurumId) return HttpNotFound();
                var vm = new KurumKuponDetayViewModel
                {
                    Kupon = k,
                    Kullanimlar = KuponHelper.GetKullanimGecmisi(conn, id),
                    HedefAdlari = LoadKurumKuponHedefAdlari(conn, k.Hedefler, kurumId)
                };
                return View(vm);
            }
        }

        private KurumKuponFormViewModel BuildKurumKuponFormViewModel(KuponOzet k, int kurumId)
        {
            var m = k != null ? new KurumKuponFormViewModel
            {
                Id = k.Id,
                Kod = k.Kod,
                Ad = k.Ad,
                Aciklama = k.Aciklama,
                IndirimTipi = k.IndirimTipi,
                IndirimDeger = k.IndirimDeger,
                MaxIndirimTavanTry = k.MaxIndirimTavanTry,
                MinSepetTutarTry = k.MinSepetTutarTry,
                BaslangicUtc = k.BaslangicUtc,
                BitisUtc = k.BitisUtc,
                ToplamKullanimLimit = k.ToplamKullanimLimit,
                KullaniciBasiLimit = k.KullaniciBasiLimit ?? 1,
                KullaniciAktifEdebilir = k.KullaniciAktifEdebilir,
                Gizli = k.Gizli,
                BannerMetin = k.BannerMetin,
                Aktif = k.Aktif,
                TumKurumKapsami = k.Hedefler.Any(x => x.HedefTip == KuponHedefTipi.Kurum && x.HedefId == kurumId),
                SeciliIlanIds = k.Hedefler.Where(x => x.HedefTip == KuponHedefTipi.Ilan).Select(x => x.HedefId).ToList(),
                SeciliKategoriIds = k.Hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kategori).Select(x => x.HedefId).ToList()
            } : new KurumKuponFormViewModel
            {
                IndirimTipi = KuponIndirimTipi.Yuzde,
                KullaniciBasiLimit = 1,
                Aktif = true
            };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                BuildKurumKuponFormLists(m, conn, kurumId);
            }
            return m;
        }

        private void BuildKurumKuponFormLists(KurumKuponFormViewModel m, SqlConnection conn, int kurumId)
        {
            m.KurumIlanlari = new List<KuponSelectItem>();
            using (var cmd = new SqlCommand(@"
SELECT TOP 500 Id, Baslik FROM dbo.Ilan WHERE KurumId=@k AND ISNULL(SilindiMi,0)=0 ORDER BY Id DESC", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        m.KurumIlanlari.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
                }
            }
            m.KurumKategorileri = new List<KuponSelectItem>();
            using (var checkCmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'UrunKategori'", conn))
            {
                var coklu = checkCmd.ExecuteScalar() != null;
                var sql = coklu
                    ? @"SELECT DISTINCT k.Id, k.Ad
                        FROM dbo.Ilan i
                        INNER JOIN dbo.UrunKategori uk ON uk.UrunId = i.UrunId
                        INNER JOIN dbo.Kategori k ON k.Id = uk.KategoriId
                        WHERE i.KurumId = @k AND ISNULL(i.SilindiMi,0)=0
                        ORDER BY k.Ad"
                    : @"SELECT DISTINCT k.Id, k.Ad
                        FROM dbo.Ilan i
                        INNER JOIN dbo.Urun u ON u.Id = i.UrunId
                        INNER JOIN dbo.Kategori k ON k.Id = u.KategoriId
                        WHERE i.KurumId = @k AND ISNULL(i.SilindiMi,0)=0
                        ORDER BY k.Ad";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@k", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                            m.KurumKategorileri.Add(new KuponSelectItem { Id = r.GetInt32(0), Ad = r.GetString(1) });
                    }
                }
            }
        }

        private void ApplyKurumKuponHedefler(KurumKuponFormViewModel m, SqlConnection conn, int kurumId)
        {
            m.SeciliIlanIds = ParseIntList(Request.Form.GetValues("SeciliIlanIds"));
            m.SeciliKategoriIds = ParseIntList(Request.Form.GetValues("SeciliKategoriIds"));
            // Kurum sadece kendi ilanlarini/kategorilerini hedefleyebilir; baska kurumdan id eklenirse atilir
            m.SeciliIlanIds = FilterKurumIlanIds(conn, m.SeciliIlanIds, kurumId);

            // Bool degerleri manuel oku - DefaultModelBinder hidden+checkbox patterninde
            // bazi durumlarda her zaman ilk degeri (false) aliyor.
            m.TumKurumKapsami = FormBoolValue("TumKurumKapsami", false);
            m.KullaniciAktifEdebilir = FormBoolValue("KullaniciAktifEdebilir", false);
            m.Gizli = FormBoolValue("Gizli", false);
            m.Aktif = FormBoolValue("Aktif", true);

            m.Hedefler = new List<KuponHedefSatir>();
            if (m.TumKurumKapsami)
            {
                m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Kurum, HedefId = kurumId });
            }
            foreach (var id in m.SeciliIlanIds) m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Ilan, HedefId = id });
            foreach (var id in m.SeciliKategoriIds) m.Hedefler.Add(new KuponHedefSatir { HedefTip = KuponHedefTipi.Kategori, HedefId = id });
        }

        private bool FormBoolValue(string alanAdi, bool varsayilan)
        {
            var v = Request != null && Request.Form != null ? Request.Form.GetValues(alanAdi) : null;
            if (v == null || v.Length == 0) return varsayilan;
            return v.Any(x => string.Equals(x, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(x, "on", StringComparison.OrdinalIgnoreCase));
        }

        private static List<int> FilterKurumIlanIds(SqlConnection conn, List<int> ids, int kurumId)
        {
            var result = new List<int>();
            if (ids == null || ids.Count == 0) return result;
            using (var cmd = new SqlCommand(
                "SELECT Id FROM dbo.Ilan WHERE KurumId=@k AND ISNULL(SilindiMi,0)=0 AND Id IN (" + string.Join(",", ids) + ")", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) result.Add(r.GetInt32(0));
                }
            }
            return result;
        }

        private static List<int> ParseIntList(string[] values)
        {
            var list = new List<int>();
            if (values == null) return list;
            foreach (var v in values)
            {
                foreach (var p in (v ?? "").Split(','))
                {
                    int id;
                    if (int.TryParse(p, out id) && id > 0 && !list.Contains(id)) list.Add(id);
                }
            }
            return list;
        }

        private bool ValidateKurumKuponForm(KurumKuponFormViewModel m, SqlConnection conn, int kurumId, out string hata)
        {
            hata = null;
            if (m == null || string.IsNullOrWhiteSpace(m.Ad)) { hata = "Ad zorunludur."; return false; }
            if (m.IndirimDeger <= 0m) { hata = "Indirim pozitif olmalidir."; return false; }
            if (m.IndirimTipi == KuponIndirimTipi.Yuzde && m.IndirimDeger > 100m) { hata = "Yuzde indirim 100'u asamaz."; return false; }
            if (m.BaslangicUtc.HasValue && m.BitisUtc.HasValue && m.BaslangicUtc.Value > m.BitisUtc.Value) { hata = "Baslangic bitisten sonra olamaz."; return false; }
            return true;
        }

        private static Dictionary<string, string> LoadKurumKuponHedefAdlari(SqlConnection conn, List<KuponHedefSatir> hedefler, int kurumId)
        {
            var dict = new Dictionary<string, string>();
            if (hedefler == null || hedefler.Count == 0) return dict;
            var ilanIds = hedefler.Where(x => x.HedefTip == KuponHedefTipi.Ilan).Select(x => x.HedefId).ToList();
            var katIds = hedefler.Where(x => x.HedefTip == KuponHedefTipi.Kategori).Select(x => x.HedefId).ToList();
            if (ilanIds.Count > 0)
            {
                using (var cmd = new SqlCommand("SELECT Id, Baslik FROM dbo.Ilan WHERE Id IN (" + string.Join(",", ilanIds) + ")", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) dict["I:" + r.GetInt32(0)] = r.GetString(1);
            }
            if (katIds.Count > 0)
            {
                using (var cmd = new SqlCommand("SELECT Id, Ad FROM dbo.Kategori WHERE Id IN (" + string.Join(",", katIds) + ")", conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) dict["K:" + r.GetInt32(0)] = r.GetString(1);
            }
            dict["U:" + kurumId] = "Tum kurum ilanlari";
            return dict;
        }

        #endregion

        #region Kurum iletisim mesajlari

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIletisimMesajlari()
        {
            var kurumId = (int)Session["KurumId"];
            ViewBag.KurumPageTitle = "Iletisim mesajlari";
            ViewBag.KurumPageDescription = "Kurum sayfanizdaki iletisim formundan gonderilen mesajlar.";
            ViewBag.KurumPageKicker = "Iletisim";
            var vm = new KurumIletisimMesajViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                vm.TabloHazir = KurumProfilDetayHelper.IletisimMesajTablosuVarMi(conn);
                if (vm.TabloHazir)
                {
                    vm.Mesajlar = KurumProfilDetayHelper.GetIletisimMesajlari(conn, kurumId, 200);
                }
            }
            return View(vm);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIletisimMesajOkundu(int mesajId)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                KurumProfilDetayHelper.OkunduIsaretle(conn, mesajId, kurumId);
            }
            return RedirectToAction("KurumIletisimMesajlari");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIletisimMesajlariTopluOkundu()
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                KurumProfilDetayHelper.OkunmamisToplu(conn, kurumId);
            }
            return RedirectToAction("KurumIletisimMesajlari");
        }

        #endregion

        private void PopulateKurumBuyumeHub(SqlConnection conn, int kurumId, KurumBuyumeViewModel m)
        {
            m.UrunIlanV2Hazir = UrunIlanV2TablolariVarMi(conn);
            m.SliderGunlukFiyat = SliderHeroGunlukUcretTry;
            m.SliderMinGun = SliderHeroMinGun;
            m.SliderMaxGun = SliderHeroMaxGun;
            m.KurumVitrinSayfasiHazir = KurumVitrinAciklamaKolonuVarMi(conn) && KurumVitrinGaleriJsonKolonuVarMi(conn);
            m.VitrinKampanyaTablosuHazir = VitrinKampanyaHelper.TabloVarMi(conn);
            m.IlanMarketplaceKolonuHazir = MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn);

            if (!m.UrunIlanV2Hazir)
                return;

            var silF = IlanSilindiMiKolonuVarMi(conn);
            var tasF = IlanTaslakMiKolonuVarMi(conn);
            var wh = new System.Text.StringBuilder("WHERE i.KurumId=@kid");
            if (silF) wh.Append(" AND ISNULL(i.SilindiMi,0)=0");
            if (tasF) wh.Append(" AND ISNULL(i.TaslakMi,0)=0");

            if (m.IlanMarketplaceKolonuHazir)
            {
                using (var cmd = new SqlCommand(
                    "SELECT COUNT(1), ISNULL(SUM(CASE WHEN ISNULL(i.MarketplaceCheckoutIzni,1)=1 THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN ISNULL(i.MarketplaceCheckoutIzni,1)=0 THEN 1 ELSE 0 END),0) FROM dbo.Ilan i " + wh, conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            m.ToplamYayinIlan = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
                            m.PremiumMarketplaceIlan = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                            m.BilgilendirmeIlan = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
                        }
                    }
                }
            }
            else
            {
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Ilan i " + wh, conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    var o = cmd.ExecuteScalar();
                    m.ToplamYayinIlan = o == null || o is DBNull ? 0 : Convert.ToInt32(o);
                    m.PremiumMarketplaceIlan = m.ToplamYayinIlan;
                    m.BilgilendirmeIlan = 0;
                }
            }

            using (var cmd = new SqlCommand(
                "SELECT COUNT(1) FROM dbo.Ilan i " + wh + " AND i.SatisTipi=@sat AND ISNULL(i.Aktif,1)=1", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                cmd.Parameters.AddWithValue("@sat", AuctionHelper.SatisTipiAcikArtirma);
                var o = cmd.ExecuteScalar();
                m.MuzayedeIlanSayisi = o == null || o is DBNull ? 0 : Convert.ToInt32(o);
            }

            if (AuctionRepository.AcikArtirmaTablolariHazir(conn))
            {
                m.AcikArtirmaSistemiHazir = true;
                using (var cmd = new SqlCommand(@"
SELECT COUNT(1) FROM dbo.AcikArtirma a
INNER JOIN dbo.Kurs k ON k.Id = a.KursId AND k.KurumId = @kid
WHERE a.Aktif = 1 AND a.Durum IN (1, 2)", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    var o = cmd.ExecuteScalar();
                    m.AktifMuzayedeKaydi = o == null || o is DBNull ? 0 : Convert.ToInt32(o);
                }
            }

            if (m.VitrinKampanyaTablosuHazir)
            {
                using (var cmd = new SqlCommand(@"
SELECT
  ISNULL(SUM(CASE WHEN v.Durum = @bekleme THEN 1 ELSE 0 END), 0),
  ISNULL(SUM(CASE WHEN v.Durum = @yayin AND v.OdendiMi = 1 AND v.BaslangicUtc <= SYSUTCDATETIME() AND v.BitisUtc > SYSUTCDATETIME() THEN 1 ELSE 0 END), 0),
  ISNULL(SUM(CASE WHEN v.Durum = @red THEN 1 ELSE 0 END), 0)
FROM dbo.KursVitrinKampanya v
INNER JOIN dbo.Kurs k ON k.Id = v.KursId AND k.KurumId = @kid
WHERE v.Alan = @alan", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                    cmd.Parameters.AddWithValue("@bekleme", VitrinKampanyaDurumlari.Beklemede);
                    cmd.Parameters.AddWithValue("@yayin", VitrinKampanyaDurumlari.Yayinda);
                    cmd.Parameters.AddWithValue("@red", VitrinKampanyaDurumlari.Reddedildi);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            m.SliderBekleyenTalep = Convert.ToInt32(r.GetValue(0));
                            m.SliderYayindaSlot = Convert.ToInt32(r.GetValue(1));
                            m.SliderReddedilenTalep = Convert.ToInt32(r.GetValue(2));
                        }
                    }
                }
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumSliderReklamlarim()
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumSliderReklamListeViewModel();
            ViewBag.Title = "Ana sayfa slider";
            ViewBag.KurumPageTitle = "Ana sayfa slider reklami";
            ViewBag.KurumPageDescription = "Ön ödeme ile ana sayfa hero sliderinde yer almak için talepte bulunun; onay sonrasi slider için özel görüntü kullanilir.";
            ViewBag.KurumPageKicker = "Vitrin paketi";

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                if (!model.TabloHazir)
                    return View(model);

                var sliderKol = VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                var selSlider = sliderKol ? "v.SliderGorselUrl" : "CAST(NULL AS NVARCHAR(500))";
                using (var cmd = new SqlCommand($@"
SELECT v.Id, v.KursId, k.Ad, v.BaslangicUtc, v.BitisUtc, ISNULL(v.Tutar,0), v.Durum, v.OdendiMi, {selSlider}
FROM dbo.KursVitrinKampanya v
INNER JOIN dbo.Kurs k ON k.Id = v.KursId AND k.KurumId = @kurumId
WHERE v.Alan = @alan
ORDER BY v.Id DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Satirlar.Add(new KurumSliderReklamListeSatirModel
                            {
                                Id = r.GetInt32(0),
                                KursId = r.GetInt32(1),
                                KursBaslik = r.GetString(2),
                                BaslangicUtc = r.GetDateTime(3),
                                BitisUtc = r.GetDateTime(4),
                                Tutar = r.GetDecimal(5),
                                Durum = r.GetByte(6),
                                OdendiMi = !r.IsDBNull(7) && r.GetBoolean(7),
                                SliderGorselUrl = r.IsDBNull(8) ? null : r.GetString(8)
                            });
                        }
                    }
                }
            }

            return View(model);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumSliderReklamEkle()
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumSliderReklamTalebiViewModel
            {
                GunlukUcret = SliderHeroGunlukUcretTry,
                MinGun = SliderHeroMinGun,
                MaxGun = SliderHeroMaxGun
            };
            ViewBag.Title = "Slider talebi";
            ViewBag.KurumPageTitle = "Ana sayfa slider talebi";
            ViewBag.KurumPageDescription = SliderHeroMinGun + "-" + SliderHeroMaxGun + " gun arasi dönem seçin; talep onaylandıktan sonra ödeme hesabıyla tamamlanır.";
            ViewBag.KurumPageKicker = "Vitrin paketi";

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                model.SliderKolonHazir = model.TabloHazir && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                model.Kurslar = KurumSliderYayinKursSecenekleri(conn, kurumId);
            }

            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumSliderReklamEkle(int kursId, string baslangicTarihi, string bitisTarihi, HttpPostedFileBase sliderGorsel, string baslik = null, byte hedefTip = 1, string hedefKodlar = null)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = (int)Session["UserId"];
            var vm = new KurumSliderReklamTalebiViewModel
            {
                GunlukUcret = SliderHeroGunlukUcretTry,
                MinGun = SliderHeroMinGun,
                MaxGun = SliderHeroMaxGun
            };
            ViewBag.Title = "Slider talebi";
            ViewBag.KurumPageTitle = "Ana sayfa slider talebi";
            ViewBag.KurumPageDescription = SliderHeroMinGun + "-" + SliderHeroMaxGun + " gun arasi dönem seçin; talep onaylandıktan sonra ödeme hesabıyla tamamlanır.";
            ViewBag.KurumPageKicker = "Vitrin paketi";

            var gorselHata = GorselDogrulamaHatasi(sliderGorsel, "Slider goruntu dosyasi", true);
            if (gorselHata != null)
            {
                TempData["KurumSliderMesaj"] = gorselHata;
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    vm.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                    vm.SliderKolonHazir = vm.TabloHazir && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                    vm.Kurslar = KurumSliderYayinKursSecenekleri(conn, kurumId);
                }
                return View(vm);
            }

            var basGun = ParseDateOnlyUtc(baslangicTarihi);
            var bitGun = ParseDateOnlyUtc(bitisTarihi);
            if (!basGun.HasValue || !bitGun.HasValue)
            {
                TempData["KurumSliderMesaj"] = "Başlangic ve bitis tarihlerini kontrol edin.";
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    vm.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                    vm.SliderKolonHazir = vm.TabloHazir && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                    vm.Kurslar = KurumSliderYayinKursSecenekleri(conn, kurumId);
                }
                return View(vm);
            }

            var bitHaric = bitGun.Value.AddDays(1);
            if (!SliderHeroDonemUygunMu(basGun.Value, bitHaric, out var gunSayisi, out var tarihHata))
            {
                TempData["KurumSliderMesaj"] = tarihHata;
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    vm.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                    vm.SliderKolonHazir = vm.TabloHazir && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                    vm.Kurslar = KurumSliderYayinKursSecenekleri(conn, kurumId);
                }
                return View(vm);
            }

            var tutar = gunSayisi * SliderHeroGunlukUcretTry;
            string sliderYol = null;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                vm.TabloHazir = VitrinKampanyaHelper.TabloVarMi(conn);
                vm.SliderKolonHazir = vm.TabloHazir && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn);
                vm.Kurslar = KurumSliderYayinKursSecenekleri(conn, kurumId);

                if (!vm.TabloHazir)
                {
                    TempData["KurumSliderMesaj"] = "Vitrin kampanya tablosu bulunamadı. App_Data/029_KursVitrinKampanya.sql dosyasini çalıştırin.";
                    return View(vm);
                }
                if (!vm.SliderKolonHazir)
                {
                    TempData["KurumSliderMesaj"] = "Slider görüntü kolonu için App_Data/030_KursVitrinKampanya_SliderGörsel.sql betiğini çalıştırin.";
                    return View(vm);
                }
                if (!UrunIlanV2TablolariVarMi(conn))
                {
                    TempData["KurumSliderMesaj"] = "İlan modeli hazir degil.";
                    return View(vm);
                }

                if (KurumSliderKursIdDogruMu(conn, kurumId, kursId) == null)
                {
                    TempData["KurumSliderMesaj"] = "Secilen kurs bu kuruma ait yayında bir ilanla eslesmiyor.";
                    return View(vm);
                }

                if (SliderHeroDonemCakisiyorMu(conn, kursId, basGun.Value, bitHaric, VitrinKampanyaAlanlari.HomeHeroSlider))
                {
                    TempData["KurumSliderMesaj"] = "Bu kurs için ayni döneme denk gelen baska bir slider talebi veya yayın var.";
                    return View(vm);
                }

                sliderYol = DosyaKaydet(sliderGorsel, "slider-vitrin");
                if (string.IsNullOrEmpty(sliderYol))
                {
                    TempData["KurumSliderMesaj"] = "Slider görüntü dosyasi kaydedilemedi.";
                    return View(vm);
                }

                try
                {
                    var yeniHazir = VitrinKampanyaHelper.YeniKolonlarHazirMi(conn);
                    string hedefKodlarJson = null;
                    if (yeniHazir && hedefTip != VitrinKampanyaHedefTip.TumTurkiye && !string.IsNullOrWhiteSpace(hedefKodlar))
                    {
                        var liste = new List<string>();
                        foreach (var p in hedefKodlar.Split(',', ';', '\n'))
                        {
                            var t = p.Trim();
                            if (!string.IsNullOrEmpty(t) && !liste.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                                liste.Add(t);
                        }
                        hedefKodlarJson = VitrinKampanyaHelper.SerializeHedefKodlar(liste);
                    }
                    var insertSql = yeniHazir
                        ? @"INSERT INTO dbo.KursVitrinKampanya
                            (KursId, Alan, BaslangicUtc, BitisUtc, OdendiMi, Tutar, Durum, OlusturanKullaniciId,
                             SliderGorselUrl, Baslik, HedefTip, HedefKodlarJson, OlusturanRol)
                            VALUES (@kursId, @alan, @bas, @bit, 0, @tutar, @durum, @uid, @slider,
                                    @baslik, @hedefTip, @hedefKodlar, @rol)"
                        : @"INSERT INTO dbo.KursVitrinKampanya (KursId, Alan, BaslangicUtc, BitisUtc, OdendiMi, Tutar, Durum, OlusturanKullaniciId, SliderGorselUrl)
                            VALUES (@kursId, @alan, @bas, @bit, 0, @tutar, @durum, @uid, @slider)";
                    using (var cmd = new SqlCommand(insertSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@kursId", kursId);
                        cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                        cmd.Parameters.AddWithValue("@bas", basGun.Value);
                        cmd.Parameters.AddWithValue("@bit", bitHaric);
                        cmd.Parameters.AddWithValue("@tutar", tutar);
                        cmd.Parameters.AddWithValue("@durum", VitrinKampanyaDurumlari.Beklemede);
                        if (yeniHazir)
                        {
                            cmd.Parameters.AddWithValue("@baslik", string.IsNullOrWhiteSpace(baslik) ? (object)DBNull.Value : baslik.Trim());
                            cmd.Parameters.AddWithValue("@hedefTip", hedefTip);
                            cmd.Parameters.AddWithValue("@hedefKodlar", (object)hedefKodlarJson ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@rol", VitrinKampanyaOlusturanRol.Kurum);
                        }
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@slider", sliderYol);
                        cmd.ExecuteNonQuery();
                    }
                }
                catch
                {
                    SilUploadedDosyaGuvenli(YuklenenDosyaFizikselYolu(sliderYol));
                    throw;
                }
            }

            TempData["KurumSliderMesaj"] = "Talebiniz alindi. Tutar: ₺" + tutar.ToString("0.##", CultureInfo.InvariantCulture) + ". Ödeme onayi sonrasi yayına alinir.";
            return RedirectToAction("KurumSliderReklamlarim");
        }

        [AuthorizeKurum]
        public ActionResult KurumKurslarim()
        {
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanlarim()
        {
            return KurumIlanlarimSayfa(KurumIlanListeFiltresi.Tum, "tum",
                "Tüm ilanlar",
                "Kaldirilmamis tum ilanlariniz.",
                "Kaldirilmamis ilan bulunmuyor.");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanlarimTaslak()
        {
            return KurumIlanlarimSayfa(KurumIlanListeFiltresi.TaslakVeyaPasif, "taslak",
                "Beklemedeki / taslaktaki ilanlar",
                "Taslak olarak kaydedilen veya pasife alinan ilanlar.",
                "Bu kategoride ilan yok.");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanlarimGecmis()
        {
            return KurumIlanlarimSayfa(KurumIlanListeFiltresi.Gecmis, "gecmis",
                "Gecmis ilanlar",
                "Kaldirilmis veya ilan suresi dolmus kayitlar.",
                "Gecmis ilan kaydi yok.");
        }

        private ActionResult KurumIlanlarimSayfa(KurumIlanListeFiltresi filtre, string sekme, string pageTitle, string description, string bosMesaj)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!UrunIlanV2TablolariVarMi(conn))
                {
                    TempData["KurumKursMesaj"] = "Yeni ürün-ılan modeli için App_Data/024_Personel_Tabanli_Ürün_İlan.sql scriptini çalıştırin.";
                    return RedirectToAction("KurumKurslarim");
                }
                var model = GetIlanlarForKurum(conn, kurumId, filtre);
                ViewBag.KurumIlanSekmesi = sekme;
                ViewBag.KurumPageTitle = pageTitle;
                ViewBag.KurumPageDescription = description;
                ViewBag.Title = pageTitle;
                ViewBag.IlanListeBosMesaji = bosMesaj;
                return View("KurumIlanlarim", model);
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanEkle(int? klonKaynakId = null)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = new KurumIlanFormModel
                {
                    Online = true,
                    Aktif = true,
                    TaslakMi = false,
                    SatisTipi = AuctionHelper.SatisTipiNormal,
                    AuctionMinimumArtisTutari = 1m,
                    AuctionKazananSayisi = 1,
                    AuctionSonDakikaPenceresiDakika = 5,
                    AuctionUzatmaDakika = 5,
                    AuctionMaksimumUzatmaSayisi = 3,
                    MarketplaceCheckoutIzni = true
                };
                model.IzinliUrunler = GetIzinliUrunlerForKurum(conn, kurumId);
                if (model.IzinliUrunler.Count == 0)
                    TempData["KurumKursMesaj"] = "Bu kurum için personel tarafından izinli ürün tanimlanmamis.";
                model.MevcutGaleriUrls = new List<string>();
                if (klonKaynakId.HasValue)
                {
                    var kaynak = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == klonKaynakId.Value && !x.SilindiMi);
                    if (kaynak != null)
                    {
                        model.UrunId = kaynak.UrunId;
                        model.Baslik = kaynak.Baslik + " (kopya)";
                        model.KisaAciklama = kaynak.KisaAciklama;
                        model.Aciklama = kaynak.Aciklama;
                        model.Fiyat = kaynak.Fiyat;
                        model.Kontenjan = kaynak.Kontenjan;
                        model.IlanBaslangicTarihi = kaynak.IlanBaslangicTarihi;
                        model.IlanBitisTarihi = kaynak.IlanBitisTarihi;
                        model.IlanEkAciklama = kaynak.IlanEkAciklama;
                        model.Online = kaynak.Online;
                        model.TaslakMi = true;
                        model.Aktif = false;
                        model.SatisTipi = kaynak.SatisTipi;
                        if (kaynak.KursId.HasValue && AuctionHelper.IsAuctionSaleType(kaynak.SatisTipi))
                        {
                            var auction = AuctionRepository.GetEditSnapshot(conn, kaynak.KursId.Value);
                            if (auction != null)
                            {
                                model.AuctionBaslangicTarihi = auction.BaslangicTarihi;
                                model.AuctionBitisTarihi = auction.BitisTarihi;
                                model.AuctionAciklanmaTarihi = auction.AciklanmaTarihi;
                                model.AuctionBaslangicTeklifTutari = auction.BaslangicTeklifTutari;
                                model.AuctionMinimumArtisTutari = auction.MinimumArtisTutari;
                                model.AuctionDepozitoTutari = auction.DepozitoTutari;
                                model.AuctionKazananSayisi = auction.KazananSayisi;
                                model.AuctionSonDakikaPenceresiDakika = auction.SonDakikaPenceresiDakika;
                                model.AuctionUzatmaDakika = auction.UzatmaDakika;
                                model.AuctionMaksimumUzatmaSayisi = auction.MaksimumUzatmaSayisi;
                                model.Fiyat = auction.BaslangicTeklifTutari;
                            }
                        }
                        model.HemenAlFiyat = kaynak.HemenAlFiyat;
                        model.MarketplaceCheckoutIzni = kaynak.MarketplaceCheckoutIzni;
                        if (kaynak.KursId.HasValue)
                            LoadKursKonumIntoIlanForm(conn, model, kaynak.KursId.Value);
                    }
                }
                var hazirKonum = GetHazirKurumKonum(conn, kurumId);
                if (!model.Online && hazirKonum != null && string.IsNullOrWhiteSpace(model.KonumSehir))
                {
                    model.KonumSehir = hazirKonum.Sehir;
                    model.KonumIlce = hazirKonum.Ilce;
                    model.KonumAdres = hazirKonum.Adres;
                    model.KonumEnlem = hazirKonum.Enlem;
                    model.KonumBoylam = hazirKonum.Boylam;
                }
                ViewBag.KurumIlanSekmesi = "yeni";
                PrepKurumIlanFormViewBags(conn, model);
                PrepareKurumKonumFormViewBag(conn, hazirKonum, model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, model.VarsayilanKonumuKaydet, true);
                return View(model);
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanEkle(KurumIlanFormModel model, HttpPostedFileBase kapakGorsel, HttpPostedFileBase gorsel1, HttpPostedFileBase gorsel2, HttpPostedFileBase gorsel3, HttpPostedFileBase gorsel4, HttpPostedFileBase gorsel5)
        {
            var kurumId = (int)Session["KurumId"];
            var fsRollback = new List<string>();
            var ilanYeniId = 0;
            var sonrakiOdemeSayfasi = false;
            var ilanFiyatGun = 0;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.IzinliUrunler = GetIzinliUrunlerForKurum(conn, kurumId);
                var urun = model.IzinliUrunler.FirstOrDefault(x => x.Id == model.UrunId);
                if (urun == null)
                {
                    TempData["KurumKursMesaj"] = "Secilen ürün bu kurum için izinli degil.";
                    return View(model);
                }
                model.MevcutGaleriUrls = new List<string>();
                var kapakHatasi = GorselDogrulamaHatasi(kapakGorsel, "Kapak gorseli");
                if (kapakHatasi != null)
                {
                    TempData["KurumKursMesaj"] = kapakHatasi;
                    return View(model);
                }
                var galeriDosyalari = new[] { gorsel1, gorsel2, gorsel3, gorsel4, gorsel5 };
                for (var galeriIndex = 0; galeriIndex < galeriDosyalari.Length; galeriIndex++)
                {
                    var galeriHatasi = GorselDogrulamaHatasi(galeriDosyalari[galeriIndex], "Vitrin gorseli " + (galeriIndex + 1));
                    if (galeriHatasi != null)
                    {
                        TempData["KurumKursMesaj"] = galeriHatasi;
                        return View(model);
                    }
                }
                var kgVar = KursGorselTablosuVarMi(conn);
                if (galeriDosyalari.Any(f => f != null && f.ContentLength > 0) && !kgVar)
                {
                    TempData["KurumKursMesaj"] = "Vitrin görseli eklemek için dbo.KursGörsel tablosu gerekir.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (!TryApplyIlanSureKontenjan(model, out ilanFiyatGun))
                {
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }

                var isAuction = AuctionHelper.IsAuctionSaleType(model.SatisTipi);
                if (string.IsNullOrWhiteSpace(model.Baslik) || (!isAuction && !model.Fiyat.HasValue))
                {
                    TempData["KurumKursMesaj"] = "Baslik ve fiyat zorunludur.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (!isAuction && model.Fiyat.HasValue && model.Fiyat.Value <= 0)
                {
                    TempData["KurumKursMesaj"] = "Normal ilanda fiyat 0'dan buyuk olmalidir.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (isAuction)
                {
                    if (!AuctionRepository.AcikArtirmaTablolariHazir(conn) || !AuctionRepository.KursSatisTipiKolonuVarMi(conn))
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma altyapisi hazir degil. 021 scriptini doğrulayin.";
                        return View(model);
                    }
                    if (!model.AuctionBaslangicTarihi.HasValue || !model.AuctionBitisTarihi.HasValue)
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma için başlangic ve bitis zamani zorunludur.";
                        return View(model);
                    }
                    if (!model.AuctionBaslangicTeklifTutari.HasValue || model.AuctionBaslangicTeklifTutari.Value <= 0)
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma için başlangic teklif tutari 0'dan buyuk olmalidir.";
                        return View(model);
                    }
                    if (model.AuctionAciklanmaTarihi.HasValue && model.AuctionAciklanmaTarihi.Value < model.AuctionBitisTarihi.Value)
                    {
                        TempData["KurumKursMesaj"] = "Aciklanma zamani, bitis zamanindan once olamaz.";
                        return View(model);
                    }
                    model.Fiyat = model.AuctionBaslangicTeklifTutari.Value;
                    model.SatisTipi = AuctionHelper.SatisTipiAcikArtirma;
                }
                else
                {
                    model.SatisTipi = AuctionHelper.SatisTipiNormal;
                }

                if (isAuction && !model.MarketplaceCheckoutIzni)
                {
                    TempData["KurumKursMesaj"] = "Açık artırma, depozito ve hemen al yalnizca premium (marketplace acik) ilanlarda kullanilabilir.";
                    return View(model);
                }

                if (!isAuction)
                    model.HemenAlFiyat = null;
                else if (IlanHemenAlFiyatKolonuVarMi(conn))
                {
                    if (!model.HemenAlFiyat.HasValue || model.HemenAlFiyat.Value <= 0)
                        model.HemenAlFiyat = null;
                    else if (!model.Kontenjan.HasValue || model.Kontenjan.Value < 1)
                    {
                        TempData["KurumKursMesaj"] = "Hemen al fiyati kullanmak için kontenjan girmelisiniz.";
                        return View(model);
                    }
                }
                else
                    model.HemenAlFiyat = null;

                model.KategoriId = urun.KategoriId;
                model.Online = urun.Online;
                model.KonumEnlem = ParseKoordinat(Request.Form["konumEnlem"]) ?? model.KonumEnlem;
                model.KonumBoylam = ParseKoordinat(Request.Form["konumBoylam"]) ?? model.KonumBoylam;
                model.VarsayilanKonumuKaydet = string.Equals(Request.Form["varsayilanKonumuKaydet"], "true", StringComparison.OrdinalIgnoreCase);
                if (!ValidateIlanKonum(conn, model, model.Online, out var konumHataView))
                    return konumHataView;
                if (string.IsNullOrWhiteSpace(model.KisaAciklama)) model.KisaAciklama = urun.KisaAciklama;
                if (string.IsNullOrWhiteSpace(model.Aciklama)) model.Aciklama = urun.Aciklama;
                if (kapakGorsel != null && kapakGorsel.ContentLength > 0)
                {
                    model.KapakGorsel = DosyaKaydet(kapakGorsel, "kurs");
                    if (string.IsNullOrWhiteSpace(model.KapakGorsel))
                    {
                        TempData["KurumKursMesaj"] = "Kapak görseli yuklenemedi.";
                        return View(model);
                    }
                    var fiz = YuklenenDosyaFizikselYolu(model.KapakGorsel);
                    if (fiz != null) fsRollback.Add(fiz);
                }
                else if (string.IsNullOrWhiteSpace(model.KapakGorsel))
                {
                    model.KapakGorsel = urun.KapakGorsel;
                }

                var galeriYollari = new List<string>();
                foreach (var dosya in galeriDosyalari.Where(f => f != null && f.ContentLength > 0))
                {
                    var yol = DosyaKaydet(dosya, "kurs");
                    if (string.IsNullOrWhiteSpace(yol)) continue;
                    galeriYollari.Add(yol);
                    var fz = YuklenenDosyaFizikselYolu(yol);
                    if (fz != null) fsRollback.Add(fz);
                }

                var opsiyonSlider = string.Equals(Request.Form["OpsiyonAnaSayfaSlider"], "true", StringComparison.OrdinalIgnoreCase);
                decimal toplamYayinTry = 0m;
                if (!model.TaslakMi)
                {
                    toplamYayinTry = IlanYayinEkstraHelper.ToplamTry(
                        model.MarketplaceCheckoutIzni,
                        opsiyonSlider,
                        ilanFiyatGun,
                        SliderHeroGunlukUcretTry,
                        isAuction);
                }
                else
                    opsiyonSlider = false;

                var yayinEkKolonHazir = IlanYayinEkOdemeKolonlariVarMi(conn);
                var saveOdemeBekliyor = KurumIlanYayinOdemeBeklet(yayinEkKolonHazir, model.TaslakMi, toplamYayinTry, false);
                if (saveOdemeBekliyor && opsiyonSlider && string.IsNullOrWhiteSpace(model.KapakGorsel))
                {
                    TempData["KurumKursMesaj"] = "Ana sayfa slider paketi için kapak görseli zorunludur.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }

                var kayitTaslakMi = saveOdemeBekliyor || model.TaslakMi;
                var kayitAktif = saveOdemeBekliyor ? false : model.Aktif;

                object yTop = DBNull.Value;
                var yOdendi = true;
                var ySliderHero = false;
                var ySonraTaslak = model.TaslakMi;
                var ySonraAktif = model.Aktif;
                if (yayinEkKolonHazir)
                {
                    if (saveOdemeBekliyor)
                    {
                        yTop = toplamYayinTry;
                        yOdendi = false;
                        ySliderHero = opsiyonSlider;
                        ySonraTaslak = false;
                        ySonraAktif = model.Aktif;
                    }
                    else
                    {
                        yOdendi = true;
                        yTop = DBNull.Value;
                        ySliderHero = false;
                        ySonraTaslak = model.TaslakMi;
                        ySonraAktif = model.Aktif;
                    }
                }

                SqlTransaction tran = null;
                try
                {
                    tran = conn.BeginTransaction();
                    var kursId = UpsertKursFromIlan(conn, tran, kurumId, model, null, Session["UserId"] as int?);
                    var slug = BuildUniqueIlanSlug(conn, model.Baslik, null, tran);

                    var insCols = "Slug, KurumId, UrunId, KursId, Baslik, KisaAciklama, Aciklama, Fiyat, Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama, KapakGorsel, Online, Aktif, SatisTipi, OlusturanKullaniciId";
                    var insVals = "@slug, @kurumId, @urunId, @kursId, @baslik, @kisa, @aciklama, @fiyat, @kontenjan, @iban, @ibit, @iek, @kapak, @online, @aktif, @satisTipi, @uid";
                    if (IlanTaslakMiKolonuVarMi(conn, tran))
                    {
                        insCols += ", TaslakMi";
                        insVals += ", @taslakMi";
                    }
                    if (IlanSilindiMiKolonuVarMi(conn, tran))
                    {
                        insCols += ", SilindiMi";
                        insVals += ", 0";
                    }
                    if (IlanHemenAlFiyatKolonuVarMi(conn, tran))
                    {
                        insCols += ", HemenAlFiyat";
                        insVals += ", @hemenAlFiyat";
                    }
                    if (MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn, tran))
                    {
                        insCols += ", MarketplaceCheckoutIzni";
                        insVals += ", @mpIzni";
                    }
                    if (IlanYayinEkOdemeKolonlariVarMi(conn, tran))
                    {
                        insCols += ", YayinEkUcretToplamTry, YayinEkUcretOdendiMi, YayinBekleyenSliderHero, YayinSonrasiTaslakMi, YayinSonrasiAktif";
                        insVals += ", @yTop, @yOdendi, @ySlider, @ySonTaslak, @ySonAktif";
                    }

                    using (var cmd = new SqlCommand("INSERT INTO dbo.Ilan (" + insCols + ") VALUES (" + insVals + "); SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@slug", slug);
                        cmd.Parameters.AddWithValue("@kurumId", kurumId);
                        cmd.Parameters.AddWithValue("@urunId", model.UrunId);
                        cmd.Parameters.AddWithValue("@kursId", kursId);
                        cmd.Parameters.AddWithValue("@baslik", model.Baslik.Trim());
                        cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(model.KisaAciklama) ? (object)DBNull.Value : model.KisaAciklama.Trim());
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(model.Aciklama) ? (object)DBNull.Value : model.Aciklama.Trim());
                        cmd.Parameters.AddWithValue("@fiyat", model.Fiyat.Value);
                        cmd.Parameters.AddWithValue("@kontenjan", model.Kontenjan.HasValue ? (object)model.Kontenjan.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iban", model.IlanBaslangicTarihi.HasValue ? (object)model.IlanBaslangicTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ibit", model.IlanBitisTarihi.HasValue ? (object)model.IlanBitisTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iek", string.IsNullOrWhiteSpace(model.IlanEkAciklama) ? (object)DBNull.Value : model.IlanEkAciklama.Trim());
                        cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(model.KapakGorsel) ? (object)DBNull.Value : model.KapakGorsel.Trim());
                        cmd.Parameters.AddWithValue("@online", model.Online);
                        cmd.Parameters.AddWithValue("@aktif", kayitAktif);
                        cmd.Parameters.AddWithValue("@satisTipi", model.SatisTipi);
                        cmd.Parameters.AddWithValue("@uid", Session["UserId"] ?? (object)DBNull.Value);
                        if (IlanTaslakMiKolonuVarMi(conn, tran)) cmd.Parameters.AddWithValue("@taslakMi", kayitTaslakMi);
                        if (IlanHemenAlFiyatKolonuVarMi(conn, tran))
                        {
                            var hemIns = isAuction && model.HemenAlFiyat.HasValue && model.HemenAlFiyat.Value > 0 ? (object)model.HemenAlFiyat.Value : DBNull.Value;
                            cmd.Parameters.AddWithValue("@hemenAlFiyat", hemIns);
                        }
                        if (MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn, tran))
                            cmd.Parameters.AddWithValue("@mpIzni", model.MarketplaceCheckoutIzni);
                        if (IlanYayinEkOdemeKolonlariVarMi(conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@yTop", yTop);
                            cmd.Parameters.AddWithValue("@yOdendi", yOdendi);
                            cmd.Parameters.AddWithValue("@ySlider", ySliderHero);
                            cmd.Parameters.AddWithValue("@ySonTaslak", ySonraTaslak);
                            cmd.Parameters.AddWithValue("@ySonAktif", ySonraAktif);
                        }
                        ilanYeniId = Convert.ToInt32(cmd.ExecuteScalar());
                    }

                    if (ilanYeniId > 0 && !model.TaslakMi)
                        SyncIlanReklamFromRequest(conn, tran, ilanYeniId, model.MarketplaceCheckoutIzni, opsiyonSlider, ilanFiyatGun);

                    // Ilan moderasyon: yeni ilan her zaman onaya duser (taslak degilse).
                    if (ilanYeniId > 0 && !model.TaslakMi && IlanOnayHelper.KolonlarHazirMi(conn, tran))
                    {
                        var yeniHash = IlanOnayHelper.KritikAlanHashHesapla(model.Baslik, model.Aciklama, model.KisaAciklama, model.KapakGorsel);
                        IlanOnayHelper.IlanOnayBekletmeyeAl(conn, tran, ilanYeniId, yeniHash);
                    }

                    if (kgVar && galeriYollari.Count > 0)
                    {
                        for (var i = 0; i < galeriYollari.Count; i++)
                        {
                            using (var cmd = new SqlCommand("INSERT INTO dbo.KursGorsel (KursId, GorselUrl, Sira) VALUES (@kursId, @url, @sira)", conn, tran))
                            {
                                cmd.Parameters.AddWithValue("@kursId", kursId);
                                cmd.Parameters.AddWithValue("@url", galeriYollari[i]);
                                cmd.Parameters.AddWithValue("@sira", i + 1);
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }

                    if (isAuction)
                    {
                        AuctionRepository.SaveOrUpdateAuction(conn, kursId, model.Baslik.Trim(), new AuctionEditSnapshot
                        {
                            BaslangicTarihi = model.AuctionBaslangicTarihi,
                            BitisTarihi = model.AuctionBitisTarihi,
                            AciklanmaTarihi = model.AuctionAciklanmaTarihi,
                            BaslangicTeklifTutari = model.AuctionBaslangicTeklifTutari ?? 0m,
                            MinimumArtisTutari = model.AuctionMinimumArtisTutari ?? 1m,
                            DepozitoTutari = model.AuctionDepozitoTutari ?? 0m,
                            KazananSayisi = Math.Max(1, model.AuctionKazananSayisi ?? 1),
                            SonDakikaPenceresiDakika = Math.Max(1, model.AuctionSonDakikaPenceresiDakika ?? 5),
                            UzatmaDakika = Math.Max(1, model.AuctionUzatmaDakika ?? 5),
                            MaksimumUzatmaSayisi = Math.Max(0, model.AuctionMaksimumUzatmaSayisi ?? 3)
                        }, Session["UserId"] as int?, tran);
                    }

                    AfterIlanKonumKaydi(conn, kurumId, model, tran);
                    sonrakiOdemeSayfasi = saveOdemeBekliyor;
                    tran.Commit();
                    tran = null;
                }
                catch (Exception ex)
                {
                    if (tran != null)
                    {
                        try { tran.Rollback(); } catch { }
                        tran = null;
                    }
                    foreach (var p in fsRollback)
                        SilUploadedDosyaGuvenli(p);
                    TempData["KurumKursMesaj"] = "İlan kaydedilemedi: " + ex.Message;
                    PrepareKurumKonumFormViewBag(conn, GetHazirKurumKonum(conn, kurumId), model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, model.VarsayilanKonumuKaydet, true);
                    ViewBag.IlanYayinEkOdemeKolonu = IlanYayinEkOdemeKolonlariVarMi(conn);
                    ViewBag.SliderGunlukTry = SliderHeroGunlukUcretTry;
                    return View(model);
                }
            }
            if (sonrakiOdemeSayfasi && ilanYeniId > 0)
            {
                TempData["KurumKursMesaj"] = "İlan kaydedildi. Yayına almak için toplam tutari ödeyin.";
                return RedirectToAction("KurumIlanYayinOdeme", new { id = ilanYeniId });
            }
            TempData["KurumKursMesaj"] = "İlan oluşturuldu.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanDuzenle(int id)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ilan = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == id);
                if (ilan == null) return HttpNotFound();
                var model = new KurumIlanFormModel
                {
                    Id = ilan.Id,
                    UrunId = ilan.UrunId,
                    Baslik = ilan.Baslik,
                    Slug = ilan.Slug,
                    KisaAciklama = ilan.KisaAciklama,
                    Aciklama = ilan.Aciklama,
                    Fiyat = ilan.Fiyat,
                    Kontenjan = ilan.Kontenjan,
                    IlanBaslangicTarihi = ilan.IlanBaslangicTarihi,
                    IlanBitisTarihi = ilan.IlanBitisTarihi,
                    IlanEkAciklama = ilan.IlanEkAciklama,
                    KapakGorsel = ilan.KapakGorsel,
                    Online = ilan.Online,
                    Aktif = ilan.Aktif,
                    TaslakMi = ilan.TaslakMi,
                    SatisTipiKilitli = !ilan.TaslakMi,
                    SatisTipi = ilan.SatisTipi,
                    KursId = ilan.KursId,
                    KategoriId = ilan.KategoriId,
                    HemenAlFiyat = ilan.HemenAlFiyat,
                    MarketplaceCheckoutIzni = ilan.MarketplaceCheckoutIzni,
                    OpsiyonAnaSayfaSlider = !ilan.YayinEkUcretOdendiMi && ilan.YayinBekleyenSliderHero,
                    IzinliUrunler = GetIzinliUrunlerForKurum(conn, kurumId),
                    OnayDurumu = ilan.OnayDurumu,
                    OnayNotu = ilan.OnayNotu
                };
                if (model.KursId.HasValue)
                {
                    var auction = AuctionRepository.GetEditSnapshot(conn, model.KursId.Value);
                    if (auction != null)
                    {
                        model.AuctionBaslangicTarihi = auction.BaslangicTarihi;
                        model.AuctionBitisTarihi = auction.BitisTarihi;
                        model.AuctionAciklanmaTarihi = auction.AciklanmaTarihi;
                        model.AuctionBaslangicTeklifTutari = auction.BaslangicTeklifTutari;
                        model.AuctionMinimumArtisTutari = auction.MinimumArtisTutari;
                        model.AuctionDepozitoTutari = auction.DepozitoTutari;
                        model.AuctionKazananSayisi = auction.KazananSayisi;
                        model.AuctionSonDakikaPenceresiDakika = auction.SonDakikaPenceresiDakika;
                        model.AuctionUzatmaDakika = auction.UzatmaDakika;
                        model.AuctionMaksimumUzatmaSayisi = auction.MaksimumUzatmaSayisi;
                    }
                    model.MevcutGaleriUrls = GetKursGaleriUrls(conn, model.KursId.Value);
                }
                else model.MevcutGaleriUrls = new List<string>();
                if (model.KursId.HasValue)
                    LoadKursKonumIntoIlanForm(conn, model, model.KursId.Value);
                var hazirKonumDuzenle = GetHazirKurumKonum(conn, kurumId);
                ViewBag.KurumIlanSekmesi = "tum";
                PrepKurumIlanFormViewBags(conn, model);
                PrepareKurumKonumFormViewBag(conn, hazirKonumDuzenle, model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, model.VarsayilanKonumuKaydet, true);
                return View(model);
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumIlanYayinOdeme(int id)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ilan = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == id);
                if (ilan == null) return HttpNotFound();
                if (!IlanYayinEkOdemeKolonlariVarMi(conn) || ilan.YayinEkUcretOdendiMi
                    || !ilan.YayinEkUcretToplamTry.HasValue || ilan.YayinEkUcretToplamTry.Value <= 0m)
                {
                    TempData["KurumKursMesaj"] = "Bu ilan için bekleyen yayın ödemesi yok.";
                    return RedirectToAction("KurumIlanlarim");
                }
                var ilanGun = IlanYayinEkstraHelper.IlanFiyatlandirmaGunSayisi(ilan.IlanBaslangicTarihi, ilan.IlanBitisTarihi);
                var mpT = IlanYayinEkstraHelper.MarketplaceTutarTry(ilan.MarketplaceCheckoutIzni, ilanGun);
                var sT = IlanYayinEkstraHelper.SliderTutarTry(ilan.YayinBekleyenSliderHero, ilanGun, SliderHeroGunlukUcretTry);
                var isAuctionIlan = AuctionHelper.IsAuctionSaleType(ilan.SatisTipi);
                var aT = IlanYayinEkstraHelper.AcikArtirmaTutarTry(isAuctionIlan);
                var hesap = mpT + sT + aT;
                if (Math.Abs(hesap - ilan.YayinEkUcretToplamTry.Value) > 0.02m)
                {
                    TempData["KurumKursMesaj"] = "Tutar doğrulanamadı. İlanı kaydedip tekrar deneyin.";
                    return RedirectToAction("KurumIlanDuzenle", new { id });
                }
                var mevcutBakiye = KurumBakiyeHelper.TabloVarMi(conn) ? KurumBakiyeHelper.GetBakiye(conn, kurumId) : 0m;
                var pesinOdeme = HesaplaReklamPesinOdeme(conn, id, ilanGun, ilan.YayinEkUcretToplamTry.Value, isAuctionIlan);
                var reklamlar = IlanReklamOzellikHelper.TabloVarMi(conn) ? IlanReklamOzellikHelper.GetForIlan(conn, id) : new List<IlanReklamOzellikSatir>();
                var vm = new KurumIlanYayinOdemeViewModel
                {
                    IlanId = ilan.Id,
                    Baslik = ilan.Baslik,
                    ToplamTry = ilan.YayinEkUcretToplamTry.Value,
                    PesinOdemeTry = pesinOdeme,
                    ReklamOdemeModu = reklamlar.Count > 0 ? reklamlar[0].OdemeModu : IlanReklamOdemeModu.PesinToplu,
                    MarketplaceTutarTry = mpT,
                    SliderTutarTry = sT,
                    AcikArtirmaUcretTry = aT,
                    IsAuction = isAuctionIlan,
                    MarketplaceCheckoutIzni = ilan.MarketplaceCheckoutIzni,
                    BekleyenSliderHero = ilan.YayinBekleyenSliderHero,
                    IlanGun = ilanGun,
                    SliderFaturalandirmaGun = IlanYayinEkstraHelper.SliderFaturalandirmaGunSayisi(ilanGun),
                    TabloKampanyaHazir = VitrinKampanyaHelper.TabloVarMi(conn),
                    SliderKolonHazir = VitrinKampanyaHelper.TabloVarMi(conn) && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn),
                    BakiyeTablosuHazir = KurumBakiyeHelper.TabloVarMi(conn),
                    MevcutBakiye = mevcutBakiye,
                    MinBakiyeLimit = KurumBakiyeHelper.MinBakiyeLimit,
                    HarcamaUygun = !KurumBakiyeHelper.TabloVarMi(conn) || KurumBakiyeHelper.HarcamaUygunMu(mevcutBakiye, pesinOdeme)
                };
                ViewBag.IlanReklamlar = reklamlar;
                ViewBag.KurumPageTitle = "Yayın ödemesi";
                ViewBag.KurumPageDescription = "Ucret kurum bakiyenizden dusulur. Limit: " + KurumBakiyeHelper.MinBakiyeLimit.ToString("0.##") + " TL.";
                return View(vm);
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanYayinOdeme(int id, string onay)
        {
            var kurumId = (int)Session["KurumId"];
            var kullaniciId = Session["UserId"] as int?;
            if (!string.Equals(onay, "bakiye", StringComparison.OrdinalIgnoreCase))
            {
                TempData["KurumKursMesaj"] = "Geçersiz istek.";
                return RedirectToAction("KurumIlanYayinOdeme", new { id });
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var ilan = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == id);
                if (ilan == null) return HttpNotFound();
                if (!IlanYayinEkOdemeKolonlariVarMi(conn) || ilan.YayinEkUcretOdendiMi
                    || !ilan.YayinEkUcretToplamTry.HasValue || ilan.YayinEkUcretToplamTry.Value <= 0m)
                {
                    TempData["KurumKursMesaj"] = "Bu ilan için bekleyen yayın ödemesi yok.";
                    return RedirectToAction("KurumIlanlarim");
                }
                var ilanGun = IlanYayinEkstraHelper.IlanFiyatlandirmaGunSayisi(ilan.IlanBaslangicTarihi, ilan.IlanBitisTarihi);
                var mpT = IlanYayinEkstraHelper.MarketplaceTutarTry(ilan.MarketplaceCheckoutIzni, ilanGun);
                var sT = IlanYayinEkstraHelper.SliderTutarTry(ilan.YayinBekleyenSliderHero, ilanGun, SliderHeroGunlukUcretTry);
                var aT = IlanYayinEkstraHelper.AcikArtirmaTutarTry(AuctionHelper.IsAuctionSaleType(ilan.SatisTipi));
                if (Math.Abs(mpT + sT + aT - ilan.YayinEkUcretToplamTry.Value) > 0.02m)
                {
                    TempData["KurumKursMesaj"] = "Tutar doğrulanamadı. İlanı kaydedip tekrar deneyin.";
                    return RedirectToAction("KurumIlanDuzenle", new { id });
                }
                var sliderIsted = ilan.YayinBekleyenSliderHero;
                var kursId = ilan.KursId;
                var kapak = (ilan.KapakGorsel ?? "").Trim();
                if (sliderIsted && (string.IsNullOrEmpty(kapak) || !kursId.HasValue))
                {
                    TempData["KurumKursMesaj"] = "Slider paketi için kapak ve kurs bilgisi gerekir.";
                    return RedirectToAction("KurumIlanYayinOdeme", new { id });
                }

                if (!KurumBakiyeHelper.TabloVarMi(conn))
                {
                    TempData["KurumKursMesaj"] = "Bakiye modulu aktif degil. App_Data/039_Kurum_Bakiye.sql dosyasini calistirin.";
                    return RedirectToAction("KurumIlanYayinOdeme", new { id });
                }

                var mevcutBakiye = KurumBakiyeHelper.GetBakiye(conn, kurumId);
                var odenecek = HesaplaReklamPesinOdeme(conn, id, ilanGun, ilan.YayinEkUcretToplamTry.Value, AuctionHelper.IsAuctionSaleType(ilan.SatisTipi));
                if (!KurumBakiyeHelper.HarcamaUygunMu(mevcutBakiye, odenecek))
                {
                    TempData["KurumKursMesaj"] = "Bakiye yetersiz. Minimum " + KurumBakiyeHelper.MinBakiyeLimit.ToString("0.##") + " TL limitine ulasildi. Bakiye yukleyin.";
                    return RedirectToAction("KurumBakiye", "Account");
                }

                SqlTransaction tran = null;
                try
                {
                    tran = conn.BeginTransaction();
                    var bakiyeSonuc = KurumBakiyeHelper.UygulaHareket(conn, tran, kurumId, -odenecek,
                        KurumBakiyeHareketTipi.ReklamHarcama, "Ilan", id,
                        "Ilan yayin reklam paketi #" + id, kullaniciId);
                    if (!bakiyeSonuc.Basarili)
                    {
                        tran.Rollback();
                        tran = null;
                        TempData["KurumKursMesaj"] = bakiyeSonuc.Mesaj ?? "Bakiye islemi basarisiz.";
                        return RedirectToAction("KurumBakiye", "Account");
                    }

                    using (var cmd = new SqlCommand(@"
UPDATE dbo.Ilan
SET TaslakMi = YayinSonrasiTaslakMi, Aktif = YayinSonrasiAktif,
    YayinEkUcretOdendiMi = 1, YayinEkUcretToplamTry = NULL, YayinBekleyenSliderHero = 0,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id AND KurumId = @kid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.Parameters.AddWithValue("@kid", kurumId);
                        cmd.ExecuteNonQuery();
                    }

                    AktifEtReklamlarAfterPayment(conn, tran, id, ilanGun, kullaniciId, kurumId);

                    var sliderUyari = (string)null;
                    var sliderReklam = IlanReklamOzellikHelper.TabloVarMi(conn, tran)
                        ? IlanReklamOzellikHelper.GetForIlan(conn, id, tran).FirstOrDefault(x => x.OzellikKodu == IlanReklamOzellikKodu.Slider && x.Aktif)
                        : null;
                    if (sliderIsted)
                    {
                        if (!IlanReklamOzellikHelper.TabloVarMi(conn, tran))
                            sliderUyari = "Reklam paket modulu hazir degil; slider olusturulmadi. App_Data/040 calistirin.";
                        else if (sliderReklam == null)
                            sliderUyari = "Slider reklam plani aktif edilemedi; lutfen yeniden deneyin.";
                        else if (!VitrinKampanyaHelper.TabloVarMi(conn, tran) || !VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn, tran))
                            sliderUyari = "Vitrin kampanya tablosu eksik; slider olusturulmadi (029/030 SQL).";
                        else if (!kursId.HasValue || string.IsNullOrEmpty(kapak))
                            sliderUyari = "Slider icin kurs/kapak gerekli; slider yayinlanmadi.";
                    }
                    if (sliderIsted && sliderReklam != null && VitrinKampanyaHelper.TabloVarMi(conn, tran) && VitrinKampanyaHelper.SliderGorselUrlKolonuVarMi(conn, tran)
                        && kursId.HasValue && !string.IsNullOrEmpty(kapak))
                    {
                        var basUtc = sliderReklam.BaslangicUtc ?? DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);
                        var bitHaric = sliderReklam.BitisUtc ?? basUtc.AddDays(IlanYayinEkstraHelper.SliderFaturalandirmaGunSayisi(ilanGun));
                        if (SliderHeroDonemUygunMu(basUtc, bitHaric, out var gSay, out var tarihHata)
                            && !SliderHeroDonemCakisiyorMu(conn, kursId.Value, basUtc, bitHaric, VitrinKampanyaAlanlari.HomeHeroSlider, tran))
                        {
                            var tutar = sliderReklam.OdenenTry > 0m ? sliderReklam.OdenenTry : gSay * SliderHeroGunlukUcretTry;
                            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.KursVitrinKampanya (KursId, Alan, BaslangicUtc, BitisUtc, OdendiMi, Tutar, Durum, OlusturanKullaniciId, SliderGorselUrl)
VALUES (@kursId, @alan, @bas, @bit, 1, @tutar, @durum, @uid, @slider)", conn, tran))
                            {
                                cmd.Parameters.AddWithValue("@kursId", kursId.Value);
                                cmd.Parameters.AddWithValue("@alan", VitrinKampanyaAlanlari.HomeHeroSlider);
                                cmd.Parameters.AddWithValue("@bas", basUtc);
                                cmd.Parameters.AddWithValue("@bit", bitHaric);
                                cmd.Parameters.AddWithValue("@tutar", tutar);
                                cmd.Parameters.AddWithValue("@durum", VitrinKampanyaDurumlari.Yayinda);
                                cmd.Parameters.AddWithValue("@uid", Session["UserId"] ?? (object)DBNull.Value);
                                cmd.Parameters.AddWithValue("@slider", kapak);
                                cmd.ExecuteNonQuery();
                            }
                        }
                        else if (!string.IsNullOrEmpty(tarihHata))
                        {
                            sliderUyari = "Slider yayinlanamadi: " + tarihHata;
                        }
                        else
                        {
                            sliderUyari = "Bu kurs icin ayni doneme denk gelen baska bir slider talebi/yayini var; slider olusturulmadi.";
                        }
                    }

                    tran.Commit();
                    tran = null;

                    if (!string.IsNullOrEmpty(sliderUyari))
                        TempData["KurumKursMesaj"] = "Yayın ödemesi tamamlandi. UYARI: " + sliderUyari;
                    else
                        TempData["KurumKursMesaj"] = "Yayın ödemesi tamamlandi. İlanınız seçtiklerinize göre yayına alındı.";
                    return RedirectToAction("KurumIlanlarim");
                }
                catch (Exception ex)
                {
                    if (tran != null)
                    {
                        try { tran.Rollback(); } catch { }
                    }
                    TempData["KurumKursMesaj"] = "Ödeme tamamlanamadı: " + ex.Message;
                    return RedirectToAction("KurumIlanYayinOdeme", new { id });
                }
            }
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanDuzenle(int id, KurumIlanFormModel model, HttpPostedFileBase kapakGorsel, HttpPostedFileBase gorsel1, HttpPostedFileBase gorsel2, HttpPostedFileBase gorsel3, HttpPostedFileBase gorsel4, HttpPostedFileBase gorsel5, int[] kaldirGaleriIndisleri)
        {
            var kurumId = (int)Session["KurumId"];
            var fsRollback = new List<string>();
            var sonrakiOdemeDuzenle = false;
            var ilanFiyatGunDuzenle = 0;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.IzinliUrunler = GetIzinliUrunlerForKurum(conn, kurumId);
                var mevcut = GetIlanlarForKurum(conn, kurumId).FirstOrDefault(x => x.Id == id);
                if (mevcut == null) return HttpNotFound();
                if (mevcut.SilindiMi)
                {
                    TempData["KurumKursMesaj"] = "Kaldırilmis ılan düzenlenemez.";
                    return RedirectToAction("KurumIlanlarim");
                }
                var oncekiGaleri = mevcut.KursId.HasValue ? GetKursGaleriUrls(conn, mevcut.KursId.Value) : new List<string>();
                model.MevcutGaleriUrls = oncekiGaleri;
                model.SatisTipiKilitli = !mevcut.TaslakMi;
                var urun = model.IzinliUrunler.FirstOrDefault(x => x.Id == model.UrunId);
                if (urun == null)
                {
                    TempData["KurumKursMesaj"] = "Secilen ürün bu kurum için izinli degil.";
                    return View(model);
                }
                var kapakHatasi = GorselDogrulamaHatasi(kapakGorsel, "Kapak gorseli");
                if (kapakHatasi != null)
                {
                    TempData["KurumKursMesaj"] = kapakHatasi;
                    return View(model);
                }
                var galeriDosyalari = new[] { gorsel1, gorsel2, gorsel3, gorsel4, gorsel5 };
                for (var galeriIndex = 0; galeriIndex < galeriDosyalari.Length; galeriIndex++)
                {
                    var galeriHatasi = GorselDogrulamaHatasi(galeriDosyalari[galeriIndex], "Vitrin gorseli " + (galeriIndex + 1));
                    if (galeriHatasi != null)
                    {
                        TempData["KurumKursMesaj"] = galeriHatasi;
                        return View(model);
                    }
                }
                var kgVar = KursGorselTablosuVarMi(conn);
                var kaldirSet = new HashSet<int>((kaldirGaleriIndisleri ?? new int[0]).Where(i => i >= 0));
                var korunanGaleri = new List<string>();
                for (var gi = 0; gi < oncekiGaleri.Count; gi++)
                {
                    if (!kaldirSet.Contains(gi)) korunanGaleri.Add(oncekiGaleri[gi]);
                }
                var yeniGaleriAdedi = galeriDosyalari.Count(f => f != null && f.ContentLength > 0);
                var galeriDegisti = kaldirSet.Count > 0 || yeniGaleriAdedi > 0;
                if (galeriDegisti && !kgVar)
                {
                    TempData["KurumKursMesaj"] = "Galeri degisikligi için dbo.KursGörsel tablosu gerekir.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (!TryApplyIlanSureKontenjan(model, out ilanFiyatGunDuzenle))
                {
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }

                if (model.SatisTipiKilitli)
                    model.SatisTipi = mevcut.SatisTipi;

                var isAuction = AuctionHelper.IsAuctionSaleType(model.SatisTipi);
                if (string.IsNullOrWhiteSpace(model.Baslik) || (!isAuction && !model.Fiyat.HasValue))
                {
                    TempData["KurumKursMesaj"] = "Baslik ve fiyat zorunludur.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (!isAuction && model.Fiyat.HasValue && model.Fiyat.Value <= 0)
                {
                    TempData["KurumKursMesaj"] = "Normal ilanda fiyat 0'dan buyuk olmalidir.";
                    PrepKurumIlanFormViewBags(conn, model);
                    return View(model);
                }
                if (isAuction)
                {
                    if (!AuctionRepository.AcikArtirmaTablolariHazir(conn) || !AuctionRepository.KursSatisTipiKolonuVarMi(conn))
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma altyapisi hazir degil. 021 scriptini doğrulayin.";
                        PrepKurumIlanFormViewBags(conn, model);
                        return View(model);
                    }
                    if (!model.AuctionBaslangicTarihi.HasValue || !model.AuctionBitisTarihi.HasValue)
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma için başlangic ve bitis zamani zorunludur.";
                        return View(model);
                    }
                    if (!model.AuctionBaslangicTeklifTutari.HasValue || model.AuctionBaslangicTeklifTutari.Value <= 0)
                    {
                        TempData["KurumKursMesaj"] = "Açık artırma için başlangic teklif tutari 0'dan buyuk olmalidir.";
                        return View(model);
                    }
                    if (model.AuctionAciklanmaTarihi.HasValue && model.AuctionAciklanmaTarihi.Value < model.AuctionBitisTarihi.Value)
                    {
                        TempData["KurumKursMesaj"] = "Aciklanma zamani, bitis zamanindan once olamaz.";
                        return View(model);
                    }
                    model.Fiyat = model.AuctionBaslangicTeklifTutari.Value;
                    model.SatisTipi = AuctionHelper.SatisTipiAcikArtirma;
                }
                else
                {
                    model.SatisTipi = AuctionHelper.SatisTipiNormal;
                }

                if (isAuction && !model.MarketplaceCheckoutIzni)
                {
                    TempData["KurumKursMesaj"] = "Açık artırma, depozito ve hemen al yalnizca premium (marketplace acik) ilanlarda kullanilabilir.";
                    return View(model);
                }

                if (!isAuction)
                    model.HemenAlFiyat = null;
                else if (IlanHemenAlFiyatKolonuVarMi(conn))
                {
                    if (!model.HemenAlFiyat.HasValue || model.HemenAlFiyat.Value <= 0)
                        model.HemenAlFiyat = null;
                    else if (!model.Kontenjan.HasValue || model.Kontenjan.Value < 1)
                    {
                        TempData["KurumKursMesaj"] = "Hemen al fiyati kullanmak için kontenjan girmelisiniz.";
                        return View(model);
                    }
                }
                else
                    model.HemenAlFiyat = null;

                model.KategoriId = urun.KategoriId;
                model.Online = urun.Online;
                model.KonumEnlem = ParseKoordinat(Request.Form["konumEnlem"]) ?? model.KonumEnlem;
                model.KonumBoylam = ParseKoordinat(Request.Form["konumBoylam"]) ?? model.KonumBoylam;
                model.VarsayilanKonumuKaydet = string.Equals(Request.Form["varsayilanKonumuKaydet"], "true", StringComparison.OrdinalIgnoreCase);
                if (!ValidateIlanKonum(conn, model, model.Online, out var konumHataDuzenle))
                    return konumHataDuzenle;
                if (kapakGorsel != null && kapakGorsel.ContentLength > 0)
                {
                    model.KapakGorsel = DosyaKaydet(kapakGorsel, "kurs");
                    if (string.IsNullOrWhiteSpace(model.KapakGorsel))
                    {
                        TempData["KurumKursMesaj"] = "Kapak görseli yuklenemedi.";
                        return View(model);
                    }
                    var kf = YuklenenDosyaFizikselYolu(model.KapakGorsel);
                    if (kf != null) fsRollback.Add(kf);
                }
                else if (string.IsNullOrWhiteSpace(model.KapakGorsel))
                {
                    model.KapakGorsel = mevcut.KapakGorsel;
                }

                var yeniGaleriYollari = new List<string>();
                foreach (var dosya in galeriDosyalari.Where(f => f != null && f.ContentLength > 0))
                {
                    var yol = DosyaKaydet(dosya, "kurs");
                    if (string.IsNullOrWhiteSpace(yol)) continue;
                    yeniGaleriYollari.Add(yol);
                    var fz = YuklenenDosyaFizikselYolu(yol);
                    if (fz != null) fsRollback.Add(fz);
                }

                var tumGaleriSirali = korunanGaleri.Concat(yeniGaleriYollari).ToList();

                var galeridenSilinecekSanalYollar = new List<string>();
                if (kgVar && galeriDegisti)
                {
                    var korunanSet = new HashSet<string>(
                        korunanGaleri.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()),
                        StringComparer.OrdinalIgnoreCase);
                    foreach (var eski in oncekiGaleri.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        var t = eski.Trim();
                        if (!korunanSet.Contains(t)) galeridenSilinecekSanalYollar.Add(t);
                    }
                }

                string eskiKapakDosyasiSil = null;
                if (kapakGorsel != null && kapakGorsel.ContentLength > 0 && !string.IsNullOrWhiteSpace(mevcut.KapakGorsel))
                {
                    var eskiK = mevcut.KapakGorsel.Trim();
                    var yeniK = (model.KapakGorsel ?? "").Trim();
                    if (!string.Equals(eskiK, yeniK, StringComparison.OrdinalIgnoreCase))
                        eskiKapakDosyasiSil = eskiK;
                }

                var opsiyonSliderDuzenle = string.Equals(Request.Form["OpsiyonAnaSayfaSlider"], "true", StringComparison.OrdinalIgnoreCase);
                decimal toplamYayinTryDuzenle = 0m;
                if (!model.TaslakMi)
                {
                    toplamYayinTryDuzenle = IlanYayinEkstraHelper.ToplamTry(
                        model.MarketplaceCheckoutIzni,
                        opsiyonSliderDuzenle,
                        ilanFiyatGunDuzenle,
                        SliderHeroGunlukUcretTry,
                        isAuction);
                }
                else
                    opsiyonSliderDuzenle = false;

                var yayinEkKolonHazirDuzenle = IlanYayinEkOdemeKolonlariVarMi(conn);
                var ilanKaydiZatenOdendi = mevcut.YayinEkUcretOdendiMi;
                var saveOdemeBekliyorDuzenle = KurumIlanYayinOdemeBeklet(yayinEkKolonHazirDuzenle, model.TaslakMi, toplamYayinTryDuzenle, ilanKaydiZatenOdendi);
                if (saveOdemeBekliyorDuzenle && opsiyonSliderDuzenle && string.IsNullOrWhiteSpace(model.KapakGorsel))
                {
                    TempData["KurumKursMesaj"] = "Ana sayfa slider paketi için kapak görseli zorunludur.";
                    model.MevcutGaleriUrls = oncekiGaleri;
                    return View(model);
                }

                var kayitTaslakMiDuzenle = saveOdemeBekliyorDuzenle || model.TaslakMi;
                var kayitAktifDuzenle = saveOdemeBekliyorDuzenle ? false : model.Aktif;

                object yTopDuzenle = DBNull.Value;
                var yOdendiDuzenle = true;
                var ySliderHeroDuzenle = false;
                var ySonraTaslakDuzenle = model.TaslakMi;
                var ySonraAktifDuzenle = model.Aktif;
                if (yayinEkKolonHazirDuzenle)
                {
                    if (saveOdemeBekliyorDuzenle)
                    {
                        yTopDuzenle = toplamYayinTryDuzenle;
                        yOdendiDuzenle = false;
                        ySliderHeroDuzenle = opsiyonSliderDuzenle;
                        ySonraTaslakDuzenle = false;
                        ySonraAktifDuzenle = model.Aktif;
                    }
                    else
                    {
                        yOdendiDuzenle = true;
                        yTopDuzenle = DBNull.Value;
                        ySliderHeroDuzenle = false;
                        ySonraTaslakDuzenle = model.TaslakMi;
                        ySonraAktifDuzenle = model.Aktif;
                    }
                }

                SqlTransaction tran = null;
                try
                {
                    tran = conn.BeginTransaction();
                    var kursId = UpsertKursFromIlan(conn, tran, kurumId, model, mevcut.KursId, Session["UserId"] as int?);

                    var upd = @"
UPDATE dbo.Ilan
SET Slug=@slug, UrunId=@urunId, KursId=@kursId, Baslik=@baslik, KisaAciklama=@kisa, Aciklama=@aciklama, Fiyat=@fiyat, Kontenjan=@kontenjan,
    IlanBaslangicTarihi=@iban, IlanBitisTarihi=@ibit, IlanEkAciklama=@iek, KapakGorsel=@kapak, Online=@online, Aktif=@aktif, SatisTipi=@satisTipi,
    GuncellemeTarihi=GETUTCDATE()";
                    if (IlanTaslakMiKolonuVarMi(conn, tran)) upd += ", TaslakMi=@taslakMi";
                    if (IlanHemenAlFiyatKolonuVarMi(conn, tran)) upd += ", HemenAlFiyat=@hemenAlFiyat";
                    if (MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn, tran)) upd += ", MarketplaceCheckoutIzni=@mpIzni";
                    if (IlanYayinEkOdemeKolonlariVarMi(conn, tran))
                        upd += ", YayinEkUcretToplamTry=@yTop, YayinEkUcretOdendiMi=@yOdendi, YayinBekleyenSliderHero=@ySlider, YayinSonrasiTaslakMi=@ySonTaslak, YayinSonrasiAktif=@ySonAktif";
                    upd += " WHERE Id=@id AND KurumId=@kurumId";

                    using (var cmd = new SqlCommand(upd, conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.Parameters.AddWithValue("@kurumId", kurumId);
                        cmd.Parameters.AddWithValue("@slug", BuildUniqueIlanSlug(conn, model.Baslik, id, tran));
                        cmd.Parameters.AddWithValue("@urunId", model.UrunId);
                        cmd.Parameters.AddWithValue("@kursId", kursId);
                        cmd.Parameters.AddWithValue("@baslik", model.Baslik.Trim());
                        cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(model.KisaAciklama) ? (object)DBNull.Value : model.KisaAciklama.Trim());
                        cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(model.Aciklama) ? (object)DBNull.Value : model.Aciklama.Trim());
                        cmd.Parameters.AddWithValue("@fiyat", model.Fiyat.Value);
                        cmd.Parameters.AddWithValue("@kontenjan", model.Kontenjan.HasValue ? (object)model.Kontenjan.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iban", model.IlanBaslangicTarihi.HasValue ? (object)model.IlanBaslangicTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ibit", model.IlanBitisTarihi.HasValue ? (object)model.IlanBitisTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iek", string.IsNullOrWhiteSpace(model.IlanEkAciklama) ? (object)DBNull.Value : model.IlanEkAciklama.Trim());
                        cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(model.KapakGorsel) ? (object)DBNull.Value : model.KapakGorsel.Trim());
                        cmd.Parameters.AddWithValue("@online", model.Online);
                        cmd.Parameters.AddWithValue("@aktif", kayitAktifDuzenle);
                        cmd.Parameters.AddWithValue("@satisTipi", model.SatisTipi);
                        if (IlanTaslakMiKolonuVarMi(conn, tran)) cmd.Parameters.AddWithValue("@taslakMi", kayitTaslakMiDuzenle);
                        if (IlanHemenAlFiyatKolonuVarMi(conn, tran))
                        {
                            var hemUpd = isAuction && model.HemenAlFiyat.HasValue && model.HemenAlFiyat.Value > 0 ? (object)model.HemenAlFiyat.Value : DBNull.Value;
                            cmd.Parameters.AddWithValue("@hemenAlFiyat", hemUpd);
                        }
                        if (MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn, tran))
                            cmd.Parameters.AddWithValue("@mpIzni", model.MarketplaceCheckoutIzni);
                        if (IlanYayinEkOdemeKolonlariVarMi(conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@yTop", yTopDuzenle);
                            cmd.Parameters.AddWithValue("@yOdendi", yOdendiDuzenle);
                            cmd.Parameters.AddWithValue("@ySlider", ySliderHeroDuzenle);
                            cmd.Parameters.AddWithValue("@ySonTaslak", ySonraTaslakDuzenle);
                            cmd.Parameters.AddWithValue("@ySonAktif", ySonraAktifDuzenle);
                        }
                        cmd.ExecuteNonQuery();
                    }

                    if (kgVar && galeriDegisti)
                    {
                        using (var cmd = new SqlCommand("DELETE FROM dbo.KursGorsel WHERE KursId=@id", conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@id", kursId);
                            cmd.ExecuteNonQuery();
                        }
                        for (var i = 0; i < tumGaleriSirali.Count; i++)
                        {
                            using (var cmd = new SqlCommand("INSERT INTO dbo.KursGorsel (KursId, GorselUrl, Sira) VALUES (@kursId, @url, @sira)", conn, tran))
                            {
                                cmd.Parameters.AddWithValue("@kursId", kursId);
                                cmd.Parameters.AddWithValue("@url", tumGaleriSirali[i]);
                                cmd.Parameters.AddWithValue("@sira", i + 1);
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }

                    if (isAuction)
                    {
                        var mevcutAuction = AuctionRepository.GetEditSnapshot(conn, kursId, tran);
                        AuctionRepository.SaveOrUpdateAuction(conn, kursId, model.Baslik.Trim(), new AuctionEditSnapshot
                        {
                            AuctionId = mevcutAuction != null ? mevcutAuction.AuctionId : null,
                            Slug = mevcutAuction != null ? mevcutAuction.Slug : null,
                            BaslangicTarihi = model.AuctionBaslangicTarihi,
                            BitisTarihi = model.AuctionBitisTarihi,
                            AciklanmaTarihi = model.AuctionAciklanmaTarihi,
                            BaslangicTeklifTutari = model.AuctionBaslangicTeklifTutari ?? 0m,
                            MinimumArtisTutari = model.AuctionMinimumArtisTutari ?? 1m,
                            DepozitoTutari = model.AuctionDepozitoTutari ?? 0m,
                            KazananSayisi = Math.Max(1, model.AuctionKazananSayisi ?? 1),
                            SonDakikaPenceresiDakika = Math.Max(1, model.AuctionSonDakikaPenceresiDakika ?? 5),
                            UzatmaDakika = Math.Max(1, model.AuctionUzatmaDakika ?? 5),
                            MaksimumUzatmaSayisi = Math.Max(0, model.AuctionMaksimumUzatmaSayisi ?? 3)
                        }, Session["UserId"] as int?, tran);
                    }
                    else
                    {
                        AuctionRepository.DisableAuctionForCourse(conn, kursId, Session["UserId"] as int?, tran);
                    }

                    if (!model.TaslakMi)
                        SyncIlanReklamFromRequest(conn, tran, id, model.MarketplaceCheckoutIzni, opsiyonSliderDuzenle, ilanFiyatGunDuzenle);
                    AfterIlanKonumKaydi(conn, kurumId, model, tran);

                    // Ilan moderasyon: kritik alanlar (baslik/aciklama/kisaAciklama/kapakGorsel) degistiyse onaya geri al.
                    if (!model.TaslakMi && IlanOnayHelper.KolonlarHazirMi(conn, tran))
                    {
                        var eskiHash = IlanOnayHelper.GetIlanKritikAlanHash(conn, id, tran);
                        var yeniHash = IlanOnayHelper.KritikAlanHashHesapla(model.Baslik, model.Aciklama, model.KisaAciklama, model.KapakGorsel);
                        if (IlanOnayHelper.OnayGerekliMi(eskiHash, yeniHash))
                            IlanOnayHelper.IlanOnayBekletmeyeAl(conn, tran, id, yeniHash);
                    }

                    sonrakiOdemeDuzenle = saveOdemeBekliyorDuzenle;
                    tran.Commit();
                    tran = null;

                    foreach (var sanal in new HashSet<string>(galeridenSilinecekSanalYollar, StringComparer.OrdinalIgnoreCase))
                    {
                        if (!GorselSanalUrlDbdeKullaniliyorMu(conn, sanal))
                            SilUploadedSanalUrlWhitelist(sanal, "kurs");
                    }
                    if (!string.IsNullOrEmpty(eskiKapakDosyasiSil) && !GorselSanalUrlDbdeKullaniliyorMu(conn, eskiKapakDosyasiSil))
                        SilUploadedSanalUrlWhitelist(eskiKapakDosyasiSil, "kurs");
                }
                catch (Exception ex)
                {
                    if (tran != null)
                    {
                        try { tran.Rollback(); } catch { }
                        tran = null;
                    }
                    foreach (var p in fsRollback)
                        SilUploadedDosyaGuvenli(p);
                    TempData["KurumKursMesaj"] = "İlan güncellenemedi: " + ex.Message;
                    model.MevcutGaleriUrls = oncekiGaleri;
                    model.SatisTipiKilitli = !mevcut.TaslakMi;
                    if (model.SatisTipiKilitli)
                        model.SatisTipi = mevcut.SatisTipi;
                    PrepareKurumKonumFormViewBag(conn, GetHazirKurumKonum(conn, kurumId), model.KonumSehir, model.KonumIlce, model.KonumAdres, model.KonumEnlem, model.KonumBoylam, model.VarsayilanKonumuKaydet, true);
                    ViewBag.IlanYayinEkOdemeKolonu = IlanYayinEkOdemeKolonlariVarMi(conn);
                    ViewBag.SliderGunlukTry = SliderHeroGunlukUcretTry;
                    return View(model);
                }
            }
            if (sonrakiOdemeDuzenle)
            {
                TempData["KurumKursMesaj"] = "İlan güncellendi. Yayına almak için toplam tutari ödeyin.";
                return RedirectToAction("KurumIlanYayinOdeme", new { id });
            }
            TempData["KurumKursMesaj"] = "İlan güncellendi.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanPasifeAl(int id, string liste = null)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var wh = new StringBuilder("WHERE Id=@id AND KurumId=@kid AND Aktif=1");
                if (IlanSilindiMiKolonuVarMi(conn)) wh.Append(" AND ISNULL(SilindiMi,0)=0");
                if (IlanTaslakMiKolonuVarMi(conn)) wh.Append(" AND ISNULL(TaslakMi,0)=0");
                if (IlanOnayHelper.KolonlarHazirMi(conn)) wh.Append(" AND ISNULL(OnayDurumu,1)=1");
                if (IlanYayinEkOdemeKolonlariVarMi(conn))
                    wh.Append(" AND (ISNULL(YayinEkUcretToplamTry,0)=0 OR ISNULL(YayinEkUcretOdendiMi,1)=1)");
                wh.Append(" AND (IlanBitisTarihi IS NULL OR IlanBitisTarihi >= GETUTCDATE())");
                using (var cmd = new SqlCommand("UPDATE dbo.Ilan SET Aktif=0, GuncellemeTarihi=GETUTCDATE() " + wh, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    if (cmd.ExecuteNonQuery() == 0)
                    {
                        TempData["KurumKursMesaj"] = "İlan pasife alınamadı.";
                        return RedirectToKurumIlanListesi(liste);
                    }
                }
            }
            TempData["KurumKursMesaj"] = "İlan pasife alindi.";
            return RedirectToKurumIlanListesi(liste);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanAktifEt(int id, string liste = null)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var wh = new StringBuilder("WHERE Id=@id AND KurumId=@kid AND Aktif=0");
                if (IlanSilindiMiKolonuVarMi(conn)) wh.Append(" AND ISNULL(SilindiMi,0)=0");
                if (IlanTaslakMiKolonuVarMi(conn)) wh.Append(" AND ISNULL(TaslakMi,0)=0");
                if (IlanOnayHelper.KolonlarHazirMi(conn)) wh.Append(" AND ISNULL(OnayDurumu,1)=1");
                if (IlanYayinEkOdemeKolonlariVarMi(conn))
                    wh.Append(" AND (ISNULL(YayinEkUcretToplamTry,0)=0 OR ISNULL(YayinEkUcretOdendiMi,1)=1)");
                wh.Append(" AND (IlanBitisTarihi IS NULL OR IlanBitisTarihi >= GETUTCDATE())");
                using (var cmd = new SqlCommand("UPDATE dbo.Ilan SET Aktif=1, GuncellemeTarihi=GETUTCDATE() " + wh, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    if (cmd.ExecuteNonQuery() == 0)
                    {
                        TempData["KurumKursMesaj"] = "İlan aktif edilemedi. Yalnızca onaylanmış, ödemesi tamamlanmış ve süresi dolmamış pasif ilanlar tek tıkla aktif edilebilir; taslak veya onay bekleyen ilanlar için düzenleme ekranını kullanın.";
                        return RedirectToKurumIlanListesi(liste);
                    }
                }
            }
            TempData["KurumKursMesaj"] = "İlan aktif edildi.";
            return RedirectToKurumIlanListesi(liste);
        }

        private ActionResult RedirectToKurumIlanListesi(string liste)
        {
            if (string.Equals(liste, "taslak", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("KurumIlanlarimTaslak");
            if (string.Equals(liste, "gecmis", StringComparison.OrdinalIgnoreCase))
                return RedirectToAction("KurumIlanlarimGecmis");
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumIlanKaldir(int id)
        {
            var kurumId = (int)Session["KurumId"];
            bool silKolon;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                silKolon = IlanSilindiMiKolonuVarMi(conn);
                var sql = silKolon
                    ? @"UPDATE dbo.Ilan SET SilindiMi=1, Aktif=0, SilinmeTarihi=GETUTCDATE(), GuncellemeTarihi=GETUTCDATE()
                       WHERE Id=@id AND KurumId=@kid AND ISNULL(SilindiMi,0)=0"
                    : @"UPDATE dbo.Ilan SET Aktif=0, GuncellemeTarihi=GETUTCDATE() WHERE Id=@id AND KurumId=@kid";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@kid", kurumId);
                    if (cmd.ExecuteNonQuery() == 0) return HttpNotFound();
                }
            }
            TempData["KurumKursMesaj"] = silKolon ? "İlan kaldırildi." : "İlan pasife alindi (SilindiMi kolonu yok; 026 scriptini çalıştırin).";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        public ActionResult KurumUrunlerim()
        {
            TempData["KurumUrunMesaj"] = "Kurum ürün oluşturma kaldırıldı. Personelin izin verdiği ürünlerden ilan açabilirsiniz.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumUrunEkle()
        {
            return RedirectToAction("KurumIlanEkle");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumUrunEkle(string ad, string kisaAciklama, string aciklama, decimal? fiyat, bool? online, int? kategoriId,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, HttpPostedFileBase kapakGorsel)
        {
            TempData["KurumUrunMesaj"] = "Kurum ürün oluşturma kaldırıldı. Personel panelinden ürün yetkisi alın.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumUrunDuzenle(int id)
        {
            TempData["KurumUrunMesaj"] = "Kurum ürün düzenleme kaldırıldı. Yetkili personel ile iletişime geçin.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumUrunDuzenle(int id, string ad, string kisaAciklama, string aciklama, decimal? fiyat, bool? online, int? kategoriId,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, bool? aktif, HttpPostedFileBase kapakGorsel)
        {
            TempData["KurumUrunMesaj"] = "Kurum ürün düzenleme kaldırıldı. Personel panelinden ürün yetkisi alın.";
            return RedirectToAction("KurumIlanlarim");
        }

        [AuthorizeKurum]
        public ActionResult KurumKursDetay(int id)
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var model = new KurumKursDetayViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kurs = GetKursDetayForKurum(conn, id, kurumId, kurumUserId);
                if (kurs == null) return HttpNotFound();
                model.Kurs = kurs;
                using (var cmd = new SqlCommand(@"SELECT ko.Id, ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi,
ISNULL(p.Ad + N' ' + p.Soyad, N'—') AS IslemYapan
FROM dbo.KursYayinOnayi ko
LEFT JOIN dbo.Kullanici p ON p.Id = ko.IslemYapanKullaniciId
WHERE ko.KursId = @kid
ORDER BY ko.TalepTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.OnayGecmisi.Add(new KurumKursOnaySatirModel
                            {
                                Id = r.GetInt32(0),
                                Durum = r.GetByte(1),
                                Aciklama = r.IsDBNull(2) ? null : r.GetString(2),
                                TalepTarihi = r.GetDateTime(3),
                                IslemTarihi = r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4),
                                IslemYapanAd = r.GetString(5)
                            });
                        }
                    }
                }
            }
            var son = model.OnayGecmisi.FirstOrDefault();
            model.BekleyenTalepVar = son != null && son.Durum == 0;
            model.YenidenTalepGoster = son != null && son.Durum == 2 && !model.BekleyenTalepVar;
            return View(model);
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKursDuzenle(int id)
        {
            if (Request != null && string.Equals(Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                TempData["KurumKursMesaj"] = "Eski kurs düzenleme akisi kapatildi. Yeni ılan akisini kullanin.";
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    if (UrunIlanV2TablolariVarMi(conn))
                    {
                        var kurumIdYeni = (int)Session["KurumId"];
                        var ilan = GetIlanlarForKurum(conn, kurumIdYeni).FirstOrDefault(x => x.KursId == id);
                        if (ilan != null) return RedirectToAction("KurumIlanDuzenle", new { id = ilan.Id });
                    }
                }
                return RedirectToAction("KurumIlanlarim");
            }

            var kurumId = (int)Session["KurumId"];
            KurumKursDuzenleViewModel model;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model = BuildKurumKursDuzenleModel(conn, id, kurumId);
                if (model == null) return HttpNotFound();
                var kategoriler = new List<KategoriItem>();
                using (var cmd = new SqlCommand("SELECT Id, Ad, UstKategoriId, Sira FROM dbo.Kategori ORDER BY UstKategoriId, Sira", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        kategoriler.Add(new KategoriItem { Id = r.GetInt32(0), Ad = r.GetString(1), UstKategoriId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2), Sira = r.GetInt32(3) });
                }
                ViewBag.Kategoriler = kategoriler;
                string kurumAd = null;
                using (var cmd = new SqlCommand("SELECT Ad FROM dbo.Kurum WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    var obj = cmd.ExecuteScalar();
                    if (obj != null) kurumAd = obj.ToString();
                }
                ViewBag.KurumAd = kurumAd ?? "Kurum";
                ViewBag.AcikArtirmaHazir = true;
                ViewBag.KurumUrunler = GetUrunlerForKurum(conn, kurumId);
                HazirKurumKonumViewBagAta(GetHazirKurumKonum(conn, kurumId));
            }
            return View(model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursDuzenle(int id, string ad, string kisaAciklama, string aciklama, decimal? fiyat, int[] kategoriIds, bool? online,
            bool? acikArtirmaKursu, string acikArtirmaBaslangic, string acikArtirmaBitis, string acikArtirmaAciklanma,
            decimal? acikArtirmaBaslangicTeklif, decimal? acikArtirmaMinimumArtis, decimal? acikArtirmaDepozito, int? acikArtirmaKazananSayisi,
            int? acikArtirmaSonDakikaPenceresiDakika, int? acikArtirmaUzatmaDakika, int? acikArtirmaMaksimumUzatmaSayisi,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, bool? varsayilanKonumuKaydet,
            HttpPostedFileBase kapakGorsel, HttpPostedFileBase gorsel1, HttpPostedFileBase gorsel2, HttpPostedFileBase gorsel3, HttpPostedFileBase gorsel4, HttpPostedFileBase gorsel5)
        {
            if (Request != null && string.Equals(Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                TempData["KurumKursMesaj"] = "Eski kurs düzenleme akisi kapatildi. Yeni ılan akisini kullanin.";
                return RedirectToAction("KurumIlanlarim");
            }

            var kurumId = (int)Session["KurumId"];
            var isAuction = ResolveAuctionSelection(acikArtirmaKursu);
            var urunId = ParseNullableInt(Request.Form["urunId"]);
            var kontenjan = ParseNullableInt(Request.Form["kontenjan"]);
            var ilanBaslangic = ParseDateTimeInput(Request.Form["ilanBaslangicTarihi"]);
            var ilanBitis = ParseDateTimeInput(Request.Form["ilanBitisTarihi"]);
            var ilanEkAciklama = Request.Form["ilanEkAciklama"];
            if (string.IsNullOrWhiteSpace(ad) || (!isAuction && !fiyat.HasValue))
            {
                return ReturnKurumKursDuzenleView(
                    id,
                    isAuction
                        ? "Kurs adı zorunludur. Acik artirma kursunda baslangic teklif tutari kullanilir."
                        : "Kurs adı ve fiyat zorunludur.",
                    ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                    acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                    acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                    acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                    konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
            }

            var isOnline = online != false;
            var auctionBaslangic = ParseDateTimeInput(acikArtirmaBaslangic);
            var auctionBitis = ParseDateTimeInput(acikArtirmaBitis);
            var auctionAciklanma = ParseDateTimeInput(acikArtirmaAciklanma);
            var effectivePrice = isAuction
                ? Math.Max(0, acikArtirmaBaslangicTeklif ?? fiyat ?? 0)
                : (fiyat ?? 0);

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var row = GetKursDuzenlemeRow(conn, id, kurumId);
                if (row == null) return HttpNotFound();
                var kursSlugHazir = KursSlugKolonuVarMi(conn);
                var normalizedKategoriIds = NormalizeKategoriIds(conn, kategoriIds);
                var anaKategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, row.KategoriId);
                if (urunId.HasValue && KurumUrunTablolariVarMi(conn))
                {
                    var seciliUrun = GetUrunlerForKurum(conn, kurumId).FirstOrDefault(x => x.Id == urunId.Value && x.Aktif);
                    if (seciliUrun != null)
                    {
                        if (string.IsNullOrWhiteSpace(ad)) ad = seciliUrun.Ad;
                        if (string.IsNullOrWhiteSpace(kisaAciklama)) kisaAciklama = seciliUrun.KisaAciklama;
                        if (string.IsNullOrWhiteSpace(aciklama)) aciklama = seciliUrun.Aciklama;
                        if (!fiyat.HasValue && seciliUrun.Fiyat.HasValue) fiyat = seciliUrun.Fiyat.Value;
                        if (!online.HasValue) online = seciliUrun.Online;
                        if ((!kategoriIds?.Any() ?? true) && seciliUrun.KategoriId.HasValue)
                        {
                            kategoriIds = new[] { seciliUrun.KategoriId.Value };
                            normalizedKategoriIds = NormalizeKategoriIds(conn, kategoriIds);
                            anaKategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, row.KategoriId);
                        }
                    }
                }

                var konumK = KursKonumKolonlariVarMi(conn);
                if (!isOnline && konumK && string.IsNullOrWhiteSpace(konumSehir))
                {
                    return ReturnKurumKursDuzenleView(
                        id,
                        "Örgün kurslar için il (şehir) bilgisi zorunludur.",
                        ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                        acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                        acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                        acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                        konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                }
                if (isAuction)
                {
                    if (!AuctionRepository.AcikArtirmaTablolariHazir(conn) || !AuctionRepository.KursSatisTipiKolonuVarMi(conn))
                    {
                        return ReturnKurumKursDuzenleView(
                            id,
                            "Acik artirma modulu icin App_Data/021_Acik_Artirma_Sistemi.sql betigini calistirin.",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                    if (!auctionBaslangic.HasValue || !auctionBitis.HasValue || !acikArtirmaBaslangicTeklif.HasValue || !acikArtirmaMinimumArtis.HasValue || !acikArtirmaDepozito.HasValue)
                    {
                        return ReturnKurumKursDuzenleView(
                            id,
                            "Acik artirma kursu icin tarih, baslangic teklif, minimum artis ve depozito zorunludur.",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                }

                var kapakHatasi = GorselDogrulamaHatasi(kapakGorsel, "Kapak görseli");
                if (kapakHatasi != null)
                {
                    return ReturnKurumKursDuzenleView(
                        id,
                        kapakHatasi,
                        ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                        acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                        acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                        acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                        konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                }
                var galeriDosyalari = new[] { gorsel1, gorsel2, gorsel3, gorsel4, gorsel5 };
                for (var galeriIndex = 0; galeriIndex < galeriDosyalari.Length; galeriIndex++)
                {
                    var galeriHatasi = GorselDogrulamaHatasi(galeriDosyalari[galeriIndex], "Ek görsel " + (galeriIndex + 1));
                    if (galeriHatasi != null)
                    {
                        return ReturnKurumKursDuzenleView(
                            id,
                            galeriHatasi,
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                }

                var kapakYol = row.KapakGorsel;
                if (kapakGorsel != null && kapakGorsel.ContentLength > 0)
                {
                    var y = DosyaKaydet(kapakGorsel, "kurs");
                    if (y == null)
                    {
                        return ReturnKurumKursDuzenleView(
                            id,
                            "Kapak görseli geçerli bir resim dosyası olmalıdır (jpg, png, gif).",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                    kapakYol = y;
                }
                var wasAktif = row.Aktif;
                var pendingVar = SonYayinTalebiBeklemedeMi(conn, id);

                var en = ParseKoordinat(konumEnlem);
                var boy = ParseKoordinat(konumBoylam);
                object ks = isOnline || !konumK ? DBNull.Value : (object)konumSehir.Trim();
                object ki = isOnline || !konumK || string.IsNullOrWhiteSpace(konumIlce) ? DBNull.Value : (object)konumIlce.Trim();
                object ka = isOnline || !konumK || string.IsNullOrWhiteSpace(konumAdres) ? DBNull.Value : (object)konumAdres.Trim();
                object ke = isOnline || !konumK || !en.HasValue ? DBNull.Value : (object)en.Value;
                object kb = isOnline || !konumK || !boy.HasValue ? DBNull.Value : (object)boy.Value;
                var kursSlug = kursSlugHazir ? BuildUniqueKursSlug(conn, ad, id) : null;

                var kursSatisTipiHazir = AuctionRepository.KursSatisTipiKolonuVarMi(conn);
                var ilanK = KursIlanKolonlariVarMi(conn);
                var urunK = KurumUrunTablolariVarMi(conn);
                var updSql = konumK
                    ? @"UPDATE dbo.Kurs SET Ad=@ad, KisaAciklama=@kisa, Aciklama=@aciklama, Fiyat=@fiyat, KategoriId=@kat, Online=@online, KapakGorsel=@kapak" +
                        (urunK ? ", UrunId=@urunId" : "") +
                        (ilanK ? ", Kontenjan=@kontenjan, IlanBaslangicTarihi=@ilanBaslangic, IlanBitisTarihi=@ilanBitis, IlanEkAciklama=@ilanEkAciklama" : "") +
                        (kursSatisTipiHazir ? ", SatisTipi=@satisTipi" : "") +
                        (kursSlugHazir ? ", Slug=@slug" : "") + @",
                        KonumSehir=@konumSehir, KonumIlce=@konumIlce, KonumAdres=@konumAdres, KonumEnlem=@konumEnlem, KonumBoylam=@konumBoylam,
                        GuncellemeTarihi=GETUTCDATE() WHERE Id=@id AND KurumId=@kurumId"
                    : @"UPDATE dbo.Kurs SET Ad=@ad, KisaAciklama=@kisa, Aciklama=@aciklama, Fiyat=@fiyat, KategoriId=@kat, Online=@online, KapakGorsel=@kapak" +
                        (urunK ? ", UrunId=@urunId" : "") +
                        (ilanK ? ", Kontenjan=@kontenjan, IlanBaslangicTarihi=@ilanBaslangic, IlanBitisTarihi=@ilanBitis, IlanEkAciklama=@ilanEkAciklama" : "") +
                        (kursSatisTipiHazir ? ", SatisTipi=@satisTipi" : "") +
                        (kursSlugHazir ? ", Slug=@slug" : "") + @", GuncellemeTarihi=GETUTCDATE() WHERE Id=@id AND KurumId=@kurumId";

                using (var cmd = new SqlCommand(updSql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(kisaAciklama) ? (object)DBNull.Value : kisaAciklama.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    cmd.Parameters.AddWithValue("@fiyat", effectivePrice);
                    cmd.Parameters.AddWithValue("@kat", anaKategoriId);
                    cmd.Parameters.AddWithValue("@online", isOnline);
                    if (urunK) cmd.Parameters.AddWithValue("@urunId", urunId.HasValue ? (object)urunId.Value : DBNull.Value);
                    if (ilanK)
                    {
                        cmd.Parameters.AddWithValue("@kontenjan", kontenjan.HasValue ? (object)kontenjan.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanBaslangic", ilanBaslangic.HasValue ? (object)ilanBaslangic.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanBitis", ilanBitis.HasValue ? (object)ilanBitis.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanEkAciklama", string.IsNullOrWhiteSpace(ilanEkAciklama) ? (object)DBNull.Value : ilanEkAciklama.Trim());
                    }
                    if (kursSatisTipiHazir) cmd.Parameters.AddWithValue("@satisTipi", isAuction ? AuctionHelper.SatisTipiAcikArtirma : AuctionHelper.SatisTipiNormal);
                    if (kursSlugHazir) cmd.Parameters.AddWithValue("@slug", kursSlug);
                    cmd.Parameters.AddWithValue("@kapak", kapakYol ?? (object)DBNull.Value);
                    if (konumK)
                    {
                        cmd.Parameters.AddWithValue("@konumSehir", ks);
                        cmd.Parameters.AddWithValue("@konumIlce", ki);
                        cmd.Parameters.AddWithValue("@konumAdres", ka);
                        cmd.Parameters.AddWithValue("@konumEnlem", ke);
                        cmd.Parameters.AddWithValue("@konumBoylam", kb);
                    }
                    cmd.ExecuteNonQuery();
                }
                if (isAuction)
                {
                    var mevcutAuction = AuctionRepository.GetEditSnapshot(conn, id);
                    AuctionRepository.SaveOrUpdateAuction(conn, id, ad.Trim(), new AuctionEditSnapshot
                    {
                        AuctionId = mevcutAuction != null ? mevcutAuction.AuctionId : null,
                        Slug = mevcutAuction != null ? mevcutAuction.Slug : null,
                        BaslangicTarihi = auctionBaslangic,
                        BitisTarihi = auctionBitis,
                        AciklanmaTarihi = auctionAciklanma,
                        BaslangicTeklifTutari = acikArtirmaBaslangicTeklif ?? 0,
                        MinimumArtisTutari = acikArtirmaMinimumArtis ?? 1,
                        DepozitoTutari = acikArtirmaDepozito ?? 0,
                        KazananSayisi = Math.Max(1, acikArtirmaKazananSayisi ?? 1),
                        SonDakikaPenceresiDakika = Math.Max(1, acikArtirmaSonDakikaPenceresiDakika ?? 5),
                        UzatmaDakika = Math.Max(1, acikArtirmaUzatmaDakika ?? 5),
                        MaksimumUzatmaSayisi = Math.Max(0, acikArtirmaMaksimumUzatmaSayisi ?? 3)
                    }, Session["UserId"] as int?);
                }
                else
                {
                    AuctionRepository.DisableAuctionForCourse(conn, id, Session["UserId"] as int?);
                }

                using (var cmd = new SqlCommand("DELETE FROM dbo.KursKategori WHERE KursId=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
                if (normalizedKategoriIds.Count > 0)
                {
                    foreach (var kid in normalizedKategoriIds)
                    {
                        using (var cmd = new SqlCommand("INSERT INTO dbo.KursKategori (KursId, KategoriId) VALUES (@kursId, @kategoriId)", conn))
                        {
                            cmd.Parameters.AddWithValue("@kursId", id);
                            cmd.Parameters.AddWithValue("@kategoriId", kid);
                            try { cmd.ExecuteNonQuery(); } catch { }
                        }
                    }
                }
                var galeriDosyalar = galeriDosyalari.Where(f => f != null && f.ContentLength > 0).ToArray();
                if (galeriDosyalar.Length > 0)
                {
                    using (var cmd = new SqlCommand("DELETE FROM dbo.KursGorsel WHERE KursId=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    for (var i = 0; i < galeriDosyalar.Length; i++)
                    {
                        var yol = DosyaKaydet(galeriDosyalar[i], "kurs");
                        if (yol == null) continue;
                        using (var cmd = new SqlCommand("INSERT INTO dbo.KursGorsel (KursId, GorselUrl, Sira) VALUES (@kursId, @url, @sira)", conn))
                        {
                            cmd.Parameters.AddWithValue("@kursId", id);
                            cmd.Parameters.AddWithValue("@url", yol);
                            cmd.Parameters.AddWithValue("@sira", i + 1);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                if (!isOnline && varsayilanKonumuKaydet == true && !string.IsNullOrWhiteSpace(konumSehir))
                {
                    HazirKurumKonumKaydet(conn, kurumId, konumSehir, konumIlce, konumAdres, en, boy);
                }

                if (wasAktif)
                {
                    using (var cmd = new SqlCommand("UPDATE dbo.Kurs SET Aktif=0 WHERE Id=@id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SqlCommand("INSERT INTO dbo.KursYayinOnayi (KursId, Durum, Aciklama) VALUES (@kursId, 0, @aciklama)", conn))
                    {
                        cmd.Parameters.AddWithValue("@kursId", id);
                        cmd.Parameters.AddWithValue("@aciklama", isAuction ? "Yayindaki acik artirma kursu guncellendi; yeniden onay talebi." : "Yayındaki kurs güncellendi; yeniden onay talebi.");
                        cmd.ExecuteNonQuery();
                    }
                    TempData["KurumKursMesaj"] = isAuction
                        ? "Acik artirma kursu guncellendi. Yayın güvenliği için vitrinden kaldırıldı ve personel onayına gönderildi."
                        : "Kurs güncellendi. Yayın güvenliği için kurs vitrinden kaldırıldı ve personel onayına gönderildi.";
                }
                else if (!pendingVar)
                {
                    TempData["KurumKursMesaj"] = isAuction
                        ? "Acik artirma kursu guncellendi. Yayın için yeniden yayın talebi gönderebilirsiniz."
                        : "Kurs güncellendi. Yayın için «Yeniden yayın talebi» gönderebilirsiniz.";
                }
                else
                {
                    TempData["KurumKursMesaj"] = isAuction
                        ? "Acik artirma kursu guncellendi. Mevcut onay talebiniz sırada."
                        : "Kurs güncellendi. Mevcut onay talebiniz sırada.";
                }
            }

            return RedirectToAction("KurumKursDetay", new { id });
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursYayinTalepEt(int id)
        {
            var kurumId = (int)Session["KurumId"];
            var arsivdenCikti = false;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var row = GetKursDuzenlemeRow(conn, id, kurumId);
                if (row == null) return HttpNotFound();
                if (SonYayinTalebiBeklemedeMi(conn, id))
                {
                    TempData["KurumKursMesaj"] = "Bu kurs için zaten bekleyen bir yayın talebi var.";
                    return RedirectToAction("KurumKursDetay", new { id });
                }
                if (row.ArsivlendiMi && KursArsivKolonlariVarMi(conn))
                {
                    arsivdenCikti = true;
                    using (var cmd = new SqlCommand("UPDATE dbo.Kurs SET ArsivlendiMi = 0, ArsivTarihi = NULL, GuncellemeTarihi = GETUTCDATE() WHERE Id=@id AND KurumId=@kurumId", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.Parameters.AddWithValue("@kurumId", kurumId);
                        cmd.ExecuteNonQuery();
                    }
                }
                using (var cmd = new SqlCommand("INSERT INTO dbo.KursYayinOnayi (KursId, Durum, Aciklama) VALUES (@kursId, 0, @aciklama)", conn))
                {
                    cmd.Parameters.AddWithValue("@kursId", id);
                    cmd.Parameters.AddWithValue("@aciklama", arsivdenCikti ? "Arsivden cikarilan kurs icin yeniden yayin talebi gonderildi." : "Kurum yeniden yayın talebi gönderdi.");
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["KurumKursMesaj"] = arsivdenCikti
                ? "Kurs arsivden çıkarıldı ve yayın talebiniz personel incelemesine gonderildi."
                : "Yayın talebiniz personel incelemesine gönderildi.";
            return RedirectToAction("KurumKursDetay", new { id });
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursArsiveTasi(int id)
        {
            var kurumId = (int)Session["KurumId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursArsivKolonlariVarMi(conn))
                {
                    TempData["KurumKursMesaj"] = "Arsiv modülü için App_Data/019_Kurs_Arsiv_Slug.sql betiğini çalıştırin.";
                    return RedirectToAction("KurumKursDetay", new { id });
                }

                var row = GetKursDuzenlemeRow(conn, id, kurumId);
                if (row == null) return HttpNotFound();
                if (row.ArsivlendiMi)
                {
                    TempData["KurumKursMesaj"] = "Bu kurs zaten eski kurslar arsivinde.";
                    return RedirectToAction("KurumKursDetay", new { id });
                }

                int ogrenciSayisi;
                using (var countCmd = new SqlCommand("SELECT COUNT(1) FROM dbo.OgrenciKurs WHERE KursId = @id", conn))
                {
                    countCmd.Parameters.AddWithValue("@id", id);
                    ogrenciSayisi = Convert.ToInt32(countCmd.ExecuteScalar() ?? 0);
                }

                using (var cmd = new SqlCommand(@"UPDATE dbo.Kurs
SET Aktif = 0,
    ArsivlendiMi = 1,
    ArsivTarihi = GETUTCDATE(),
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id AND KurumId = @kurumId", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    if (cmd.ExecuteNonQuery() == 0) return HttpNotFound();
                }
                AuctionRepository.DisableAuctionForCourse(conn, id, Session["UserId"] as int?);

                TempData["KurumKursMesaj"] = ogrenciSayisi > 0
                    ? "Kurs silinmedi; öğrenci geçmişi korunsun diye eski kurslar arsivine tasindi."
                    : "Kurs eski kurslar arsivine taşındı.";
            }

            return RedirectToAction("KurumKurslarim");
        }

        [AuthorizeKurum]
        public ActionResult KurumKursOgrencileri(int id)
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var model = new KurumKursOgrencileriViewModel { KursId = id };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.MesajTablosuHazir = MesajlasmaAltyapisiHazir(conn);
                var kurs = GetKursDetayForKurum(conn, id, kurumId);
                if (kurs == null) return HttpNotFound();
                model.KursAd = kurs.Ad;
                using (var cmd = new SqlCommand(@"
SELECT ok.KullaniciId, u.Ad, u.Soyad, u.Email, u.Telefon, ok.SatinAlmaTarihi
FROM dbo.OgrenciKurs ok
INNER JOIN dbo.Kullanici u ON u.Id = ok.KullaniciId
WHERE ok.KursId = @kid
ORDER BY ok.SatinAlmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", id);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Ogrenciler.Add(new KurumKursOgrenciSatiriModel
                            {
                                KullaniciId = r.GetInt32(0),
                                Ad = r.GetString(1),
                                Soyad = r.GetString(2),
                                Email = r.IsDBNull(3) ? null : r.GetString(3),
                                Telefon = r.IsDBNull(4) ? null : r.GetString(4),
                                SatinAlmaTarihi = r.GetDateTime(5)
                            });
                        }
                    }
                }
                if (model.MesajTablosuHazir)
                {
                    foreach (var s in model.Ogrenciler)
                        s.OkunmamisKurumaMesaj = OkunmamisKurumOgrenciMesajSayisi(conn, kurumId, s.KullaniciId, kurumUserId);
                }
            }
            return View(model);
        }

        [AuthorizeKurum]
        public ActionResult KurumKursOgrenciSohbet(int kursId, int ogrenciId)
        {
            return RedirectToAction("KurumOgrenciSohbet", new { ogrenciId });
        }

        [AuthorizeKurum]
        public ActionResult KurumOgrenciSohbet(int ogrenciId)
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            var model = new KursOgrenciSohbetViewModel
            {
                KurumId = kurumId,
                DigerKullaniciId = ogrenciId,
                KurumTarafi = true,
                MesajTablosuHazir = false,
                OturumKullaniciId = kurumUserId
            };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!OgrenciKullanicisiMi(conn, ogrenciId)) return HttpNotFound();
                DoldurKurumBilgi(conn, kurumId, model);
                DoldurDigerTarafProfil(conn, ogrenciId, model);
                model.MesajTablosuHazir = MesajlasmaAltyapisiHazir(conn);
                if (!model.MesajTablosuHazir) return View("KursOgrenciSohbet", model);

                BirlesikKurumOgrenciMesajlariYukle(conn, kurumId, kurumUserId, ogrenciId, model);
                BirlesikMesajlariOkunduKurum(conn, kurumId, ogrenciId, kurumUserId);
            }
            return View("KursOgrenciSohbet", model);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursOgrenciSohbet(int kursId, int ogrenciId, string icerik)
        {
            return KurumOgrenciSohbet(ogrenciId, icerik);
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumOgrenciSohbet(int ogrenciId, string icerik)
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            icerik = icerik?.Trim() ?? "";
            if (icerik.Length > 2000)
            {
                TempData["KurumKursMesaj"] = "Mesaj en fazla 2000 karakter olabilir.";
                return RedirectToAction("KurumOgrenciSohbet", new { ogrenciId });
            }
            if (string.IsNullOrWhiteSpace(icerik))
            {
                TempData["KurumKursMesaj"] = "Mesaj boş olamaz.";
                return RedirectToAction("KurumOgrenciSohbet", new { ogrenciId });
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumOgrenciMesajTablosuVarMi(conn))
                {
                    TempData["KurumKursMesaj"] = "Mesajlaşma için veritabanında App_Data/034_Kurum_Ogrenci_Mesaj.sql betiğini çalıştırın.";
                    return RedirectToAction("KurumOgrenciSohbet", new { ogrenciId });
                }
                if (!OgrenciKullanicisiMi(conn, ogrenciId)) return HttpNotFound();
                if (!KullaniciKurumKullanicisiMi(conn, kurumUserId, kurumId)) return HttpNotFound();
                KurumOgrenciMesajEkle(conn, kurumId, kurumUserId, ogrenciId, icerik, null);
            }
            return RedirectToAction("KurumOgrenciSohbet", new { ogrenciId });
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult OgrenciKursMesajlar(int kursId)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                int kurumId;
                using (var cmd = new SqlCommand("SELECT KurumId FROM dbo.Kurs WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kursId);
                    var o = cmd.ExecuteScalar();
                    if (o == null) return HttpNotFound();
                    kurumId = Convert.ToInt32(o);
                }
                return RedirectToAction("OgrenciKurumMesajlar", new { kurumId, kursId });
            }
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciKursMesajlar(int kursId, string icerik)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                int kurumId;
                using (var cmd = new SqlCommand("SELECT KurumId FROM dbo.Kurs WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kursId);
                    var o = cmd.ExecuteScalar();
                    if (o == null) return HttpNotFound();
                    kurumId = Convert.ToInt32(o);
                }
                return OgrenciKurumMesajlar(kurumId, kursId, icerik);
            }
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult OgrenciKurumMesajlar(int kurumId, int? kursId = null)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var ogrenciId = (int)Session["UserId"];
            var model = new KursOgrenciSohbetViewModel
            {
                KurumId = kurumId,
                KaynakKursId = kursId,
                KurumTarafi = false,
                MesajTablosuHazir = false,
                OturumKullaniciId = ogrenciId
            };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumMesajlasmaAcikMi(conn, kurumId)) return HttpNotFound();
                model.MesajTablosuHazir = MesajlasmaAltyapisiHazir(conn);
                DoldurKurumBilgi(conn, kurumId, model);
                if (kursId.HasValue)
                {
                    if (!KursKurumaAitMi(conn, kursId.Value, kurumId)) return HttpNotFound();
                    model.KursId = kursId.Value;
                    DoldurKursAd(conn, kursId.Value, model);
                    model.KaynakKursAd = model.KursAd;
                }
                if (!model.MesajTablosuHazir) return View("KursOgrenciSohbet", model);

                var hedefKurumKullanici = GetKurumIletisimKullaniciIdByKurum(conn, kurumId);
                if (!hedefKurumKullanici.HasValue)
                {
                    TempData["OgrenciMesaj"] = "Bu kurum için iletişim hesabı tanımlı değil.";
                    return RedirectToAction("Index", "Home");
                }
                model.DigerKullaniciId = hedefKurumKullanici.Value;
                DoldurDigerTarafProfil(conn, hedefKurumKullanici.Value, model);
                BirlesikKurumOgrenciMesajlariYukle(conn, kurumId, ogrenciId, model.DigerKullaniciId, model);
                BirlesikMesajlariOkunduOgrenci(conn, kurumId, ogrenciId);
            }
            return View("KursOgrenciSohbet", model);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciKurumMesajlar(int kurumId, int? kursId, string icerik)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var ogrenciId = (int)Session["UserId"];
            icerik = icerik?.Trim() ?? "";
            if (icerik.Length > 2000)
            {
                TempData["OgrenciMesaj"] = "Mesaj en fazla 2000 karakter olabilir.";
                return RedirectToAction("OgrenciKurumMesajlar", new { kurumId, kursId });
            }
            if (string.IsNullOrWhiteSpace(icerik))
            {
                TempData["OgrenciMesaj"] = "Mesaj boş olamaz.";
                return RedirectToAction("OgrenciKurumMesajlar", new { kurumId, kursId });
            }
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumOgrenciMesajTablosuVarMi(conn))
                {
                    TempData["OgrenciMesaj"] = "Mesajlaşma henüz etkin değil. Yönetici App_Data/034_Kurum_Ogrenci_Mesaj.sql betiğini çalıştırmalı.";
                    return RedirectToAction("OgrenciKurumMesajlar", new { kurumId, kursId });
                }
                if (!KurumMesajlasmaAcikMi(conn, kurumId)) return HttpNotFound();
                if (kursId.HasValue && !KursKurumaAitMi(conn, kursId.Value, kurumId)) return HttpNotFound();
                var hedef = GetKurumIletisimKullaniciIdByKurum(conn, kurumId);
                if (!hedef.HasValue) return RedirectToAction("Index", "Home");
                KurumOgrenciMesajEkle(conn, kurumId, ogrenciId, hedef.Value, icerik, kursId);
            }
            return RedirectToAction("OgrenciKurumMesajlar", new { kurumId, kursId });
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumKursEkle(int? urunId = null)
        {
            if (Request != null && string.Equals(Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                TempData["KurumKursMesaj"] = "Eski kurs oluşturma akışı kapatıldı. Yeni ilan akışını kullanın.";
                return RedirectToAction("KurumIlanEkle");
            }

            Response.ContentType = "text/html; charset=utf-8";
            Response.ContentEncoding = Encoding.UTF8;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                PopulateKurumKursFormViewBag(conn, Session["KurumId"] as int?);
                if (urunId.HasValue && KurumUrunTablolariVarMi(conn))
                {
                    var urun = GetUrunlerForKurum(conn, (int)Session["KurumId"]).FirstOrDefault(x => x.Id == urunId.Value && x.Aktif);
                    if (urun != null)
                    {
                        ViewBag.FormUrunId = urun.Id;
                        ViewBag.FormAd = urun.Ad;
                        ViewBag.FormKisaAciklama = urun.KisaAciklama;
                        ViewBag.FormAciklama = urun.Aciklama;
                        ViewBag.FormFiyat = urun.Fiyat;
                        ViewBag.FormOnline = urun.Online;
                    }
                }
            }
            if (ViewBag.FormOnline == null) ViewBag.FormOnline = true;
            ViewBag.FormAcikArtirmaMi = false;
            ViewBag.FormKategoriIds = new List<int>();
            return View();
        }

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursEkle(string ad, string kisaAciklama, string aciklama, decimal? fiyat, int[] kategoriIds, bool? online,
            bool? acikArtirmaKursu, string acikArtirmaBaslangic, string acikArtirmaBitis, string acikArtirmaAciklanma,
            decimal? acikArtirmaBaslangicTeklif, decimal? acikArtirmaMinimumArtis, decimal? acikArtirmaDepozito, int? acikArtirmaKazananSayisi,
            int? acikArtirmaSonDakikaPenceresiDakika, int? acikArtirmaUzatmaDakika, int? acikArtirmaMaksimumUzatmaSayisi,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, bool? varsayilanKonumuKaydet,
            HttpPostedFileBase kapakGorsel, HttpPostedFileBase gorsel1, HttpPostedFileBase gorsel2, HttpPostedFileBase gorsel3, HttpPostedFileBase gorsel4, HttpPostedFileBase gorsel5)
        {
            if (Request != null && string.Equals(Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                TempData["KurumKursMesaj"] = "Eski kurs oluşturma akisi kapatildi. Yeni ılan akisini kullanin.";
                return RedirectToAction("KurumIlanEkle");
            }

            var isAuction = ResolveAuctionSelection(acikArtirmaKursu);
            var urunId = ParseNullableInt(Request.Form["urunId"]);
            var kontenjan = ParseNullableInt(Request.Form["kontenjan"]);
            var ilanBaslangic = ParseDateTimeInput(Request.Form["ilanBaslangicTarihi"]);
            var ilanBitis = ParseDateTimeInput(Request.Form["ilanBitisTarihi"]);
            var ilanEkAciklama = Request.Form["ilanEkAciklama"];
            if (string.IsNullOrWhiteSpace(ad) || (!isAuction && !fiyat.HasValue))
            {
                return ReturnKurumKursEkleView(
                    isAuction
                        ? "Kurs adı zorunludur. Acik artirma kursunda baslangic teklif tutari kullanilir."
                        : "Kurs adı ve fiyat zorunludur.",
                    ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                    acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                    acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                    acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                    konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
            }

            var isOnline = online != false;
            var auctionBaslangic = ParseDateTimeInput(acikArtirmaBaslangic);
            var auctionBitis = ParseDateTimeInput(acikArtirmaBitis);
            var auctionAciklanma = ParseDateTimeInput(acikArtirmaAciklanma);
            var effectivePrice = isAuction
                ? Math.Max(0, acikArtirmaBaslangicTeklif ?? fiyat ?? 0)
                : (fiyat ?? 0);

            int kursId;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var normalizedKategoriIds = NormalizeKategoriIds(conn, kategoriIds);
                var anaKategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, 1);
                if (urunId.HasValue && KurumUrunTablolariVarMi(conn))
                {
                    var seciliUrun = GetUrunlerForKurum(conn, (int)Session["KurumId"]).FirstOrDefault(x => x.Id == urunId.Value && x.Aktif);
                    if (seciliUrun != null)
                    {
                        if (string.IsNullOrWhiteSpace(ad)) ad = seciliUrun.Ad;
                        if (string.IsNullOrWhiteSpace(kisaAciklama)) kisaAciklama = seciliUrun.KisaAciklama;
                        if (string.IsNullOrWhiteSpace(aciklama)) aciklama = seciliUrun.Aciklama;
                        if (!fiyat.HasValue && seciliUrun.Fiyat.HasValue) fiyat = seciliUrun.Fiyat.Value;
                        if (!online.HasValue) online = seciliUrun.Online;
                        if ((!kategoriIds?.Any() ?? true) && seciliUrun.KategoriId.HasValue)
                        {
                            kategoriIds = new[] { seciliUrun.KategoriId.Value };
                            normalizedKategoriIds = NormalizeKategoriIds(conn, kategoriIds);
                            anaKategoriId = ResolveAnaKategoriId(conn, normalizedKategoriIds, 1);
                        }
                    }
                }
                var konumK = KursKonumKolonlariVarMi(conn);
                var kursSlugHazir = KursSlugKolonuVarMi(conn);
                if (!isOnline && konumK && string.IsNullOrWhiteSpace(konumSehir))
                {
                    return ReturnKurumKursEkleView(
                        "Örgün kurslar için il (şehir) bilgisi zorunludur.",
                        ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                        acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                        acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                        acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                        konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                }
                if (isAuction)
                {
                    if (!AuctionRepository.AcikArtirmaTablolariHazir(conn) || !AuctionRepository.KursSatisTipiKolonuVarMi(conn))
                    {
                        return ReturnKurumKursEkleView(
                            "Acik artirma modulu icin App_Data/021_Acik_Artirma_Sistemi.sql betigini calistirin.",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                    if (!auctionBaslangic.HasValue || !auctionBitis.HasValue || !acikArtirmaBaslangicTeklif.HasValue || !acikArtirmaMinimumArtis.HasValue || !acikArtirmaDepozito.HasValue)
                    {
                        return ReturnKurumKursEkleView(
                            "Acik artirma kursu icin tarih, baslangic teklif, minimum artis ve depozito zorunludur.",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                }

                var kapakHatasi = GorselDogrulamaHatasi(kapakGorsel, "Kurs kapak fotoğrafı", true);
                if (kapakHatasi != null)
                {
                    return ReturnKurumKursEkleView(
                        kapakHatasi,
                        ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                        acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                        acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                        acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                        konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                }

                var galeriDosyalariTum = new[] { gorsel1, gorsel2, gorsel3, gorsel4, gorsel5 };
                for (var galeriIndex = 0; galeriIndex < galeriDosyalariTum.Length; galeriIndex++)
                {
                    var galeriHatasi = GorselDogrulamaHatasi(galeriDosyalariTum[galeriIndex], "Ek görsel " + (galeriIndex + 1));
                    if (galeriHatasi != null)
                    {
                        return ReturnKurumKursEkleView(
                            galeriHatasi,
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                }

                var kapakYol = DosyaKaydet(kapakGorsel, "kurs");
                if (kapakYol == null)
                {
                    return ReturnKurumKursEkleView(
                        "Kurs kapak fotoğrafı yüklenemedi.",
                        ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                        acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                        acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                        acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                        konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                }

                var galeriDosyalar = galeriDosyalariTum.Where(f => f != null && f.ContentLength > 0).ToArray();
                var galeriYollar = new List<string>();
                foreach (var f in galeriDosyalar)
                {
                    var yol = DosyaKaydet(f, "kurs");
                    if (yol == null)
                    {
                        return ReturnKurumKursEkleView(
                            "Ek görsellerden biri yüklenemedi.",
                            ad, kisaAciklama, aciklama, fiyat, kategoriIds, online, isAuction,
                            acikArtirmaBaslangic, acikArtirmaBitis, acikArtirmaAciklanma,
                            acikArtirmaBaslangicTeklif, acikArtirmaMinimumArtis, acikArtirmaDepozito, acikArtirmaKazananSayisi,
                            acikArtirmaSonDakikaPenceresiDakika, acikArtirmaUzatmaDakika, acikArtirmaMaksimumUzatmaSayisi,
                            konumSehir, konumIlce, konumAdres, konumEnlem, konumBoylam, varsayilanKonumuKaydet);
                    }
                    galeriYollar.Add(yol);
                }

                var en = ParseKoordinat(konumEnlem);
                var boy = ParseKoordinat(konumBoylam);
                object ks = isOnline || !konumK ? DBNull.Value : (object)konumSehir.Trim();
                object ki = isOnline || !konumK || string.IsNullOrWhiteSpace(konumIlce) ? DBNull.Value : (object)konumIlce.Trim();
                object ka = isOnline || !konumK || string.IsNullOrWhiteSpace(konumAdres) ? DBNull.Value : (object)konumAdres.Trim();
                object ke = isOnline || !konumK || !en.HasValue ? DBNull.Value : (object)en.Value;
                object kb = isOnline || !konumK || !boy.HasValue ? DBNull.Value : (object)boy.Value;

                string sql;
                var kursSlug = kursSlugHazir ? BuildUniqueKursSlug(conn, ad) : null;
                var kursSatisTipiHazir = AuctionRepository.KursSatisTipiKolonuVarMi(conn);
                var urunK = KurumUrunTablolariVarMi(conn);
                var ilanK = KursIlanKolonlariVarMi(conn);
                if (konumK)
                    sql = kursSlugHazir
                        ? @"INSERT INTO dbo.Kurs (Ad, Slug, KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId" + (kursSatisTipiHazir ? ", SatisTipi" : "") + (urunK ? ", UrunId" : "") + (ilanK ? ", Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama" : "") + @",
                            KonumSehir, KonumIlce, KonumAdres, KonumEnlem, KonumBoylam)
                            VALUES (@ad, @slug, @kisa, @aciklama, @fiyat, @kategoriId, @kurumId, @online, 0, @kapak, @kullaniciId" + (kursSatisTipiHazir ? ", @satisTipi" : "") + (urunK ? ", @urunId" : "") + (ilanK ? ", @kontenjan, @ilanBaslangic, @ilanBitis, @ilanEkAciklama" : "") + @", @konumSehir, @konumIlce, @konumAdres, @konumEnlem, @konumBoylam);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);"
                        : @"INSERT INTO dbo.Kurs (Ad, KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId" + (kursSatisTipiHazir ? ", SatisTipi" : "") + (urunK ? ", UrunId" : "") + (ilanK ? ", Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama" : "") + @",
                            KonumSehir, KonumIlce, KonumAdres, KonumEnlem, KonumBoylam)
                            VALUES (@ad, @kisa, @aciklama, @fiyat, @kategoriId, @kurumId, @online, 0, @kapak, @kullaniciId" + (kursSatisTipiHazir ? ", @satisTipi" : "") + (urunK ? ", @urunId" : "") + (ilanK ? ", @kontenjan, @ilanBaslangic, @ilanBitis, @ilanEkAciklama" : "") + @", @konumSehir, @konumIlce, @konumAdres, @konumEnlem, @konumBoylam);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";
                else
                    sql = kursSlugHazir
                        ? @"INSERT INTO dbo.Kurs (Ad, Slug, KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId" + (kursSatisTipiHazir ? ", SatisTipi" : "") + (urunK ? ", UrunId" : "") + (ilanK ? ", Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama" : "") + @") 
                            VALUES (@ad, @slug, @kisa, @aciklama, @fiyat, @kategoriId, @kurumId, @online, 0, @kapak, @kullaniciId" + (kursSatisTipiHazir ? ", @satisTipi" : "") + (urunK ? ", @urunId" : "") + (ilanK ? ", @kontenjan, @ilanBaslangic, @ilanBitis, @ilanEkAciklama" : "") + @");
                            SELECT CAST(SCOPE_IDENTITY() AS INT);"
                        : @"INSERT INTO dbo.Kurs (Ad, KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId" + (kursSatisTipiHazir ? ", SatisTipi" : "") + (urunK ? ", UrunId" : "") + (ilanK ? ", Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama" : "") + @") 
                            VALUES (@ad, @kisa, @aciklama, @fiyat, @kategoriId, @kurumId, @online, 0, @kapak, @kullaniciId" + (kursSatisTipiHazir ? ", @satisTipi" : "") + (urunK ? ", @urunId" : "") + (ilanK ? ", @kontenjan, @ilanBaslangic, @ilanBitis, @ilanEkAciklama" : "") + @");
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@ad", ad.Trim());
                    cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(kisaAciklama) ? (object)DBNull.Value : kisaAciklama.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                    cmd.Parameters.AddWithValue("@fiyat", effectivePrice);
                    cmd.Parameters.AddWithValue("@kategoriId", anaKategoriId);
                    cmd.Parameters.AddWithValue("@kurumId", (int)Session["KurumId"]);
                    cmd.Parameters.AddWithValue("@online", isOnline);
                    if (urunK) cmd.Parameters.AddWithValue("@urunId", urunId.HasValue ? (object)urunId.Value : DBNull.Value);
                    if (ilanK)
                    {
                        cmd.Parameters.AddWithValue("@kontenjan", kontenjan.HasValue ? (object)kontenjan.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanBaslangic", ilanBaslangic.HasValue ? (object)ilanBaslangic.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanBitis", ilanBitis.HasValue ? (object)ilanBitis.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ilanEkAciklama", string.IsNullOrWhiteSpace(ilanEkAciklama) ? (object)DBNull.Value : ilanEkAciklama.Trim());
                    }
                    if (kursSatisTipiHazir) cmd.Parameters.AddWithValue("@satisTipi", isAuction ? AuctionHelper.SatisTipiAcikArtirma : AuctionHelper.SatisTipiNormal);
                    if (kursSlugHazir) cmd.Parameters.AddWithValue("@slug", kursSlug);
                    cmd.Parameters.AddWithValue("@kapak", kapakYol);
                    cmd.Parameters.AddWithValue("@kullaniciId", Session["UserId"] ?? (object)DBNull.Value);
                    if (konumK)
                    {
                        cmd.Parameters.AddWithValue("@konumSehir", ks);
                        cmd.Parameters.AddWithValue("@konumIlce", ki);
                        cmd.Parameters.AddWithValue("@konumAdres", ka);
                        cmd.Parameters.AddWithValue("@konumEnlem", ke);
                        cmd.Parameters.AddWithValue("@konumBoylam", kb);
                    }
                    kursId = (int)cmd.ExecuteScalar();
                }
                if (isAuction)
                {
                    AuctionRepository.SaveOrUpdateAuction(conn, kursId, ad.Trim(), new AuctionEditSnapshot
                    {
                        BaslangicTarihi = auctionBaslangic,
                        BitisTarihi = auctionBitis,
                        AciklanmaTarihi = auctionAciklanma,
                        BaslangicTeklifTutari = acikArtirmaBaslangicTeklif ?? 0,
                        MinimumArtisTutari = acikArtirmaMinimumArtis ?? 1,
                        DepozitoTutari = acikArtirmaDepozito ?? 0,
                        KazananSayisi = Math.Max(1, acikArtirmaKazananSayisi ?? 1),
                        SonDakikaPenceresiDakika = Math.Max(1, acikArtirmaSonDakikaPenceresiDakika ?? 5),
                        UzatmaDakika = Math.Max(1, acikArtirmaUzatmaDakika ?? 5),
                        MaksimumUzatmaSayisi = Math.Max(0, acikArtirmaMaksimumUzatmaSayisi ?? 3)
                    }, Session["UserId"] as int?);
                }
                if (normalizedKategoriIds.Count > 0)
                {
                    foreach (var kid in normalizedKategoriIds)
                    {
                        using (var cmd = new SqlCommand("INSERT INTO dbo.KursKategori (KursId, KategoriId) VALUES (@kursId, @kategoriId)", conn))
                        {
                            cmd.Parameters.AddWithValue("@kursId", kursId);
                            cmd.Parameters.AddWithValue("@kategoriId", kid);
                            try { cmd.ExecuteNonQuery(); } catch { }
                        }
                    }
                }
                for (var i = 0; i < galeriYollar.Count; i++)
                {
                    using (var cmd = new SqlCommand("INSERT INTO dbo.KursGorsel (KursId, GorselUrl, Sira) VALUES (@kursId, @url, @sira)", conn))
                    {
                        cmd.Parameters.AddWithValue("@kursId", kursId);
                        cmd.Parameters.AddWithValue("@url", galeriYollar[i]);
                        cmd.Parameters.AddWithValue("@sira", i + 1);
                        cmd.ExecuteNonQuery();
                    }
                }

                if (!isOnline && varsayilanKonumuKaydet == true && !string.IsNullOrWhiteSpace(konumSehir))
                {
                    HazirKurumKonumKaydet(conn, (int)Session["KurumId"], konumSehir, konumIlce, konumAdres, en, boy);
                }

                using (var cmd = new SqlCommand("INSERT INTO dbo.KursYayinOnayi (KursId, Durum, Aciklama) VALUES (@kursId, 0, @aciklama)", conn))
                {
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.Parameters.AddWithValue("@aciklama", isAuction ? "Kurum tarafindan yeni acik artirma kursu talebi olusturuldu." : "Kurum tarafından yeni kurs talebi oluşturuldu.");
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["KurumKursMesaj"] = isAuction
                ? "Acik artirma kursu talebi olusturuldu. Personel onayi sonrasi yayina alinacaktir."
                : "Kurs talebi oluşturuldu. Personel onayı sonrası yayına alınacaktır.";
            return RedirectToAction("KurumKurslarim");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SepeteEkle(int kursId, bool hemenAl = false)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, kursId))
                {
                    TempData["SepetMesaj"] = "Bu ılan için site uzerinden satin alim kapali; kayıt için kurum ile iletişime gecebilirsiniz.";
                    return RedirectToAction("KursDetay", "Home", new { id = kursId });
                }
                var kurs = GetKursForCart(conn, kursId, hemenAl);
                if (kurs == null)
                {
                    TempData["SepetMesaj"] = hemenAl
                        ? "Hemen al su an bu kurs icin kullanilamiyor."
                        : "Kurs bulunamadı.";
                    return hemenAl
                        ? RedirectToAction("KursDetay", "Home", new { id = kursId })
                        : RedirectToAction("Index", "Home");
                }
                if (OgrenciKursaKayitliMi(conn, kursId, kullaniciId))
                {
                    TempData["SepetMesaj"] = "Bu kursa zaten kayıtlısiniz; tekrar sepete eklenemez.";
                    return RedirectToAction("OgrenciKurslarim");
                }
                if (KursIlanKolonlariVarMi(conn))
                {
                    using (var cmd = new SqlCommand(@"
SELECT Kontenjan,
       (SELECT COUNT(1) FROM dbo.OgrenciKurs ok WHERE ok.KursId = @kursId) AS Kayitli
FROM dbo.Kurs
WHERE Id = @kursId", conn))
                    {
                        cmd.Parameters.AddWithValue("@kursId", kursId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read() && !r.IsDBNull(0))
                            {
                                var kontenjan = Convert.ToInt32(r.GetValue(0));
                                var kayitli = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                                if (kontenjan > 0 && kayitli >= kontenjan)
                                {
                                    TempData["SepetMesaj"] = "Bu ilanda kontenjan doldugu için sepete eklenemiyor.";
                                    return RedirectToAction("Kurs", "Home", new { id = kursId });
                                }
                            }
                        }
                    }
                }

                var sepetId = GetOrCreateSepetId(conn, kullaniciId);
                using (var cmd = new SqlCommand(@"IF EXISTS (SELECT 1 FROM dbo.SepetKalem WHERE SepetId=@sepetId AND KursId=@kursId)
                                                  UPDATE dbo.SepetKalem SET Adet = 1, FiyatSnapshot = @fiyat WHERE SepetId=@sepetId AND KursId=@kursId
                                                  ELSE
                                                  INSERT INTO dbo.SepetKalem (SepetId, KursId, Adet, FiyatSnapshot) VALUES (@sepetId, @kursId, 1, @fiyat);", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId);
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.Parameters.AddWithValue("@fiyat", kurs.Fiyat);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SepetMesaj"] = "Kurs sepete eklendi.";
            return RedirectToAction("Sepetim");
        }

        [AuthorizeSession]
        public ActionResult Sepetim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var model = new SepetViewModel();
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var sepetId = GetSepetId(conn, kullaniciId);
                if (!sepetId.HasValue) return View(model);

                var mpCheckoutSel = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniSqlExpression(conn, "k");
                using (var cmd = new SqlCommand(@"SELECT sk.KursId, k.Ad, sk.FiyatSnapshot, sk.Adet, k.KapakGorsel, ISNULL(ku.Ad, N'Kurum'), " + mpCheckoutSel + @" AS MpCheckout
                                                  FROM dbo.SepetKalem sk
                                                  INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
                                                  LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                                                  WHERE sk.SepetId = @sepetId
                                                    AND NOT EXISTS (
                                                        SELECT 1 FROM dbo.OgrenciKurs ok
                                                        WHERE ok.KullaniciId = @kullaniciId AND ok.KursId = sk.KursId
                                                    )
                                                  ORDER BY sk.Id DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId.Value);
                    cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                    var kaldirilacakSepet = new List<int>();
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var item = new SepetKalemViewModel
                            {
                                KursId = r.GetInt32(0),
                                KursAd = r.GetString(1),
                                Fiyat = r.GetDecimal(2),
                                Adet = r.GetInt32(3),
                                KapakGorsel = r.IsDBNull(4) ? null : r.GetString(4),
                                KurumAd = r.GetString(5)
                            };
                            if (!r.IsDBNull(6) && !r.GetBoolean(6))
                            {
                                kaldirilacakSepet.Add(item.KursId);
                                continue;
                            }
                            model.Kalemler.Add(item);
                            model.Toplam += item.Fiyat * item.Adet;
                        }
                    }
                    foreach (var kid in kaldirilacakSepet.Distinct())
                    {
                        using (var del = new SqlCommand("DELETE FROM dbo.SepetKalem WHERE SepetId=@sepetId AND KursId=@kursId", conn))
                        {
                            del.Parameters.AddWithValue("@sepetId", sepetId.Value);
                            del.Parameters.AddWithValue("@kursId", kid);
                            del.ExecuteNonQuery();
                        }
                    }
                }
            }

            return View(model);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SepettenSil(int kursId)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var sepetId = GetSepetId(conn, kullaniciId);
                if (!sepetId.HasValue) return RedirectToAction("Sepetim");
                using (var cmd = new SqlCommand("DELETE FROM dbo.SepetKalem WHERE SepetId=@sepetId AND KursId=@kursId", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId.Value);
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["SepetMesaj"] = "Kurs sepetten çıkarıldı.";
            return RedirectToAction("Sepetim");
        }

        [AuthorizeSession]
        public ActionResult OgrenciFavorilerim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            var list = new List<OgrenciFavoriViewModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursFavoriTablosuVarMi(conn)) return View(list);
                var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                var kurumSlugSel = KurumSlugKolonuVarMi(conn) ? "ISNULL(ku.Slug, N'')" : "CAST(N'' AS NVARCHAR(80))";
                var yayinFiltre = KursArsivKolonlariVarMi(conn) ? "k.Aktif = 1 AND ISNULL(k.ArsivlendiMi, 0) = 0" : "k.Aktif = 1";
                using (var cmd = new SqlCommand(@"
SELECT f.KursId, k.Ad, " + kursSlugSel + @", k.KisaAciklama, k.KapakGorsel, ISNULL(ku.Ad, N''), k.KurumId, " + kurumSlugSel + @", k.Fiyat, k.Online,
       k.OrtalamaPuan, k.DegerlendirmeSayisi, f.OlusturmaTarihi,
       (SELECT COUNT(1) FROM dbo.KursFavori kf WHERE kf.KursId = k.Id) AS FavoriSayisi,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.OgrenciKurs ok WHERE ok.KullaniciId = @u AND ok.KursId = k.Id) THEN 1 ELSE 0 END AS KursaKayitli
FROM dbo.KursFavori f
INNER JOIN dbo.Kurs k ON k.Id = f.KursId AND " + yayinFiltre + @"
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
WHERE f.KullaniciId = @u
ORDER BY f.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new OgrenciFavoriViewModel
                            {
                                KursId = r.GetInt32(0),
                                KursAd = r.GetString(1),
                                KursSlug = r.IsDBNull(2) ? null : r.GetString(2),
                                KisaAciklama = r.IsDBNull(3) ? "" : r.GetString(3),
                                KapakGorsel = r.IsDBNull(4) ? "" : r.GetString(4),
                                KurumAd = r.IsDBNull(5) ? "" : r.GetString(5),
                                KurumId = r.GetInt32(6),
                                KurumSlug = r.IsDBNull(7) ? null : r.GetString(7),
                                Fiyat = r.GetDecimal(8),
                                Online = r.IsDBNull(9) || r.GetBoolean(9),
                                OrtalamaPuan = r.IsDBNull(10) ? (decimal?)null : r.GetDecimal(10),
                                DegerlendirmeSayisi = r.IsDBNull(11) ? 0 : Convert.ToInt32(r.GetValue(11)),
                                FavoriTarihi = r.GetDateTime(12),
                                FavoriSayisi = r.IsDBNull(13) ? 0 : Convert.ToInt32(r.GetValue(13)),
                                KursaKayitli = !r.IsDBNull(14) && Convert.ToInt32(r.GetValue(14)) == 1
                            });
                        }
                    }
                }
            }
            return View(list);
        }

        [AuthorizeSession]
        public ActionResult OgrenciMesajlarim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            var list = new List<OgrenciMesajOzetViewModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!MesajlasmaAltyapisiHazir(conn)) return View(list);
                list = GetOgrenciMesajOzetleri(conn, kullaniciId);
            }
            return View(list);
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult OgrenciDestek(int? id)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var model = BuildDestekMerkeziModel((int)Session["UserId"], 0, id);
            return View(model);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciDestekEkle(string kategori, string hazirBaslik, string baslik, string icerik, string kaynakUrl)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            return CreateDestekTalepForCurrentUser("OgrenciDestek", 0, "OgrenciDestekMesaj", kategori, hazirBaslik, baslik, icerik, kaynakUrl);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OgrenciDestekMesajGonder(int id, string icerik)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            return DestekMesajGonderForCurrentUser("OgrenciDestek", 0, "OgrenciDestekMesaj", id, icerik);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KursFavoriDegistir(int kursId, string donusUrl = null)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursFavoriTablosuVarMi(conn) || !KursVitrindeMi(conn, kursId))
                {
                    TempData["KursDetayMesaj"] = "Favori işlemi su an kullanilamiyor.";
                    return RedirectToAction("KursDetay", "Home", new { id = kursId });
                }

                using (var cmd = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.KursFavori WHERE KursId = @k AND KullaniciId = @u)
    DELETE FROM dbo.KursFavori WHERE KursId = @k AND KullaniciId = @u
ELSE
    INSERT INTO dbo.KursFavori (KursId, KullaniciId) VALUES (@k, @u)", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    cmd.ExecuteNonQuery();
                }
            }

            if (!string.IsNullOrWhiteSpace(donusUrl) && Url.IsLocalUrl(donusUrl))
                return Redirect(donusUrl);
            return RedirectToAction("KursDetay", "Home", new { id = kursId });
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult Odeme()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var model = BuildOdemeModel((int)Session["UserId"]);
            if (!model.Kalemler.Any())
            {
                TempData["SepetMesaj"] = "Sepetiniz boş.";
                return RedirectToAction("Sepetim");
            }
            return View(model);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponUygula(string kod)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            if (string.IsNullOrWhiteSpace(kod))
            {
                TempData["KuponHata"] = "Kupon kodu girin.";
                return RedirectToAction("Odeme");
            }
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kalemler = BuildSepetKuponGirdileri(conn, kullaniciId);
                if (kalemler.Count == 0)
                {
                    TempData["SepetMesaj"] = "Sepetiniz bos.";
                    return RedirectToAction("Sepetim");
                }
                var sonuc = KuponHelper.DogrulaVeHesapla(conn, kod, kullaniciId, kalemler);
                if (!sonuc.Basarili)
                {
                    Session.Remove("AktifKuponKodu");
                    TempData["KuponHata"] = sonuc.Mesaj ?? "Kupon uygulanamadi.";
                }
                else
                {
                    Session["AktifKuponKodu"] = sonuc.Kod;
                    TempData["KuponBasarili"] = "Kupon uygulandi: " + sonuc.IndirimToplam.ToString("0.##") + " TL indirim";
                }
            }
            return RedirectToAction("Odeme");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponKaldir()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            Session.Remove("AktifKuponKodu");
            TempData["KuponBasarili"] = "Kupon kaldirildi.";
            return RedirectToAction("Odeme");
        }

        private List<SepetKalemKuponGirdi> BuildSepetKuponGirdileri(SqlConnection conn, int kullaniciId)
        {
            var list = new List<SepetKalemKuponGirdi>();
            var sepetId = GetSepetId(conn, kullaniciId);
            if (!sepetId.HasValue) return list;
            using (var cmd = new SqlCommand("SELECT KursId, FiyatSnapshot, Adet FROM dbo.SepetKalem WHERE SepetId = @s", conn))
            {
                cmd.Parameters.AddWithValue("@s", sepetId.Value);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new SepetKalemKuponGirdi
                        {
                            KursId = r.GetInt32(0),
                            Fiyat = r.GetDecimal(1),
                            Adet = r.GetInt32(2)
                        });
                    }
                }
            }
            return list;
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult OdemeTamamla(string kartUzerindekiAd, string kartNo, string sonKullanma, string cvv)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            if (string.IsNullOrWhiteSpace(kartUzerindekiAd) || string.IsNullOrWhiteSpace(kartNo) || string.IsNullOrWhiteSpace(sonKullanma) || string.IsNullOrWhiteSpace(cvv))
            {
                TempData["SepetMesaj"] = "Ödeme bilgilerini eksiksiz doldürün.";
                return RedirectToAction("Odeme");
            }

            var kullaniciId = (int)Session["UserId"];
            int siparisId;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var sepetId = GetSepetId(conn, kullaniciId);
                if (!sepetId.HasValue)
                {
                    TempData["SepetMesaj"] = "Sepetiniz bos.";
                    return RedirectToAction("Sepetim");
                }

                var kalemler = new List<SepetKalemViewModel>();
                using (var cmd = new SqlCommand(@"SELECT KursId, FiyatSnapshot, Adet FROM dbo.SepetKalem WHERE SepetId=@sepetId", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            kalemler.Add(new SepetKalemViewModel
                            {
                                KursId = r.GetInt32(0),
                                Fiyat = r.GetDecimal(1),
                                Adet = r.GetInt32(2)
                            });
                        }
                    }
                }

                if (!kalemler.Any())
                {
                    TempData["SepetMesaj"] = "Sepetiniz bos.";
                    return RedirectToAction("Sepetim");
                }

                foreach (var km in kalemler)
                {
                    if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, km.KursId))
                    {
                        TempData["SepetMesaj"] = "Sepetinizde site içinden satin alima kapali bir ılan bulundu; ödeme yapilamadi.";
                        return RedirectToAction("Sepetim");
                    }
                }

                var araToplam = kalemler.Sum(x => x.Fiyat * x.Adet);

                // Kupon dogrulamasi (varsa)
                var aktifKuponKodu = Session["AktifKuponKodu"] as string;
                KuponDogrulamaSonuc kuponSonuc = null;
                if (!string.IsNullOrWhiteSpace(aktifKuponKodu) && KuponHelper.TabloVarMi(conn))
                {
                    var girdi = kalemler.Select(k => new SepetKalemKuponGirdi
                    {
                        KursId = k.KursId,
                        Fiyat = k.Fiyat,
                        Adet = k.Adet
                    }).ToList();
                    kuponSonuc = KuponHelper.DogrulaVeHesapla(conn, aktifKuponKodu, kullaniciId, girdi);
                    if (!kuponSonuc.Basarili)
                    {
                        Session.Remove("AktifKuponKodu");
                        TempData["KuponHata"] = kuponSonuc.Mesaj ?? "Kupon uygulanamadi.";
                        return RedirectToAction("Odeme");
                    }
                }

                var indirim = kuponSonuc != null && kuponSonuc.Basarili ? kuponSonuc.IndirimToplam : 0m;
                var odenecek = Math.Max(0m, araToplam - indirim);

                var siparisIndirimKolonlariHazir = KuponHelper.SiparisKuponKolonlariVarMi(conn);
                var insertSql = siparisIndirimKolonlariHazir
                    ? @"INSERT INTO dbo.Siparis (KullaniciId, ToplamTutar, Durum, OdemeTarihi, OdemeYontemi, IndirimTutarTry, KuponId, KuponKodu)
                        VALUES (@kullaniciId, @toplam, 1, GETUTCDATE(), @odemeYontemi, @indirim, @kuponId, @kuponKodu);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);"
                    : @"INSERT INTO dbo.Siparis (KullaniciId, ToplamTutar, Durum, OdemeTarihi, OdemeYontemi)
                        VALUES (@kullaniciId, @toplam, 1, GETUTCDATE(), @odemeYontemi);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);";
                using (var cmd = new SqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                    cmd.Parameters.AddWithValue("@toplam", odenecek);
                    cmd.Parameters.AddWithValue("@odemeYontemi", "Kart");
                    if (siparisIndirimKolonlariHazir)
                    {
                        cmd.Parameters.AddWithValue("@indirim", indirim > 0m ? (object)indirim : DBNull.Value);
                        cmd.Parameters.AddWithValue("@kuponId", (kuponSonuc != null && kuponSonuc.KuponId.HasValue) ? (object)kuponSonuc.KuponId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@kuponKodu", (kuponSonuc != null && !string.IsNullOrWhiteSpace(kuponSonuc.Kod)) ? (object)kuponSonuc.Kod : DBNull.Value);
                    }
                    siparisId = (int)cmd.ExecuteScalar();
                }

                foreach (var kalem in kalemler)
                {
                    using (var cmd = new SqlCommand(@"INSERT INTO dbo.SiparisKalem (SiparisId, KursId, Adet, Fiyat) VALUES (@siparisId, @kursId, @adet, @fiyat)", conn))
                    {
                        cmd.Parameters.AddWithValue("@siparisId", siparisId);
                        cmd.Parameters.AddWithValue("@kursId", kalem.KursId);
                        cmd.Parameters.AddWithValue("@adet", kalem.Adet);
                        cmd.Parameters.AddWithValue("@fiyat", kalem.Fiyat);
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"IF NOT EXISTS (SELECT 1 FROM dbo.OgrenciKurs WHERE KullaniciId=@kullaniciId AND KursId=@kursId)
                                                      INSERT INTO dbo.OgrenciKurs (KullaniciId, KursId, SiparisId) VALUES (@kullaniciId, @kursId, @siparisId)", conn))
                    {
                        cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                        cmd.Parameters.AddWithValue("@kursId", kalem.KursId);
                        cmd.Parameters.AddWithValue("@siparisId", siparisId);
                        cmd.ExecuteNonQuery();
                    }
                }

                using (var cmd = new SqlCommand("DELETE FROM dbo.SepetKalem WHERE SepetId=@sepetId", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId.Value);
                    cmd.ExecuteNonQuery();
                }

                if (KurumBakiyeHelper.TabloVarMi(conn))
                {
                    var kurumGelir = new Dictionary<int, decimal>();
                    foreach (var kalem in kalemler)
                    {
                        var kid = KurumBakiyeHelper.GetKurumIdForKurs(conn, kalem.KursId);
                        if (!kid.HasValue || kid.Value <= 0) continue;
                        var satirTop = kalem.Fiyat * kalem.Adet;
                        // Finansman = Kurum ise her kalemden indirim payi dusulur; Platform ise tam kurum geliri kaydedilir.
                        if (kuponSonuc != null && kuponSonuc.Basarili && kuponSonuc.Finansman == KuponFinansman.Kurum)
                        {
                            var indSatir = kuponSonuc.KalemIndirimleri
                                .Where(x => x.KursId == kalem.KursId)
                                .Sum(x => x.Indirim);
                            satirTop -= indSatir;
                            if (satirTop < 0m) satirTop = 0m;
                        }
                        if (!kurumGelir.ContainsKey(kid.Value)) kurumGelir[kid.Value] = 0m;
                        kurumGelir[kid.Value] += satirTop;
                    }
                    KurumBakiyeHelper.SatisGeliriKaydet(conn, null, siparisId,
                        kurumGelir.Where(kv => kv.Value > 0m).Select(kv => Tuple.Create(kv.Key, kv.Value)), kullaniciId);
                }

                if (kuponSonuc != null && kuponSonuc.Basarili && kuponSonuc.KuponId.HasValue)
                {
                    KuponHelper.KuponKullanimKaydet(conn, null, kuponSonuc.KuponId.Value, kullaniciId, siparisId, kuponSonuc.IndirimToplam);
                    KuponHelper.SiparisKuponKaydet(conn, null, siparisId, kuponSonuc.KuponId.Value, kuponSonuc.Kod, kuponSonuc.IndirimToplam, kuponSonuc.Finansman);
                    Session.Remove("AktifKuponKodu");
                }

                foreach (var kid in kalemler.Select(x => x.KursId).Distinct())
                    AuctionRepository.RefreshAuctionCapacityForKurs(conn, kid);
            }

            return RedirectToAction("OdemeBasarili", new { id = siparisId });
        }

        [AuthorizeSession]
        public ActionResult OdemeBasarili(int id)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            ViewBag.SiparisId = id;
            return View();
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult Kuponlarim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            var vm = new OgrenciKuponlarimViewModel();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                vm.TabloHazir = KuponHelper.TabloVarMi(conn);
                if (vm.TabloHazir)
                {
                    vm.Aktif = KuponHelper.GetKullaniciKuponlari(conn, kullaniciId);
                    vm.AktiveEdilebilir = KuponHelper.GetKullaniciAktifEdebilirler(conn, kullaniciId);
                }
            }
            return View(vm);
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponPanelEkle(int? id, string kod)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KuponHelper.TabloVarMi(conn))
                {
                    TempData["KuponlarimMesaj"] = "Kupon modulu aktif degil.";
                    return RedirectToAction("Kuponlarim");
                }
                string mesaj;
                bool ok;
                if (id.HasValue && id.Value > 0)
                    ok = KuponHelper.KullaniciKuponEkle(conn, id.Value, kullaniciId, out mesaj);
                else if (!string.IsNullOrWhiteSpace(kod))
                    ok = KuponHelper.KullaniciKuponEkleByKod(conn, kod, kullaniciId, out mesaj);
                else
                {
                    mesaj = "Kupon kodu veya id girin.";
                    ok = false;
                }
                TempData["KuponlarimMesaj"] = mesaj;
            }
            return RedirectToAction("Kuponlarim");
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KuponPanelKaldir(int id)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                KuponHelper.KullaniciKuponKaldir(conn, id, kullaniciId);
            }
            TempData["KuponlarimMesaj"] = "Kupon kaldirildi.";
            return RedirectToAction("Kuponlarim");
        }

        [AuthorizeSession]
        public ActionResult OgrenciKurslarim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var list = new List<OgrenciKursViewModel>();
            var kullaniciId = (int)Session["UserId"];

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kurumSlugSel = KurumSlugKolonuVarMi(conn) ? "ISNULL(ku.Slug, N'')" : "CAST(N'' AS NVARCHAR(80))";
                var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                var arsivSel = KursArsivKolonlariVarMi(conn)
                    ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT), k.ArsivTarihi"
                    : ", CAST(0 AS BIT), CAST(NULL AS DATETIME)";
                var sql = @"SELECT ok.KursId, k.Ad, " + kursSlugSel + @", k.KisaAciklama, k.KapakGorsel, ok.SatinAlmaTarihi, ku.Ad, k.KurumId, " + kurumSlugSel + @",
                                   k.OrtalamaPuan, k.DegerlendirmeSayisi" + arsivSel + @"
                            FROM dbo.OgrenciKurs ok
                            INNER JOIN dbo.Kurs k ON k.Id = ok.KursId
                            INNER JOIN dbo.Kurum ku ON ku.Id = k.KurumId
                            WHERE ok.KullaniciId = @kullaniciId
                            ORDER BY ok.SatinAlmaTarihi DESC";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new OgrenciKursViewModel
                            {
                                KursId = r.GetInt32(0),
                                KursAd = r.GetString(1),
                                KursSlug = r.IsDBNull(2) ? null : r.GetString(2),
                                KisaAciklama = r.IsDBNull(3) ? "" : r.GetString(3),
                                KapakGorsel = r.IsDBNull(4) ? "" : r.GetString(4),
                                SatinAlmaTarihi = r.GetDateTime(5),
                                KurumAd = r.IsDBNull(6) ? "" : r.GetString(6),
                                KurumId = r.GetInt32(7),
                                KurumSlug = r.IsDBNull(8) ? null : r.GetString(8),
                                OrtalamaPuan = r.IsDBNull(9) ? (decimal?)null : r.GetDecimal(9),
                                DegerlendirmeSayisi = r.IsDBNull(10) ? 0 : Convert.ToInt32(r.GetValue(10)),
                                ArsivlendiMi = !r.IsDBNull(11) && r.GetBoolean(11),
                                ArsivTarihi = r.IsDBNull(12) ? (DateTime?)null : r.GetDateTime(12)
                            });
                        }
                    }
                }

                if (KursFavoriTablosuVarMi(conn))
                {
                    var favoriIds = new HashSet<int>();
                    using (var cmd = new SqlCommand("SELECT KursId FROM dbo.KursFavori WHERE KullaniciId = @u", conn))
                    {
                        cmd.Parameters.AddWithValue("@u", kullaniciId);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read()) favoriIds.Add(r.GetInt32(0));
                        }
                    }
                    foreach (var item in list)
                    {
                        item.FavorilendiMi = favoriIds.Contains(item.KursId);
                    }
                }
            }

            return View(list);
        }

        [AuthorizeSession]
        public ActionResult OgrenciKursSorularim()
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            var list = new List<OgrenciKursSoruOzetModel>();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
                if (!KursSoruYorumTablolariVarMi(conn)) return View(list);
                using (var cmd = new SqlCommand(@"
SELECT s.Id, s.SoruMetni, s.KurumCevapMetni, s.Yayinlandi, s.OlusturmaTarihi, k.Ad AS KursAd, k.Id AS KursId, " + kursSlugSel + @"
FROM dbo.KursSoru s
INNER JOIN dbo.Kurs k ON k.Id = s.KursId
WHERE s.SoranKullaniciId = @u
ORDER BY s.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new OgrenciKursSoruOzetModel
                            {
                                SoruId = r.GetInt32(0),
                                SoruMetni = r.GetString(1),
                                KurumCevap = r.IsDBNull(2) ? null : r.GetString(2),
                                Yayinlandi = r.GetBoolean(3),
                                SoruTarihi = r.GetDateTime(4),
                                KursAd = r.GetString(5),
                                KursId = r.GetInt32(6),
                                KursSlug = r.IsDBNull(7) ? null : r.GetString(7)
                            });
                        }
                    }
                }
            }
            return View(list);
        }

        /// <summary>Eski URL uyumluluğu.</summary>
        [AuthorizeSession]
        public ActionResult OgrenciDersSorularim() => RedirectToActionPermanent("OgrenciKursSorularim");

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KursOgrenciYorumEkle(int kursId, string yorum, byte? puan)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            yorum = (yorum ?? "").Trim();
            if (yorum.Length > 2000) yorum = yorum.Substring(0, 2000);
            if (string.IsNullOrEmpty(yorum))
            {
                TempData["KursDetayMesaj"] = "Yorum metni boş olamaz.";
                return RedirectToAction("KursDetay", "Home", new { id = kursId });
            }
            if (!puan.HasValue || puan.Value < 1 || puan.Value > 5)
            {
                TempData["KursDetayMesaj"] = "Lutfen 1 ile 5 arasinda bir yildiz puani seçin.";
                return RedirectToAction("KursDetay", "Home", new { id = kursId });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursSoruYorumTablolariVarMi(conn))
                {
                    TempData["KursDetayMesaj"] = "Yorum özelliği henüz hazır değil.";
                    return RedirectToAction("KursDetay", "Home", new { id = kursId });
                }
                if (!OgrenciKursaKayitliMi(conn, kursId, kullaniciId))
                {
                    TempData["KursDetayMesaj"] = "Bu kursa kayıtlı olmadan yorum yazamazsınız.";
                    return RedirectToAction("KursDetay", "Home", new { id = kursId });
                }
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KursOgrenciYorum WHERE KursId = @k AND KullaniciId = @u", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    if (Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0)
                    {
                        TempData["KursDetayMesaj"] = "Bu kurs için daha once yorum bıraktiniz.";
                        return RedirectToAction("KursDetay", "Home", new { id = kursId });
                    }
                }
                using (var cmd = new SqlCommand(@"INSERT INTO dbo.KursOgrenciYorum (KursId, KullaniciId, Puan, Yorum)
VALUES (@k, @u, @p, @y)", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    cmd.Parameters.AddWithValue("@p", puan.Value);
                    cmd.Parameters.AddWithValue("@y", yorum);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(@"
UPDATE dbo.Kurs
SET OrtalamaPuan = src.OrtalamaPuan,
    DegerlendirmeSayisi = src.DegerlendirmeSayisi
FROM dbo.Kurs k
INNER JOIN (
    SELECT KursId,
           CAST(AVG(CAST(Puan AS DECIMAL(10,2))) AS DECIMAL(3,2)) AS OrtalamaPuan,
           COUNT(1) AS DegerlendirmeSayisi
    FROM dbo.KursOgrenciYorum
    WHERE KursId = @k
    GROUP BY KursId
) src ON src.KursId = k.Id
WHERE k.Id = @k", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["KursDetayMesaj"] = "Yorum ve puaniniz kaydedildi.";
            return RedirectToAction("KursDetay", "Home", new { id = kursId });
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumOgrenciYorumEkle(int kurumId, string yorum, byte? puan, int? kursId)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            yorum = (yorum ?? "").Trim();
            if (yorum.Length > 2000) yorum = yorum.Substring(0, 2000);
            if (string.IsNullOrEmpty(yorum))
            {
                if (kursId.HasValue)
                    TempData["KursDetayMesaj"] = "Yorum metni bos olamaz.";
                else
                    TempData["KurumDetayMesaj"] = "Yorum metni bos olamaz.";
                return KurumYorumDonus(kurumId, kursId);
            }
            if (!puan.HasValue || puan.Value < 1 || puan.Value > 5)
            {
                if (kursId.HasValue)
                    TempData["KursDetayMesaj"] = "Lutfen 1 ile 5 arasinda bir yildiz puani secin.";
                else
                    TempData["KurumDetayMesaj"] = "Lutfen 1 ile 5 arasinda bir yildiz puani secin.";
                return KurumYorumDonus(kurumId, kursId);
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KurumDegerlendirmeHelper.TabloVarMi(conn))
                {
                    if (kursId.HasValue)
                        TempData["KursDetayMesaj"] = "Kurum degerlendirme ozelligi henuz hazir degil.";
                    else
                        TempData["KurumDetayMesaj"] = "Kurum degerlendirme ozelligi henuz hazir degil.";
                    return KurumYorumDonus(kurumId, kursId);
                }
                if (!KurumDegerlendirmeHelper.OgrenciKurumdanSatinAlmisMi(conn, kurumId, kullaniciId))
                {
                    if (kursId.HasValue)
                        TempData["KursDetayMesaj"] = "Bu kuruma yorum yazmak icin kurumdan en az bir ilan satin almis olmaniz gerekir.";
                    else
                        TempData["KurumDetayMesaj"] = "Bu kuruma yorum yazmak icin kurumdan en az bir ilan satin almis olmaniz gerekir.";
                    return KurumYorumDonus(kurumId, kursId);
                }
                if (KurumDegerlendirmeHelper.KullaniciKurumYorumuVarMi(conn, kurumId, kullaniciId))
                {
                    if (kursId.HasValue)
                        TempData["KursDetayMesaj"] = "Bu kurum icin daha once yorum biraktiniz.";
                    else
                        TempData["KurumDetayMesaj"] = "Bu kurum icin daha once yorum biraktiniz.";
                    return KurumYorumDonus(kurumId, kursId);
                }
                using (var cmd = new SqlCommand(@"INSERT INTO dbo.KurumOgrenciYorum (KurumId, KullaniciId, Puan, Yorum)
VALUES (@k, @u, @p, @y)", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kurumId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    cmd.Parameters.AddWithValue("@p", puan.Value);
                    cmd.Parameters.AddWithValue("@y", yorum);
                    cmd.ExecuteNonQuery();
                }
                KurumDegerlendirmeHelper.GuncelleKurumPuanIstatistik(conn, kurumId);
            }

            if (kursId.HasValue)
                TempData["KursDetayMesaj"] = "Kurum degerlendirmeniz kaydedildi.";
            else
                TempData["KurumDetayMesaj"] = "Kurum degerlendirmeniz kaydedildi.";
            return KurumYorumDonus(kurumId, kursId);
        }

        private ActionResult KurumYorumDonus(int kurumId, int? kursId)
        {
            if (kursId.HasValue)
                return RedirectToAction("KursDetay", "Home", new { id = kursId.Value });
            return RedirectToAction("KurumDetay", "Home", new { id = kurumId });
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KursSoruGonder(int kursId, string soruMetni)
        {
            if (!IsOgrenci()) return RedirectToAction("Login", new { tab = "giris" });
            var kullaniciId = (int)Session["UserId"];
            soruMetni = (soruMetni ?? "").Trim();
            if (soruMetni.Length > 2000) soruMetni = soruMetni.Substring(0, 2000);
            if (string.IsNullOrEmpty(soruMetni))
            {
                TempData["KursDetayMesaj"] = "Soru metni boş olamaz.";
                return RedirectToAction("KursDetay", "Home", new { id = kursId });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursSoruYorumTablolariVarMi(conn))
                {
                    TempData["KursDetayMesaj"] = "Soru-cevap özelliği henüz hazır değil.";
                    return RedirectToAction("KursDetay", "Home", new { id = kursId });
                }
                if (!KursVitrindeMi(conn, kursId))
                {
                    TempData["KursDetayMesaj"] = "Bu kurs için soru gönderilemiyor.";
                    return RedirectToAction("Index", "Home");
                }
                using (var cmd = new SqlCommand(@"INSERT INTO dbo.KursSoru (KursId, SoranKullaniciId, SoruMetni) VALUES (@k, @u, @s)", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId);
                    cmd.Parameters.AddWithValue("@s", soruMetni);
                    cmd.ExecuteNonQuery();
                }
            }
            TempData["KursDetayMesaj"] = "Sorunuz kuruma iletildi. Cevap geldiğinde burada ve öğrenci panelinizde görebilirsiniz.";
            return RedirectToAction("KursDetay", "Home", new { id = kursId });
        }

        [AuthorizeKurum]
        public ActionResult KurumKursSorular(int id)
        {
            var kurumId = (int)Session["KurumId"];
            var model = new KurumKursSorularViewModel { KursId = id };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var kurs = GetKursDetayForKurum(conn, id, kurumId);
                if (kurs == null) return HttpNotFound();
                model.KursAd = kurs.Ad;
                if (!KursSoruYorumTablolariVarMi(conn)) return View(model);
                using (var cmd = new SqlCommand(@"
SELECT s.Id, s.SoruMetni, s.KurumCevapMetni, s.Yayinlandi, s.OlusturmaTarihi, u.Ad, u.Soyad, u.Email
FROM dbo.KursSoru s
INNER JOIN dbo.Kurs k ON k.Id = s.KursId
INNER JOIN dbo.Kullanici u ON u.Id = s.SoranKullaniciId
WHERE k.Id = @kid AND k.KurumId = @kurum
ORDER BY s.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", id);
                    cmd.Parameters.AddWithValue("@kurum", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.Satirlar.Add(new KurumKursSoruSatirModel
                            {
                                SoruId = r.GetInt32(0),
                                SoruMetni = r.GetString(1),
                                KurumCevap = r.IsDBNull(2) ? "" : r.GetString(2),
                                Yayinlandi = r.GetBoolean(3),
                                SoruTarihi = r.GetDateTime(4),
                                OgrenciAd = r.GetString(5),
                                OgrenciSoyad = r.GetString(6),
                                OgrenciEmail = r.IsDBNull(7) ? null : r.GetString(7)
                            });
                        }
                    }
                }
            }
            return View(model);
        }

        /// <summary>Eski URL uyumluluğu.</summary>
        [AuthorizeKurum]
        public ActionResult KurumKursDersSorular(int id) => RedirectToActionPermanent("KurumKursSorular", new { id });

        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursSoruKaydet(int kursId, int soruId, string kurumCevap)
        {
            var kurumId = (int)Session["KurumId"];
            var kurumUserId = (int)Session["UserId"];
            kurumCevap = (kurumCevap ?? "").Trim();
            if (kurumCevap.Length > 8000) kurumCevap = kurumCevap.Substring(0, 8000);
            var yayVals = Request.Form.GetValues("yayinla");
            var publish = yayVals != null && yayVals.Any(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
            if (publish && string.IsNullOrEmpty(kurumCevap))
            {
                TempData["KurumKursMesaj"] = "Yayınlamak için önce cevap yazın.";
                return RedirectToAction("KurumKursSorular", new { id = kursId });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!KursSoruYorumTablolariVarMi(conn)) return RedirectToAction("KurumKursSorular", new { id = kursId });
                using (var cmd = new SqlCommand(@"
UPDATE s SET
  KurumCevapMetni = CASE WHEN @cevap <> N'' THEN @cevap ELSE s.KurumCevapMetni END,
  KurumCevapTarihi = CASE WHEN @cevap <> N'' THEN GETUTCDATE() ELSE s.KurumCevapTarihi END,
  KurumCevaplayanKullaniciId = CASE WHEN @cevap <> N'' THEN @kid ELSE s.KurumCevaplayanKullaniciId END,
  Yayinlandi = @pub
FROM dbo.KursSoru s
INNER JOIN dbo.Kurs k ON k.Id = s.KursId
WHERE s.Id = @sid AND k.Id = @kursId AND k.KurumId = @kurum", conn))
                {
                    cmd.Parameters.AddWithValue("@cevap", string.IsNullOrEmpty(kurumCevap) ? "" : kurumCevap);
                    cmd.Parameters.AddWithValue("@pub", publish ? 1 : 0);
                    cmd.Parameters.AddWithValue("@kid", kurumUserId);
                    cmd.Parameters.AddWithValue("@sid", soruId);
                    cmd.Parameters.AddWithValue("@kursId", kursId);
                    cmd.Parameters.AddWithValue("@kurum", kurumId);
                    if (cmd.ExecuteNonQuery() == 0)
                        return HttpNotFound();
                }
            }
            TempData["KurumKursMesaj"] = "Soru güncellendi.";
            return RedirectToAction("KurumKursSorular", new { id = kursId });
        }

        /// <summary>Eski form hedefi.</summary>
        [AuthorizeKurum]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KurumKursDersSoruKaydet(int kursId, int soruId, string kurumCevap)
            => KurumKursSoruKaydet(kursId, soruId, kurumCevap);

        private static bool KursSoruYorumTablolariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT CASE WHEN OBJECT_ID(N'dbo.KursSoru', N'U') IS NOT NULL
                AND OBJECT_ID(N'dbo.KursOgrenciYorum', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool KursVitrindeMi(SqlConnection conn, int kursId)
        {
            var arsivSel = KursArsivKolonlariVarMi(conn) ? ", CAST(ISNULL(ArsivlendiMi, 0) AS BIT)" : ", CAST(0 AS BIT)";
            using (var cmd = new SqlCommand("SELECT Aktif" + arsivSel + " FROM dbo.Kurs WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    var aktif = !r.IsDBNull(0) && r.GetBoolean(0);
                    var arsivli = !r.IsDBNull(1) && r.GetBoolean(1);
                    return aktif && !arsivli;
                }
            }
        }

        private static bool KurumLogoUrlKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kurum') AND name = N'LogoUrl'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool KullaniciProfilFotoUrlKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Kullanici') AND name = N'ProfilFotoUrl'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static decimal KurumToplamSatisGeliri(SqlConnection conn, int kurumId)
        {
            using (var cmd = new SqlCommand(@"
SELECT ISNULL(SUM(sk.Adet * sk.Fiyat), 0)
FROM dbo.SiparisKalem sk
INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
INNER JOIN dbo.Siparis s ON s.Id = sk.SiparisId AND s.Durum = 1
WHERE k.KurumId = @kid", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                return Convert.ToDecimal(cmd.ExecuteScalar());
            }
        }

        private static decimal KurumDonemSatisGeliri(SqlConnection conn, int kurumId, int gun)
        {
            using (var cmd = new SqlCommand(@"
SELECT ISNULL(SUM(sk.Adet * sk.Fiyat), 0)
FROM dbo.SiparisKalem sk
INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
INNER JOIN dbo.Siparis s ON s.Id = sk.SiparisId AND s.Durum = 1
WHERE k.KurumId = @kid AND s.OlusturmaTarihi >= DATEADD(day, -@gun, GETUTCDATE())", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                cmd.Parameters.AddWithValue("@gun", gun);
                return Convert.ToDecimal(cmd.ExecuteScalar());
            }
        }

        private static int KurumTamamlananSiparisSayisi(SqlConnection conn, int kurumId)
        {
            using (var cmd = new SqlCommand(@"
SELECT COUNT(DISTINCT s.Id)
FROM dbo.Siparis s
WHERE s.Durum = 1 AND EXISTS (
    SELECT 1 FROM dbo.SiparisKalem sk
    INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
    WHERE sk.SiparisId = s.Id AND k.KurumId = @kid)", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static int KurumSonGunSiparisSayisi(SqlConnection conn, int kurumId, int gun)
        {
            using (var cmd = new SqlCommand(@"
SELECT COUNT(DISTINCT s.Id)
FROM dbo.Siparis s
WHERE s.Durum = 1 AND s.OlusturmaTarihi >= DATEADD(day, -@gun, GETUTCDATE())
AND EXISTS (
    SELECT 1 FROM dbo.SiparisKalem sk
    INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
    WHERE sk.SiparisId = s.Id AND k.KurumId = @kid)", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                cmd.Parameters.AddWithValue("@gun", gun);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static int KurumKullaniciOkunmamisMesaj(SqlConnection conn, int kurumKullaniciId)
        {
            using (var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.KursOgrenciMesaj WHERE AliciKullaniciId=@id AND Okundu=0", conn))
            {
                cmd.Parameters.AddWithValue("@id", kurumKullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static bool KursOgrenciMesajTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursOgrenciMesaj'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool KurumOgrenciMesajTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KurumOgrenciMesaj'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool MesajlasmaAltyapisiHazir(SqlConnection conn)
        {
            return KursOgrenciMesajTablosuVarMi(conn) || KurumOgrenciMesajTablosuVarMi(conn);
        }

        private static bool KurumMesajlasmaAcikMi(SqlConnection conn, int kurumId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kurum WHERE Id=@id AND OnayDurumu=1", conn))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static bool OgrenciKullanicisiMi(SqlConnection conn, int kullaniciId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Id=@id AND Rol=0", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static int? GetKurumIletisimKullaniciIdByKurum(SqlConnection conn, int kurumId)
        {
            using (var cmd = new SqlCommand(@"SELECT TOP 1 k.OlusturanKullaniciId
FROM dbo.Kurs k WHERE k.KurumId=@kurumId AND k.OlusturanKullaniciId IS NOT NULL
ORDER BY k.Id", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                var o = cmd.ExecuteScalar();
                if (o != null && o != DBNull.Value) return Convert.ToInt32(o);
            }
            using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.Kullanici WHERE KurumId=@k AND Rol=1 ORDER BY Id", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                var o = cmd.ExecuteScalar();
                return o == null ? (int?)null : Convert.ToInt32(o);
            }
        }

        private static void DoldurKurumBilgi(SqlConnection conn, int kurumId, KursOgrenciSohbetViewModel model)
        {
            var slugSel = KurumSlugKolonuVarMi(conn) ? "ISNULL(Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            using (var cmd = new SqlCommand("SELECT Ad, " + slugSel + " FROM dbo.Kurum WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    model.KurumAd = r.IsDBNull(0) ? "" : r.GetString(0);
                    model.KurumSlug = r.IsDBNull(1) ? null : r.GetString(1);
                }
            }
        }

        private static void KurumOgrenciMesajEkle(SqlConnection conn, int kurumId, int gonderenId, int aliciId, string icerik, int? kaynakKursId)
        {
            using (var cmd = new SqlCommand(@"INSERT INTO dbo.KurumOgrenciMesaj (KurumId, GonderenKullaniciId, AliciKullaniciId, Icerik, KaynakKursId)
VALUES (@kurumId, @gonderen, @alici, @icerik, @kaynak)", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                cmd.Parameters.AddWithValue("@gonderen", gonderenId);
                cmd.Parameters.AddWithValue("@alici", aliciId);
                cmd.Parameters.AddWithValue("@icerik", icerik);
                cmd.Parameters.AddWithValue("@kaynak", (object)kaynakKursId ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        private static void BirlesikKurumOgrenciMesajlariYukle(SqlConnection conn, int kurumId, int tarafAId, int tarafBId, KursOgrenciSohbetViewModel model)
        {
            var list = new List<KursOgrenciMesajSatiriModel>();
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT m.Id, m.GonderenKullaniciId, m.Icerik, m.OlusturmaTarihi, g.Ad, g.Soyad, g.Rol
FROM dbo.KurumOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
WHERE m.KurumId = @kurumId
  AND ((m.GonderenKullaniciId = @a AND m.AliciKullaniciId = @b) OR (m.GonderenKullaniciId = @b AND m.AliciKullaniciId = @a))
ORDER BY m.OlusturmaTarihi", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@a", tarafAId);
                    cmd.Parameters.AddWithValue("@b", tarafBId);
                    list.AddRange(OkuMesajSatirlari(cmd));
                }
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT m.Id, m.GonderenKullaniciId, m.Icerik, m.OlusturmaTarihi, g.Ad, g.Soyad, g.Rol
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId = @kurumId
  AND ((m.GonderenKullaniciId = @a AND m.AliciKullaniciId = @b) OR (m.GonderenKullaniciId = @b AND m.AliciKullaniciId = @a))
ORDER BY m.OlusturmaTarihi", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@a", tarafAId);
                    cmd.Parameters.AddWithValue("@b", tarafBId);
                    list.AddRange(OkuMesajSatirlari(cmd));
                }
            }
            model.Mesajlar = list.OrderBy(x => x.OlusturmaTarihi).ThenBy(x => x.Id).ToList();
        }

        private static IEnumerable<KursOgrenciMesajSatiriModel> OkuMesajSatirlari(SqlCommand cmd)
        {
            var satirlar = new List<KursOgrenciMesajSatiriModel>();
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    var gAd = r.IsDBNull(4) ? "" : r.GetString(4).Trim();
                    var gSoy = r.IsDBNull(5) ? "" : r.GetString(5).Trim();
                    var gAdSoy = (gAd + " " + gSoy).Trim();
                    if (string.IsNullOrEmpty(gAdSoy))
                        gAdSoy = "Kullanici";
                    var rolVal = r.GetValue(6);
                    var rolB = rolVal is DBNull ? (byte)0 : Convert.ToByte(rolVal);
                    satirlar.Add(new KursOgrenciMesajSatiriModel
                    {
                        Id = r.GetInt32(0),
                        GonderenKullaniciId = r.GetInt32(1),
                        Icerik = r.IsDBNull(2) ? "" : r.GetString(2),
                        OlusturmaTarihi = r.GetDateTime(3),
                        GonderenAdSoyad = gAdSoy,
                        GonderenRol = rolB
                    });
                }
            }
            return satirlar;
        }

        private static void BirlesikMesajlariOkunduKurum(SqlConnection conn, int kurumId, int ogrenciId, int kurumUserId)
        {
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"UPDATE dbo.KurumOgrenciMesaj SET Okundu=1
WHERE KurumId=@kurumId AND AliciKullaniciId=@kurum AND GonderenKullaniciId=@ogr AND Okundu=0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@kurum", kurumUserId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.ExecuteNonQuery();
                }
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"UPDATE m SET Okundu=1
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId=@kurumId AND m.AliciKullaniciId=@kurum AND m.GonderenKullaniciId=@ogr AND m.Okundu=0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@kurum", kurumUserId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void BirlesikMesajlariOkunduOgrenci(SqlConnection conn, int kurumId, int ogrenciId)
        {
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"UPDATE m SET Okundu=1
FROM dbo.KurumOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
WHERE m.KurumId=@kurumId AND m.AliciKullaniciId=@ogr AND g.KurumId=@kurumId AND g.Rol=1 AND m.Okundu=0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.ExecuteNonQuery();
                }
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
UPDATE m SET Okundu = 1
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId = @kurumId AND m.AliciKullaniciId = @ogr
  AND g.KurumId = k.KurumId AND g.Rol = 1 AND m.Okundu = 0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static bool KursKurumaAitMi(SqlConnection conn, int kursId, int kurumId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kurs WHERE Id=@k AND KurumId=@kurumId", conn))
            {
                cmd.Parameters.AddWithValue("@k", kursId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static bool KursFavoriTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursFavori'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool KursYorumTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursOgrenciYorum'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool KursSoruTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursSoru'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool OgrenciKursaKayitliMi(SqlConnection conn, int kursId, int kullaniciId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.OgrenciKurs WHERE KursId=@k AND KullaniciId=@u", conn))
            {
                cmd.Parameters.AddWithValue("@k", kursId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static bool KullaniciKurumKullanicisiMi(SqlConnection conn, int kullaniciId, int kurumId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Id=@id AND KurumId=@kid AND Rol=1", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                cmd.Parameters.AddWithValue("@kid", kurumId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static int? GetKurumIletisimKullaniciId(SqlConnection conn, int kursId)
        {
            int? olusturan = null;
            int kurumId;
            using (var cmd = new SqlCommand("SELECT OlusturanKullaniciId, KurumId FROM dbo.Kurs WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    if (!r.IsDBNull(0)) olusturan = r.GetInt32(0);
                    kurumId = r.GetInt32(1);
                }
            }
            if (olusturan.HasValue) return olusturan;
            using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.Kullanici WHERE KurumId=@k AND Rol=1 ORDER BY Id", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                var o = cmd.ExecuteScalar();
                return o == null ? (int?)null : Convert.ToInt32(o);
            }
        }

        private static int OkunmamisKurumOgrenciMesajSayisi(SqlConnection conn, int kurumId, int ogrenciId, int kurumUserId)
        {
            var n = 0;
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.KurumOgrenciMesaj
WHERE KurumId=@kurumId AND GonderenKullaniciId=@ogr AND AliciKullaniciId=@kurum AND Okundu=0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.Parameters.AddWithValue("@kurum", kurumUserId);
                    n += Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId=@kurumId AND m.GonderenKullaniciId=@ogr AND m.AliciKullaniciId=@kurum AND m.Okundu=0", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                    cmd.Parameters.AddWithValue("@kurum", kurumUserId);
                    n += Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            return n;
        }

        private static void DoldurDigerTarafProfil(SqlConnection conn, int kullaniciId, KursOgrenciSohbetViewModel model)
        {
            using (var cmd = new SqlCommand("SELECT Ad, Soyad, Email, Telefon FROM dbo.Kullanici WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    var ad = r.IsDBNull(0) ? "" : r.GetString(0).Trim();
                    var soy = r.IsDBNull(1) ? "" : r.GetString(1).Trim();
                    model.DigerAdSoyad = (ad + " " + soy).Trim();
                    if (string.IsNullOrEmpty(model.DigerAdSoyad))
                        model.DigerAdSoyad = "Kullanici #" + kullaniciId;
                    model.DigerEmail = r.IsDBNull(2) ? null : r.GetString(2).Trim();
                    model.DigerTelefon = r.IsDBNull(3) ? null : r.GetString(3).Trim();
                }
            }
        }

        private static void DoldurKursAd(SqlConnection conn, int kursId, KursOgrenciSohbetViewModel model)
        {
            var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            using (var cmd = new SqlCommand("SELECT Ad, " + kursSlugSel + " FROM dbo.Kurs WHERE Id=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    model.KursAd = r.IsDBNull(0) ? "" : r.GetString(0);
                    model.KursSlug = r.IsDBNull(1) ? null : r.GetString(1);
                }
            }
        }

        /// <summary>Iki kullanici (ogrenci ve kurum temsilcisi) arasindaki mesajlari yukler; baska kurs kullanicilarinin yazismalarini karistirmaz.</summary>
        private static void MesajlariYukle(SqlConnection conn, int kursId, int tarafAId, int tarafBId, KursOgrenciSohbetViewModel model)
        {
            using (var cmd = new SqlCommand(@"
SELECT m.Id, m.GonderenKullaniciId, m.Icerik, m.OlusturmaTarihi, g.Ad, g.Soyad, g.Rol
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
WHERE m.KursId = @k
  AND ((m.GonderenKullaniciId = @a AND m.AliciKullaniciId = @b) OR (m.GonderenKullaniciId = @b AND m.AliciKullaniciId = @a))
ORDER BY m.OlusturmaTarihi", conn))
            {
                cmd.Parameters.AddWithValue("@k", kursId);
                cmd.Parameters.AddWithValue("@a", tarafAId);
                cmd.Parameters.AddWithValue("@b", tarafBId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var gAd = r.IsDBNull(4) ? "" : r.GetString(4).Trim();
                        var gSoy = r.IsDBNull(5) ? "" : r.GetString(5).Trim();
                        var gAdSoy = (gAd + " " + gSoy).Trim();
                        if (string.IsNullOrEmpty(gAdSoy))
                            gAdSoy = "Kullanici";
                        var rolVal = r.GetValue(6);
                        var rolB = rolVal is DBNull ? (byte)0 : Convert.ToByte(rolVal);
                        model.Mesajlar.Add(new KursOgrenciMesajSatiriModel
                        {
                            Id = r.GetInt32(0),
                            GonderenKullaniciId = r.GetInt32(1),
                            Icerik = r.IsDBNull(2) ? "" : r.GetString(2),
                            OlusturmaTarihi = r.GetDateTime(3),
                            GonderenAdSoyad = gAdSoy,
                            GonderenRol = rolB
                        });
                    }
                }
            }
        }

        private static void MesajlariOkunduIsaretleKurum(SqlConnection conn, int kursId, int ogrenciId, int kurumUserId)
        {
            using (var cmd = new SqlCommand(@"UPDATE dbo.KursOgrenciMesaj SET Okundu=1
WHERE KursId=@k AND AliciKullaniciId=@kurum AND GonderenKullaniciId=@ogr AND Okundu=0", conn))
            {
                cmd.Parameters.AddWithValue("@k", kursId);
                cmd.Parameters.AddWithValue("@kurum", kurumUserId);
                cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void MesajlariOkunduIsaretleOgrenci(SqlConnection conn, int kursId, int ogrenciId)
        {
            using (var cmd = new SqlCommand(@"
UPDATE m SET Okundu = 1
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kullanici g ON g.Id = m.GonderenKullaniciId
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE m.KursId = @kursId AND m.AliciKullaniciId = @ogr
  AND g.KurumId = k.KurumId AND g.Rol = 1 AND m.Okundu = 0", conn))
            {
                cmd.Parameters.AddWithValue("@kursId", kursId);
                cmd.Parameters.AddWithValue("@ogr", ogrenciId);
                cmd.ExecuteNonQuery();
            }
        }

        private static List<KurumKursModel> GetKurslarForKurum(SqlConnection conn, int kurumId, int? kurumUserId = null)
        {
            var list = new List<KurumKursModel>();
            var konumK = KursKonumKolonlariVarMi(conn);
            var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT), k.ArsivTarihi"
                : ", CAST(0 AS BIT), CAST(NULL AS DATETIME)";
            var ekKonum = konumK ? ", k.KonumIlce, k.KonumSehir" : "";
            var urunK = KurumUrunTablolariVarMi(conn);
            var ilanK = KursIlanKolonlariVarMi(conn);
            var urunSel = urunK ? ", k.UrunId, ISNULL(ku2.Ad, N'')" : ", CAST(NULL AS INT), CAST(N'' AS NVARCHAR(300))";
            var ilanSel = ilanK ? ", k.Kontenjan, k.IlanBaslangicTarihi, k.IlanBitisTarihi, k.IlanEkAciklama" : ", CAST(NULL AS INT), CAST(NULL AS DATETIME), CAST(NULL AS DATETIME), CAST(NULL AS NVARCHAR(MAX))";
            var urunJoin = urunK ? "LEFT JOIN dbo.KurumUrun ku2 ON ku2.Id = k.UrunId" : "";
            using (var cmd = new SqlCommand($@"
SELECT k.Id, k.Ad, {kursSlugSel}, k.KisaAciklama, k.Fiyat, k.Aktif, k.OlusturmaTarihi, k.Online,
    son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi,
    (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrCnt{arsivSel}{ekKonum}{urunSel}{ilanSel}
FROM dbo.Kurs k
{urunJoin}
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
WHERE k.KurumId = @kurumId
ORDER BY k.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var m = new KurumKursModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            KisaAciklama = r.IsDBNull(3) ? null : r.GetString(3),
                            Fiyat = r.GetDecimal(4),
                            Aktif = !r.IsDBNull(5) && r.GetBoolean(5),
                            OlusturmaTarihi = r.GetDateTime(6),
                            Online = !r.IsDBNull(7) && r.GetBoolean(7),
                            SonOnayDurumu = r.IsDBNull(8) ? (byte?)null : r.GetByte(8),
                            SonOnayNotu = r.IsDBNull(9) ? null : r.GetString(9),
                            SonOnayTalepTarihi = r.IsDBNull(10) ? (DateTime?)null : r.GetDateTime(10),
                            SonOnayIslemTarihi = r.IsDBNull(11) ? (DateTime?)null : r.GetDateTime(11),
                            OgrenciSayisi = r.IsDBNull(12) ? 0 : Convert.ToInt32(r.GetValue(12)),
                            ArsivlendiMi = !r.IsDBNull(13) && r.GetBoolean(13),
                            ArsivTarihi = r.IsDBNull(14) ? (DateTime?)null : r.GetDateTime(14)
                        };
                        var idx = 15;
                        if (konumK)
                        {
                            m.KonumIlce = r.IsDBNull(idx) ? null : r.GetString(idx);
                            m.KonumSehir = r.IsDBNull(idx + 1) ? null : r.GetString(idx + 1);
                            idx += 2;
                        }
                        m.UrunId = r.IsDBNull(idx) ? (int?)null : r.GetInt32(idx);
                        m.UrunAd = r.IsDBNull(idx + 1) ? null : r.GetString(idx + 1);
                        m.Kontenjan = r.IsDBNull(idx + 2) ? (int?)null : Convert.ToInt32(r.GetValue(idx + 2));
                        m.IlanBaslangicTarihi = r.IsDBNull(idx + 3) ? (DateTime?)null : r.GetDateTime(idx + 3);
                        m.IlanBitisTarihi = r.IsDBNull(idx + 4) ? (DateTime?)null : r.GetDateTime(idx + 4);
                        m.IlanEkAciklama = r.IsDBNull(idx + 5) ? null : r.GetString(idx + 5);
                        list.Add(m);
                    }
                }
            }
            KurumKursPerformanslariniDoldur(conn, kurumId, list, kurumUserId);
            DoldurAcikArtirmaOzetleri(conn, list);
            return list;
        }

        private static KurumKursModel GetKursDetayForKurum(SqlConnection conn, int kursId, int kurumId, int? kurumUserId = null)
        {
            var konumK = KursKonumKolonlariVarMi(conn);
            var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT), k.ArsivTarihi"
                : ", CAST(0 AS BIT), CAST(NULL AS DATETIME)";
            var ekKonum = konumK ? ", k.KonumIlce, k.KonumSehir, k.KonumAdres, k.KonumEnlem, k.KonumBoylam" : "";
            var urunK = KurumUrunTablolariVarMi(conn);
            var ilanK = KursIlanKolonlariVarMi(conn);
            var urunSel = urunK ? ", k.UrunId, ISNULL(ku2.Ad, N'')" : ", CAST(NULL AS INT), CAST(N'' AS NVARCHAR(300))";
            var ilanSel = ilanK ? ", k.Kontenjan, k.IlanBaslangicTarihi, k.IlanBitisTarihi, k.IlanEkAciklama" : ", CAST(NULL AS INT), CAST(NULL AS DATETIME), CAST(NULL AS DATETIME), CAST(NULL AS NVARCHAR(MAX))";
            var urunJoin = urunK ? "LEFT JOIN dbo.KurumUrun ku2 ON ku2.Id = k.UrunId" : "";
            KurumKursModel model = null;
            using (var cmd = new SqlCommand($@"
SELECT k.Id, k.Ad, {kursSlugSel}, k.KisaAciklama, k.Aciklama, k.Fiyat, k.Aktif, k.OlusturmaTarihi, k.Online, k.KapakGorsel,
    son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi,
    (SELECT COUNT(1) FROM dbo.OgrenciKurs okc WHERE okc.KursId = k.Id) AS OgrCnt{arsivSel}{ekKonum}{urunSel}{ilanSel}
FROM dbo.Kurs k
{urunJoin}
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
WHERE k.Id = @kid AND k.KurumId = @kurumId", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    model = new KurumKursModel
                    {
                        Id = r.GetInt32(0),
                        Ad = r.GetString(1),
                        Slug = r.IsDBNull(2) ? null : r.GetString(2),
                        KisaAciklama = r.IsDBNull(3) ? null : r.GetString(3),
                        Aciklama = r.IsDBNull(4) ? null : r.GetString(4),
                        Fiyat = r.GetDecimal(5),
                        Aktif = !r.IsDBNull(6) && r.GetBoolean(6),
                        OlusturmaTarihi = r.GetDateTime(7),
                        Online = !r.IsDBNull(8) && r.GetBoolean(8),
                        KapakGorsel = r.IsDBNull(9) ? null : r.GetString(9),
                        SonOnayDurumu = r.IsDBNull(10) ? (byte?)null : r.GetByte(10),
                        SonOnayNotu = r.IsDBNull(11) ? null : r.GetString(11),
                        SonOnayTalepTarihi = r.IsDBNull(12) ? (DateTime?)null : r.GetDateTime(12),
                        SonOnayIslemTarihi = r.IsDBNull(13) ? (DateTime?)null : r.GetDateTime(13),
                        OgrenciSayisi = r.IsDBNull(14) ? 0 : Convert.ToInt32(r.GetValue(14)),
                        ArsivlendiMi = !r.IsDBNull(15) && r.GetBoolean(15),
                        ArsivTarihi = r.IsDBNull(16) ? (DateTime?)null : r.GetDateTime(16)
                    };
                    var idx = 17;
                    if (konumK)
                    {
                        model.KonumIlce = r.IsDBNull(idx) ? null : r.GetString(idx);
                        model.KonumSehir = r.IsDBNull(idx + 1) ? null : r.GetString(idx + 1);
                        model.KonumAdres = r.IsDBNull(idx + 2) ? null : r.GetString(idx + 2);
                        model.KonumEnlem = r.IsDBNull(idx + 3) ? (decimal?)null : r.GetDecimal(idx + 3);
                        model.KonumBoylam = r.IsDBNull(idx + 4) ? (decimal?)null : r.GetDecimal(idx + 4);
                        idx += 5;
                    }
                    model.UrunId = r.IsDBNull(idx) ? (int?)null : r.GetInt32(idx);
                    model.UrunAd = r.IsDBNull(idx + 1) ? null : r.GetString(idx + 1);
                    model.Kontenjan = r.IsDBNull(idx + 2) ? (int?)null : Convert.ToInt32(r.GetValue(idx + 2));
                    model.IlanBaslangicTarihi = r.IsDBNull(idx + 3) ? (DateTime?)null : r.GetDateTime(idx + 3);
                    model.IlanBitisTarihi = r.IsDBNull(idx + 4) ? (DateTime?)null : r.GetDateTime(idx + 4);
                    model.IlanEkAciklama = r.IsDBNull(idx + 5) ? null : r.GetString(idx + 5);
                }
            }
            KurumKursPerformanslariniDoldur(conn, kurumId, new List<KurumKursModel> { model }, kurumUserId);
            DoldurAcikArtirmaOzetleri(conn, new List<KurumKursModel> { model });
            return model;
        }

        private static void DoldurAcikArtirmaOzetleri(SqlConnection conn, IList<KurumKursModel> kurslar)
        {
            if (kurslar == null || kurslar.Count == 0) return;
            if (!AuctionRepository.KursSatisTipiKolonuVarMi(conn)) return;

            var lookup = kurslar.ToDictionary(x => x.Id, x => x);
            var ids = string.Join(",", lookup.Keys);
            using (var cmd = new SqlCommand(@"
SELECT k.Id, ISNULL(k.SatisTipi, 0),
       a.Id, a.Slug, a.Durum, a.BaslangicTarihi, a.BitisTarihi, a.AciklanmaTarihi, a.SonGecerliTeklifTutari, a.DepozitoTutari, a.KazananSayisi
FROM dbo.Kurs k
LEFT JOIN dbo.AcikArtirma a ON a.KursId = k.Id
WHERE k.Id IN (" + ids + ")", conn))
            {
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var id = r.GetInt32(0);
                        KurumKursModel item;
                        if (!lookup.TryGetValue(id, out item)) continue;
                        item.SatisTipi = r.GetByte(1);
                        item.AcikArtirmaMi = AuctionHelper.IsAuctionSaleType(item.SatisTipi);
                        item.AuctionId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2);
                        item.AuctionSlug = r.IsDBNull(3) ? null : r.GetString(3);
                        item.AuctionDurum = r.IsDBNull(4) ? (byte?)null : r.GetByte(4);
                        item.AuctionBaslangicTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5);
                        item.AuctionBitisTarihi = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6);
                        item.AuctionAciklanmaTarihi = r.IsDBNull(7) ? (DateTime?)null : r.GetDateTime(7);
                        item.AuctionCurrentBid = r.IsDBNull(8) ? (decimal?)null : r.GetDecimal(8);
                        item.AuctionDeposit = r.IsDBNull(9) ? (decimal?)null : r.GetDecimal(9);
                        item.AuctionWinnerCount = r.IsDBNull(10) ? 0 : r.GetInt32(10);
                    }
                }
            }
        }

        private static void KurumKursPerformanslariniDoldur(SqlConnection conn, int kurumId, IList<KurumKursModel> kurslar, int? kurumUserId = null)
        {
            if (kurslar == null || kurslar.Count == 0) return;
            var lookup = kurslar.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());

            if (KursFavoriTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT kf.KursId, COUNT(1)
FROM dbo.KursFavori kf
INNER JOIN dbo.Kurs k ON k.Id = kf.KursId
WHERE k.KurumId = @kurumId
GROUP BY kf.KursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var kursId = r.GetInt32(0);
                            if (lookup.ContainsKey(kursId))
                                lookup[kursId].FavoriSayisi = Convert.ToInt32(r.GetValue(1));
                        }
                    }
                }
            }

            if (KursYorumTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT y.KursId, COUNT(1), AVG(CAST(y.Puan AS DECIMAL(10,2)))
FROM dbo.KursOgrenciYorum y
INNER JOIN dbo.Kurs k ON k.Id = y.KursId
WHERE k.KurumId = @kurumId
GROUP BY y.KursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var kursId = r.GetInt32(0);
                            if (!lookup.ContainsKey(kursId)) continue;
                            lookup[kursId].DegerlendirmeSayisi = Convert.ToInt32(r.GetValue(1));
                            lookup[kursId].OrtalamaPuan = r.IsDBNull(2) ? (decimal?)null : Math.Round(Convert.ToDecimal(r.GetValue(2)), 1);
                        }
                    }
                }
            }

            if (KursSoruTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT s.KursId, COUNT(1)
FROM dbo.KursSoru s
INNER JOIN dbo.Kurs k ON k.Id = s.KursId
WHERE k.KurumId = @kurumId
  AND (s.KurumCevapMetni IS NULL OR LTRIM(RTRIM(s.KurumCevapMetni)) = N'')
GROUP BY s.KursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var kursId = r.GetInt32(0);
                            if (lookup.ContainsKey(kursId))
                                lookup[kursId].BekleyenSoruSayisi = Convert.ToInt32(r.GetValue(1));
                        }
                    }
                }
            }

            if (kurumUserId.HasValue && KursOgrenciMesajTablosuVarMi(conn))
            {
                using (var cmd = new SqlCommand(@"
SELECT m.KursId, COUNT(1)
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId = @kurumId
  AND m.AliciKullaniciId = @kurumUserId
  AND m.Okundu = 0
GROUP BY m.KursId", conn))
                {
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@kurumUserId", kurumUserId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var kursId = r.GetInt32(0);
                            if (lookup.ContainsKey(kursId))
                                lookup[kursId].OkunmamisMesajSayisi = Convert.ToInt32(r.GetValue(1));
                        }
                    }
                }
            }
        }

        private static string BuildKurumOgrenciMesajUnionSql(SqlConnection conn)
        {
            var parts = new List<string>();
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                parts.Add(@"
SELECT m.KurumId,
    CASE WHEN m.GonderenKullaniciId = @kurumUserId THEN m.AliciKullaniciId ELSE m.GonderenKullaniciId END AS OgrenciId,
    m.OlusturmaTarihi, m.Icerik, m.AliciKullaniciId, m.GonderenKullaniciId, m.Okundu, m.KaynakKursId AS KaynakKursId
FROM dbo.KurumOgrenciMesaj m
WHERE m.KurumId = @kurumId AND (m.GonderenKullaniciId = @kurumUserId OR m.AliciKullaniciId = @kurumUserId)");
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                parts.Add(@"
SELECT k.KurumId,
    CASE WHEN m.GonderenKullaniciId = @kurumUserId THEN m.AliciKullaniciId ELSE m.GonderenKullaniciId END AS OgrenciId,
    m.OlusturmaTarihi, m.Icerik, m.AliciKullaniciId, m.GonderenKullaniciId, m.Okundu, m.KursId AS KaynakKursId
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE k.KurumId = @kurumId AND (m.GonderenKullaniciId = @kurumUserId OR m.AliciKullaniciId = @kurumUserId)");
            }
            return string.Join(" UNION ALL ", parts);
        }

        private static string BuildOgrenciMesajUnionSql(SqlConnection conn)
        {
            var parts = new List<string>();
            if (KurumOgrenciMesajTablosuVarMi(conn))
            {
                parts.Add(@"
SELECT m.KurumId, m.OlusturmaTarihi, m.Icerik, m.AliciKullaniciId, m.GonderenKullaniciId, m.Okundu, m.KaynakKursId
FROM dbo.KurumOgrenciMesaj m
WHERE m.GonderenKullaniciId = @u OR m.AliciKullaniciId = @u");
            }
            if (KursOgrenciMesajTablosuVarMi(conn))
            {
                parts.Add(@"
SELECT k.KurumId, m.OlusturmaTarihi, m.Icerik, m.AliciKullaniciId, m.GonderenKullaniciId, m.Okundu, m.KursId AS KaynakKursId
FROM dbo.KursOgrenciMesaj m
INNER JOIN dbo.Kurs k ON k.Id = m.KursId
WHERE m.GonderenKullaniciId = @u OR m.AliciKullaniciId = @u");
            }
            return string.Join(" UNION ALL ", parts);
        }

        private static List<OgrenciMesajOzetViewModel> GetOgrenciMesajOzetleri(SqlConnection conn, int kullaniciId)
        {
            var list = new List<OgrenciMesajOzetViewModel>();
            var tumSql = BuildOgrenciMesajUnionSql(conn);
            if (string.IsNullOrEmpty(tumSql)) return list;
            var kurumSlugSel = KurumSlugKolonuVarMi(conn) ? "ISNULL(ku.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            var logoSel = KurumLogoUrlSelectForJoin(conn);
            var sql = @"
WITH Tum AS (" + tumSql + @"),
Ozet AS (
    SELECT KurumId, MAX(OlusturmaTarihi) AS SonTarih
    FROM Tum
    GROUP BY KurumId
)
SELECT ku.Id, ku.Ad, " + kurumSlugSel + @", " + logoSel + @",
       o.SonTarih, son.Icerik, son.KaynakKursId, ISNULL(k.Ad, N''),
       (SELECT COUNT(1) FROM Tum t
        INNER JOIN dbo.Kullanici g ON g.Id = t.GonderenKullaniciId AND g.Rol = 1 AND g.KurumId = ku.Id
        WHERE t.KurumId = ku.Id AND t.AliciKullaniciId = @u AND t.Okundu = 0) AS Okunmamis
FROM Ozet o
INNER JOIN dbo.Kurum ku ON ku.Id = o.KurumId
OUTER APPLY (
    SELECT TOP 1 t.Icerik, t.KaynakKursId
    FROM Tum t
    WHERE t.KurumId = o.KurumId
    ORDER BY t.OlusturmaTarihi DESC
) son
LEFT JOIN dbo.Kurs k ON k.Id = son.KaynakKursId
ORDER BY o.SonTarih DESC";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var sonMesaj = r.IsDBNull(5) ? null : r.GetString(5);
                        if (!string.IsNullOrWhiteSpace(sonMesaj) && sonMesaj.Length > 120)
                            sonMesaj = sonMesaj.Substring(0, 117) + "...";
                        list.Add(new OgrenciMesajOzetViewModel
                        {
                            KurumId = r.GetInt32(0),
                            KurumAd = r.IsDBNull(1) ? "" : r.GetString(1),
                            KurumSlug = r.IsDBNull(2) ? null : r.GetString(2),
                            KapakGorsel = r.IsDBNull(3) ? "" : r.GetString(3),
                            SonMesajTarihi = r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4),
                            SonMesajOzet = sonMesaj,
                            SonKaynakKursId = r.IsDBNull(6) ? (int?)null : r.GetInt32(6),
                            SonKaynakKursAd = r.IsDBNull(7) ? null : r.GetString(7),
                            OkunmamisMesajSayisi = r.IsDBNull(8) ? 0 : Convert.ToInt32(r.GetValue(8)),
                            MesajlasmaHazir = true
                        });
                    }
                }
            }
            return list;
        }

        private static List<KurumMesajOzetSatiriModel> GetKurumMesajOzetleri(SqlConnection conn, int kurumId, int kurumUserId)
        {
            var list = new List<KurumMesajOzetSatiriModel>();
            var tumSql = BuildKurumOgrenciMesajUnionSql(conn);
            if (string.IsNullOrEmpty(tumSql)) return list;
            using (var cmd = new SqlCommand(@"
WITH Tum AS (" + tumSql + @"),
Ozet AS (
    SELECT OgrenciId,
        SUM(CASE WHEN AliciKullaniciId = @kurumUserId AND Okundu = 0 THEN 1 ELSE 0 END) AS Okunmamis,
        MAX(OlusturmaTarihi) AS SonMesajTarihi
    FROM Tum
    GROUP BY OgrenciId
)
SELECT o.OgrenciId, u.Ad, u.Soyad, o.Okunmamis, o.SonMesajTarihi, son.Icerik, son.KaynakKursId, ISNULL(k.Ad, N'')
FROM Ozet o
INNER JOIN dbo.Kullanici u ON u.Id = o.OgrenciId AND u.Rol = 0
OUTER APPLY (
    SELECT TOP 1 t.Icerik, t.KaynakKursId
    FROM Tum t
    WHERE t.OgrenciId = o.OgrenciId
    ORDER BY t.OlusturmaTarihi DESC
) son
LEFT JOIN dbo.Kurs k ON k.Id = son.KaynakKursId
ORDER BY o.SonMesajTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                cmd.Parameters.AddWithValue("@kurumUserId", kurumUserId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var ozet = r.IsDBNull(5) ? null : r.GetString(5);
                        if (!string.IsNullOrWhiteSpace(ozet) && ozet.Length > 140)
                            ozet = ozet.Substring(0, 137) + "...";
                        list.Add(new KurumMesajOzetSatiriModel
                        {
                            OgrenciId = r.GetInt32(0),
                            OgrenciAdSoyad = r.GetString(1) + " " + r.GetString(2),
                            Okunmamis = Convert.ToInt32(r.GetValue(3)),
                            SonMesajTarihi = r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4),
                            SonMesajOzeti = ozet,
                            SonKaynakKursId = r.IsDBNull(6) ? (int?)null : r.GetInt32(6),
                            SonKaynakKursAd = r.IsDBNull(7) ? null : r.GetString(7),
                            KursId = r.IsDBNull(6) ? 0 : r.GetInt32(6),
                            KursAd = r.IsDBNull(7) ? null : r.GetString(7)
                        });
                    }
                }
            }
            return list;
        }

        private static KursDuzenlemeRow GetKursDuzenlemeRow(SqlConnection conn, int kursId, int kurumId)
        {
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(ArsivlendiMi, 0) AS BIT)"
                : ", CAST(0 AS BIT)";
            using (var cmd = new SqlCommand("SELECT Aktif, KapakGorsel, KategoriId" + arsivSel + " FROM dbo.Kurs WHERE Id=@id AND KurumId=@kurumId", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new KursDuzenlemeRow
                    {
                        Aktif = !r.IsDBNull(0) && r.GetBoolean(0),
                        KapakGorsel = r.IsDBNull(1) ? null : r.GetString(1),
                        KategoriId = r.GetInt32(2),
                        ArsivlendiMi = !r.IsDBNull(3) && r.GetBoolean(3)
                    };
                }
            }
        }

        private static bool SonYayinTalebiBeklemedeMi(SqlConnection conn, int kursId)
        {
            using (var cmd = new SqlCommand(@"SELECT TOP 1 Durum FROM dbo.KursYayinOnayi WHERE KursId=@id ORDER BY TalepTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull) return false;
                return Convert.ToByte(o) == 0;
            }
        }

        private bool ResolveAuctionSelection(bool? acikArtirmaKursu)
        {
            if (acikArtirmaKursu.HasValue) return acikArtirmaKursu.Value;
            var raw = Request?.Form["acikArtirmaKursu"];
            return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, "on", StringComparison.OrdinalIgnoreCase);
        }

        private static List<KurumUrunModel> GetUrunlerForKurum(SqlConnection conn, int kurumId)
        {
            var list = new List<KurumUrunModel>();
            if (!KurumUrunTablolariVarMi(conn)) return list;
            using (var cmd = new SqlCommand(@"
SELECT Id, Ad, KisaAciklama, Aciklama, Fiyat, Online, KategoriId, KapakGorsel, Slug, Aktif,
       KonumSehir, KonumIlce, KonumAdres, KonumEnlem, KonumBoylam, OlusturmaTarihi, GuncellemeTarihi
FROM dbo.KurumUrun
WHERE KurumId = @kurumId
ORDER BY OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumUrunModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            KisaAciklama = r.IsDBNull(2) ? null : r.GetString(2),
                            Aciklama = r.IsDBNull(3) ? null : r.GetString(3),
                            Fiyat = r.IsDBNull(4) ? (decimal?)null : r.GetDecimal(4),
                            Online = !r.IsDBNull(5) && r.GetBoolean(5),
                            KategoriId = r.IsDBNull(6) ? (int?)null : r.GetInt32(6),
                            KapakGorsel = r.IsDBNull(7) ? null : r.GetString(7),
                            Slug = r.IsDBNull(8) ? null : r.GetString(8),
                            Aktif = !r.IsDBNull(9) && r.GetBoolean(9),
                            KonumSehir = r.IsDBNull(10) ? null : r.GetString(10),
                            KonumIlce = r.IsDBNull(11) ? null : r.GetString(11),
                            KonumAdres = r.IsDBNull(12) ? null : r.GetString(12),
                            KonumEnlem = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                            KonumBoylam = r.IsDBNull(14) ? (decimal?)null : r.GetDecimal(14),
                            OlusturmaTarihi = r.GetDateTime(15),
                            GuncellemeTarihi = r.IsDBNull(16) ? (DateTime?)null : r.GetDateTime(16)
                        });
                    }
                }
            }
            return list;
        }

        private static List<KurumIzinliUrunModel> GetIzinliUrunlerForKurum(SqlConnection conn, int kurumId)
        {
            var list = new List<KurumIzinliUrunModel>();
            if (!UrunIlanV2TablolariVarMi(conn)) return list;
            var silUrunSql = UrunSilindiMiKolonuVarMi(conn) ? " AND ISNULL(u.SilindiMi,0)=0" : "";
            var urunNotSel = UrunKurumIcinNotKolonuVarMi(conn) ? "ISNULL(u.KurumIcinNot, N'')" : "CAST(N'' AS NVARCHAR(MAX))";
            using (var cmd = new SqlCommand(@"
SELECT u.Id, u.Ad, ISNULL(u.Slug,N''), ISNULL(u.KisaAciklama,N''), ISNULL(u.Aciklama,N''), ISNULL(u.VarsayilanFiyat,0),
       u.KategoriId, ISNULL(k.Ad, N'Kategori'), u.Online, ISNULL(u.KapakGorsel,N''), u.Aktif,
       " + urunNotSel + @"
FROM dbo.KurumUrunYetki ky
INNER JOIN dbo.Urun u ON u.Id = ky.UrunId
LEFT JOIN dbo.Kategori k ON k.Id = u.KategoriId
WHERE ky.KurumId = @kurumId AND ky.Aktif = 1 AND u.Aktif = 1" + silUrunSql + @"
ORDER BY u.Ad", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumIzinliUrunModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.GetString(2),
                            KisaAciklama = r.GetString(3),
                            Aciklama = r.GetString(4),
                            VarsayilanFiyat = r.GetDecimal(5),
                            KategoriId = r.GetInt32(6),
                            KategoriAd = r.GetString(7),
                            Online = r.GetBoolean(8),
                            KapakGorsel = r.GetString(9),
                            Aktif = r.GetBoolean(10),
                            KurumIcinNot = r.IsDBNull(11) ? "" : r.GetString(11)
                        });
                    }
                }
            }
            return list;
        }

        private static List<KurumIlanModel> GetIlanlarForKurum(SqlConnection conn, int kurumId, KurumIlanListeFiltresi? listeFiltresi = null)
        {
            var list = new List<KurumIlanModel>();
            if (!UrunIlanV2TablolariVarMi(conn)) return list;
            var taslakSel = IlanTaslakMiKolonuVarMi(conn) ? "CAST(ISNULL(i.TaslakMi,0) AS BIT)" : "CAST(0 AS BIT)";
            var silindiSel = IlanSilindiMiKolonuVarMi(conn) ? "CAST(ISNULL(i.SilindiMi,0) AS BIT)" : "CAST(0 AS BIT)";
            var hemenAlSel = IlanHemenAlFiyatKolonuVarMi(conn) ? "i.HemenAlFiyat" : "CAST(NULL AS DECIMAL(18,2))";
            var mpIlanSel = MarketplaceCheckoutHelper.IlanMarketplaceCheckoutIzniKolonuVarMi(conn)
                ? "CAST(ISNULL(i.MarketplaceCheckoutIzni, 1) AS BIT)"
                : "CAST(1 AS BIT)";
            var yayinEkHazir = IlanYayinEkOdemeKolonlariVarMi(conn);
            var yayinEkSel = yayinEkHazir
                ? "CAST(ISNULL(i.YayinEkUcretOdendiMi,1) AS BIT), i.YayinEkUcretToplamTry, CAST(ISNULL(i.YayinBekleyenSliderHero,0) AS BIT)"
                : "CAST(1 AS BIT), CAST(NULL AS DECIMAL(18,2)), CAST(0 AS BIT)";
            var onayHazir = IlanOnayHelper.KolonlarHazirMi(conn);
            var onaySel = onayHazir
                ? "CAST(ISNULL(i.OnayDurumu,1) AS TINYINT), ISNULL(i.OnayNotu, N'')"
                : "CAST(1 AS TINYINT), CAST(N'' AS NVARCHAR(500))";

            var silKolon = IlanSilindiMiKolonuVarMi(conn);
            var taslakKolon = IlanTaslakMiKolonuVarMi(conn);
            var ekWhere = "";
            if (listeFiltresi.HasValue)
            {
                switch (listeFiltresi.Value)
                {
                    case KurumIlanListeFiltresi.Tum:
                        if (silKolon) ekWhere += " AND ISNULL(i.SilindiMi,0)=0";
                        break;
                    case KurumIlanListeFiltresi.TaslakVeyaPasif:
                        if (silKolon) ekWhere += " AND ISNULL(i.SilindiMi,0)=0";
                        if (taslakKolon)
                            ekWhere += " AND (ISNULL(i.TaslakMi,0)=1 OR i.Aktif=0)";
                        else
                            ekWhere += " AND i.Aktif=0";
                        break;
                    case KurumIlanListeFiltresi.Gecmis:
                        var parcalar = new List<string>
                        {
                            "(i.IlanBitisTarihi IS NOT NULL AND i.IlanBitisTarihi < GETUTCDATE())"
                        };
                        if (silKolon) parcalar.Insert(0, "ISNULL(i.SilindiMi,0)=1");
                        ekWhere += " AND (" + string.Join(" OR ", parcalar) + ")";
                        break;
                }
            }

            using (var cmd = new SqlCommand(@"
SELECT i.Id, i.KurumId, i.UrunId, i.KursId, i.Baslik, ISNULL(i.Slug,N''), ISNULL(i.KisaAciklama,N''), ISNULL(i.Aciklama,N''),
       i.Fiyat, i.Kontenjan, i.IlanBaslangicTarihi, i.IlanBitisTarihi, ISNULL(i.IlanEkAciklama,N''), ISNULL(i.KapakGorsel,N''), i.Online, i.Aktif, i.SatisTipi,
       i.OlusturmaTarihi, i.GuncellemeTarihi, ISNULL(u.Ad,N''), ISNULL(k.Ad,N''), u.KategoriId,
       " + taslakSel + ", " + silindiSel + ", " + hemenAlSel + @" AS HemenAlFiyatRaw,
       " + mpIlanSel + @" AS MpCheckoutRaw,
       " + yayinEkSel + @",
       " + onaySel + @"
FROM dbo.Ilan i
INNER JOIN dbo.Urun u ON u.Id = i.UrunId
LEFT JOIN dbo.Kategori k ON k.Id = u.KategoriId
WHERE i.KurumId = @kurumId" + ekWhere + @"
ORDER BY i.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumIlanModel
                        {
                            Id = r.GetInt32(0),
                            KurumId = r.GetInt32(1),
                            UrunId = r.GetInt32(2),
                            KursId = r.IsDBNull(3) ? (int?)null : r.GetInt32(3),
                            Baslik = r.GetString(4),
                            Slug = r.GetString(5),
                            KisaAciklama = r.GetString(6),
                            Aciklama = r.GetString(7),
                            Fiyat = r.GetDecimal(8),
                            Kontenjan = r.IsDBNull(9) ? (int?)null : Convert.ToInt32(r.GetValue(9)),
                            IlanBaslangicTarihi = r.IsDBNull(10) ? (DateTime?)null : r.GetDateTime(10),
                            IlanBitisTarihi = r.IsDBNull(11) ? (DateTime?)null : r.GetDateTime(11),
                            IlanEkAciklama = r.GetString(12),
                            KapakGorsel = r.GetString(13),
                            Online = r.GetBoolean(14),
                            Aktif = r.GetBoolean(15),
                            SatisTipi = r.GetByte(16),
                            OlusturmaTarihi = r.GetDateTime(17),
                            GuncellemeTarihi = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18),
                            UrunAd = r.GetString(19),
                            KategoriAd = r.GetString(20),
                            KategoriId = r.GetInt32(21),
                            TaslakMi = !r.IsDBNull(22) && r.GetBoolean(22),
                            SilindiMi = !r.IsDBNull(23) && r.GetBoolean(23),
                            HemenAlFiyat = r.IsDBNull(24) ? (decimal?)null : r.GetDecimal(24),
                            MarketplaceCheckoutIzni = !r.IsDBNull(25) && r.GetBoolean(25),
                            YayinEkUcretOdendiMi = !r.IsDBNull(26) && r.GetBoolean(26),
                            YayinEkUcretToplamTry = r.IsDBNull(27) ? (decimal?)null : r.GetDecimal(27),
                            YayinBekleyenSliderHero = !r.IsDBNull(28) && r.GetBoolean(28),
                            OnayDurumu = r.IsDBNull(29) ? (byte)1 : r.GetByte(29),
                            OnayNotu = r.IsDBNull(30) ? null : r.GetString(30)
                        });
                    }
                }
            }
            return list;
        }

        private static string BuildUniqueIlanSlug(SqlConnection conn, string ad, int? currentId = null, SqlTransaction tran = null)
        {
            var baseSlug = AuctionHelper.BuildSlug(ad);
            if (string.IsNullOrWhiteSpace(baseSlug)) baseSlug = "ilan";
            var slug = baseSlug;
            var i = 2;
            while (true)
            {
                using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Ilan WHERE Slug=@slug" + (currentId.HasValue ? " AND Id<>@id" : ""), conn, tran))
                {
                    cmd.Parameters.AddWithValue("@slug", slug);
                    if (currentId.HasValue) cmd.Parameters.AddWithValue("@id", currentId.Value);
                    if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return slug;
                }
                slug = baseSlug + "-" + i++;
            }
        }

        private static int UpsertKursFromIlan(SqlConnection conn, SqlTransaction tran, int kurumId, KurumIlanFormModel form, int? existingKursId, int? olusturanKullaniciId)
        {
            var kursSlugHazir = KursSlugKolonuVarMi(conn, tran);
            var ilanKolonHazir = KursIlanKolonlariVarMi(conn, tran);
            var satisTipHazir = AuctionRepository.KursSatisTipiKolonuVarMi(conn, tran);
            var mpKolon = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniKolonuVarMi(conn, tran);
            var konumK = KursKonumKolonlariVarMi(conn, tran);
            GetKursKonumSqlParams(form.Online, konumK, form, out var ks, out var ki, out var ka, out var ke, out var kb);
            if (existingKursId.HasValue)
            {
                using (var cmd = new SqlCommand(@"
UPDATE dbo.Kurs
SET Ad=@ad, KisaAciklama=@kisa, Aciklama=@aciklama, Fiyat=@fiyat, KategoriId=@kategoriId, Online=@online, KapakGorsel=@kapak,
    " + (ilanKolonHazir ? "Kontenjan=@kontenjan, IlanBaslangicTarihi=@iban, IlanBitisTarihi=@ibit, IlanEkAciklama=@iek, " : "") +
    (satisTipHazir ? "SatisTipi=@satisTipi, " : "") +
    (mpKolon ? "MarketplaceCheckoutIzni=@mpIzni, " : "") +
    (konumK ? "KonumSehir=@konumSehir, KonumIlce=@konumIlce, KonumAdres=@konumAdres, KonumEnlem=@konumEnlem, KonumBoylam=@konumBoylam, " : "") + @"
    GuncellemeTarihi=GETUTCDATE()
WHERE Id=@id AND KurumId=@kurumId", conn, tran))
                {
                    cmd.Parameters.AddWithValue("@id", existingKursId.Value);
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    cmd.Parameters.AddWithValue("@ad", form.Baslik.Trim());
                    cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(form.KisaAciklama) ? (object)DBNull.Value : form.KisaAciklama.Trim());
                    cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(form.Aciklama) ? (object)DBNull.Value : form.Aciklama.Trim());
                    cmd.Parameters.AddWithValue("@fiyat", form.Fiyat);
                    cmd.Parameters.AddWithValue("@kategoriId", form.KategoriId);
                    cmd.Parameters.AddWithValue("@online", form.Online);
                    cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(form.KapakGorsel) ? (object)DBNull.Value : form.KapakGorsel.Trim());
                    if (ilanKolonHazir)
                    {
                        cmd.Parameters.AddWithValue("@kontenjan", form.Kontenjan.HasValue ? (object)form.Kontenjan.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iban", form.IlanBaslangicTarihi.HasValue ? (object)form.IlanBaslangicTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@ibit", form.IlanBitisTarihi.HasValue ? (object)form.IlanBitisTarihi.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@iek", string.IsNullOrWhiteSpace(form.IlanEkAciklama) ? (object)DBNull.Value : form.IlanEkAciklama.Trim());
                    }
                    if (satisTipHazir) cmd.Parameters.AddWithValue("@satisTipi", form.SatisTipi);
                    if (mpKolon) cmd.Parameters.AddWithValue("@mpIzni", form.MarketplaceCheckoutIzni);
                    if (konumK)
                    {
                        cmd.Parameters.AddWithValue("@konumSehir", ks);
                        cmd.Parameters.AddWithValue("@konumIlce", ki);
                        cmd.Parameters.AddWithValue("@konumAdres", ka);
                        cmd.Parameters.AddWithValue("@konumEnlem", ke);
                        cmd.Parameters.AddWithValue("@konumBoylam", kb);
                    }
                    cmd.ExecuteNonQuery();
                }
                return existingKursId.Value;
            }

            var sql = @"INSERT INTO dbo.Kurs (Ad, " + (kursSlugHazir ? "Slug, " : "") + @"KisaAciklama, Aciklama, Fiyat, KategoriId, KurumId, Online, Aktif, KapakGorsel, OlusturanKullaniciId" +
                (satisTipHazir ? ", SatisTipi" : "") + (ilanKolonHazir ? ", Kontenjan, IlanBaslangicTarihi, IlanBitisTarihi, IlanEkAciklama" : "") +
                (mpKolon ? ", MarketplaceCheckoutIzni" : "") + (konumK ? ", KonumSehir, KonumIlce, KonumAdres, KonumEnlem, KonumBoylam" : "") + @")
VALUES (@ad, " + (kursSlugHazir ? "@slug, " : "") + @"@kisa, @aciklama, @fiyat, @kategoriId, @kurumId, @online, 1, @kapak, @uid" +
                (satisTipHazir ? ", @satisTipi" : "") + (ilanKolonHazir ? ", @kontenjan, @iban, @ibit, @iek" : "") +
                (mpKolon ? ", @mpIzni" : "") + (konumK ? ", @konumSehir, @konumIlce, @konumAdres, @konumEnlem, @konumBoylam" : "") + @");
SELECT CAST(SCOPE_IDENTITY() AS INT);";
            using (var cmd = new SqlCommand(sql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@ad", form.Baslik.Trim());
                if (kursSlugHazir) cmd.Parameters.AddWithValue("@slug", BuildUniqueKursSlug(conn, form.Baslik, null, tran));
                cmd.Parameters.AddWithValue("@kisa", string.IsNullOrWhiteSpace(form.KisaAciklama) ? (object)DBNull.Value : form.KisaAciklama.Trim());
                cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(form.Aciklama) ? (object)DBNull.Value : form.Aciklama.Trim());
                cmd.Parameters.AddWithValue("@fiyat", form.Fiyat);
                cmd.Parameters.AddWithValue("@kategoriId", form.KategoriId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                cmd.Parameters.AddWithValue("@online", form.Online);
                cmd.Parameters.AddWithValue("@kapak", string.IsNullOrWhiteSpace(form.KapakGorsel) ? (object)DBNull.Value : form.KapakGorsel.Trim());
                cmd.Parameters.AddWithValue("@uid", olusturanKullaniciId.HasValue ? (object)olusturanKullaniciId.Value : DBNull.Value);
                if (satisTipHazir) cmd.Parameters.AddWithValue("@satisTipi", form.SatisTipi);
                if (ilanKolonHazir)
                {
                    cmd.Parameters.AddWithValue("@kontenjan", form.Kontenjan.HasValue ? (object)form.Kontenjan.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@iban", form.IlanBaslangicTarihi.HasValue ? (object)form.IlanBaslangicTarihi.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@ibit", form.IlanBitisTarihi.HasValue ? (object)form.IlanBitisTarihi.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@iek", string.IsNullOrWhiteSpace(form.IlanEkAciklama) ? (object)DBNull.Value : form.IlanEkAciklama.Trim());
                }
                if (mpKolon) cmd.Parameters.AddWithValue("@mpIzni", form.MarketplaceCheckoutIzni);
                if (konumK)
                {
                    cmd.Parameters.AddWithValue("@konumSehir", ks);
                    cmd.Parameters.AddWithValue("@konumIlce", ki);
                    cmd.Parameters.AddWithValue("@konumAdres", ka);
                    cmd.Parameters.AddWithValue("@konumEnlem", ke);
                    cmd.Parameters.AddWithValue("@konumBoylam", kb);
                }
                return (int)cmd.ExecuteScalar();
            }
        }

        private static List<string> GetKursGaleriUrls(SqlConnection conn, int kursId)
        {
            var list = new List<string>();
            if (!KursGorselTablosuVarMi(conn)) return list;
            using (var cmd = new SqlCommand("SELECT GorselUrl FROM dbo.KursGorsel WHERE KursId=@id ORDER BY Sira", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(r.GetString(0));
                }
            }
            return list;
        }

        private void PopulateKurumKursFormViewBag(SqlConnection conn, int? kurumId)
        {
            var kategoriler = new List<KategoriItem>();
            using (var cmd = new SqlCommand("SELECT Id, Ad, UstKategoriId, Sira FROM dbo.Kategori ORDER BY UstKategoriId, Sira", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                    kategoriler.Add(new KategoriItem { Id = r.GetInt32(0), Ad = r.GetString(1), UstKategoriId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2), Sira = r.GetInt32(3) });
            }

            string kurumAd = null;
            if (kurumId.HasValue)
            {
                using (var cmd = new SqlCommand("SELECT Ad FROM dbo.Kurum WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId.Value);
                    var obj = cmd.ExecuteScalar();
                    if (obj != null) kurumAd = obj.ToString();
                }

                HazirKurumKonumViewBagAta(GetHazirKurumKonum(conn, kurumId.Value));
            }

            ViewBag.Kategoriler = kategoriler;
            ViewBag.KurumAd = kurumAd ?? "Kurum";
            ViewBag.AcikArtirmaHazir = true;
            if (kurumId.HasValue)
                ViewBag.KurumUrunler = GetUrunlerForKurum(conn, kurumId.Value);
        }

        private ActionResult ReturnKurumKursEkleView(
            string message,
            string ad, string kisaAciklama, string aciklama, decimal? fiyat, int[] kategoriIds, bool? online, bool isAuction,
            string acikArtirmaBaslangic, string acikArtirmaBitis, string acikArtirmaAciklanma,
            decimal? acikArtirmaBaslangicTeklif, decimal? acikArtirmaMinimumArtis, decimal? acikArtirmaDepozito, int? acikArtirmaKazananSayisi,
            int? acikArtirmaSonDakikaPenceresiDakika, int? acikArtirmaUzatmaDakika, int? acikArtirmaMaksimumUzatmaSayisi,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, bool? varsayilanKonumuKaydet)
        {
            Response.ContentType = "text/html; charset=utf-8";
            Response.ContentEncoding = Encoding.UTF8;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                PopulateKurumKursFormViewBag(conn, Session["KurumId"] as int?);
            }

            TempData["KurumKursMesaj"] = message;
            ViewBag.FormAd = ad;
            ViewBag.FormKisaAciklama = kisaAciklama;
            ViewBag.FormAciklama = aciklama;
            ViewBag.FormFiyat = fiyat;
            ViewBag.FormKategoriIds = (kategoriIds ?? new int[0]).ToList();
            ViewBag.FormOnline = online != false;
            ViewBag.FormAcikArtirmaMi = isAuction;
            ViewBag.FormAcikArtirmaBaslangic = acikArtirmaBaslangic;
            ViewBag.FormAcikArtirmaBitis = acikArtirmaBitis;
            ViewBag.FormAcikArtirmaAciklanma = acikArtirmaAciklanma;
            ViewBag.FormAcikArtirmaBaslangicTeklif = acikArtirmaBaslangicTeklif;
            ViewBag.FormAcikArtirmaMinimumArtis = acikArtirmaMinimumArtis;
            ViewBag.FormAcikArtirmaDepozito = acikArtirmaDepozito;
            ViewBag.FormAcikArtirmaKazananSayisi = acikArtirmaKazananSayisi;
            ViewBag.FormAcikArtirmaSonDakikaPenceresiDakika = acikArtirmaSonDakikaPenceresiDakika;
            ViewBag.FormAcikArtirmaUzatmaDakika = acikArtirmaUzatmaDakika;
            ViewBag.FormAcikArtirmaMaksimumUzatmaSayisi = acikArtirmaMaksimumUzatmaSayisi;
            ViewBag.FormKonumSehir = konumSehir;
            ViewBag.FormKonumIlce = konumIlce;
            ViewBag.FormKonumAdres = konumAdres;
            ViewBag.FormKonumEnlem = konumEnlem;
            ViewBag.FormKonumBoylam = konumBoylam;
            ViewBag.FormVarsayilanKonumuKaydet = varsayilanKonumuKaydet == true;
            ViewBag.FormUrunId = ParseNullableInt(Request.Form["urunId"]);
            ViewBag.FormKontenjan = ParseNullableInt(Request.Form["kontenjan"]);
            ViewBag.FormIlanBaslangicTarihi = Request.Form["ilanBaslangicTarihi"];
            ViewBag.FormIlanBitisTarihi = Request.Form["ilanBitisTarihi"];
            ViewBag.FormIlanEkAciklama = Request.Form["ilanEkAciklama"];
            return View("KurumKursEkle");
        }

        private ActionResult ReturnKurumKursDuzenleView(
            int id,
            string message,
            string ad, string kisaAciklama, string aciklama, decimal? fiyat, int[] kategoriIds, bool? online, bool isAuction,
            string acikArtirmaBaslangic, string acikArtirmaBitis, string acikArtirmaAciklanma,
            decimal? acikArtirmaBaslangicTeklif, decimal? acikArtirmaMinimumArtis, decimal? acikArtirmaDepozito, int? acikArtirmaKazananSayisi,
            int? acikArtirmaSonDakikaPenceresiDakika, int? acikArtirmaUzatmaDakika, int? acikArtirmaMaksimumUzatmaSayisi,
            string konumSehir, string konumIlce, string konumAdres, string konumEnlem, string konumBoylam, bool? varsayilanKonumuKaydet)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = BuildKurumKursDuzenleModel(conn, id, (int)Session["KurumId"]);
                if (model == null) return HttpNotFound();

                PopulateKurumKursFormViewBag(conn, Session["KurumId"] as int?);

                model.Ad = ad ?? model.Ad;
                model.KisaAciklama = kisaAciklama;
                model.Aciklama = aciklama;
                model.Fiyat = fiyat ?? model.Fiyat;
                model.SeciliKategoriIds = (kategoriIds ?? new int[0]).ToList();
                model.Online = online != false;
                model.AcikArtirmaMi = isAuction;
                model.SatisTipi = (byte)(isAuction ? AuctionHelper.SatisTipiAcikArtirma : AuctionHelper.SatisTipiNormal);
                model.KonumSehir = konumSehir;
                model.KonumIlce = konumIlce;
                model.KonumAdres = konumAdres;
                model.KonumEnlem = ParseKoordinat(konumEnlem);
                model.KonumBoylam = ParseKoordinat(konumBoylam);
                model.AuctionBaslangicTarihi = ParseDateTimeInput(acikArtirmaBaslangic);
                model.AuctionBitisTarihi = ParseDateTimeInput(acikArtirmaBitis);
                model.AuctionAciklanmaTarihi = ParseDateTimeInput(acikArtirmaAciklanma);
                model.AuctionBaslangicTeklifTutari = acikArtirmaBaslangicTeklif ?? model.AuctionBaslangicTeklifTutari;
                model.AuctionMinimumArtisTutari = acikArtirmaMinimumArtis ?? model.AuctionMinimumArtisTutari;
                model.AuctionDepozitoTutari = acikArtirmaDepozito ?? model.AuctionDepozitoTutari;
                model.AuctionKazananSayisi = acikArtirmaKazananSayisi ?? model.AuctionKazananSayisi;
                model.AuctionSonDakikaPenceresiDakika = acikArtirmaSonDakikaPenceresiDakika ?? model.AuctionSonDakikaPenceresiDakika;
                model.AuctionUzatmaDakika = acikArtirmaUzatmaDakika ?? model.AuctionUzatmaDakika;
                model.AuctionMaksimumUzatmaSayisi = acikArtirmaMaksimumUzatmaSayisi ?? model.AuctionMaksimumUzatmaSayisi;
                model.UrunId = ParseNullableInt(Request.Form["urunId"]);
                model.Kontenjan = ParseNullableInt(Request.Form["kontenjan"]);
                model.IlanBaslangicTarihi = ParseDateTimeInput(Request.Form["ilanBaslangicTarihi"]);
                model.IlanBitisTarihi = ParseDateTimeInput(Request.Form["ilanBitisTarihi"]);
                model.IlanEkAciklama = Request.Form["ilanEkAciklama"];
                ViewBag.FormVarsayilanKonumuKaydet = varsayilanKonumuKaydet == true;
                TempData["KurumKursMesaj"] = message;
                return View("KurumKursDuzenle", model);
            }
        }

        private static KurumKursDuzenleViewModel BuildKurumKursDuzenleModel(SqlConnection conn, int kursId, int kurumId)
        {
            KurumKursModel detay;
            var konumK = KursKonumKolonlariVarMi(conn);
            var kursSlugSel = KursSlugKolonuVarMi(conn) ? "ISNULL(k.Slug, N'')" : "CAST(N'' AS NVARCHAR(120))";
            var arsivSel = KursArsivKolonlariVarMi(conn)
                ? ", CAST(ISNULL(k.ArsivlendiMi, 0) AS BIT), k.ArsivTarihi"
                : ", CAST(0 AS BIT), CAST(NULL AS DATETIME)";
            var urunK = KurumUrunTablolariVarMi(conn);
            var ilanK = KursIlanKolonlariVarMi(conn);
            var urunSel = urunK ? ", k.UrunId, ISNULL(ku2.Ad, N'')" : ", CAST(NULL AS INT), CAST(N'' AS NVARCHAR(300))";
            var ilanSel = ilanK ? ", k.Kontenjan, k.IlanBaslangicTarihi, k.IlanBitisTarihi, k.IlanEkAciklama" : ", CAST(NULL AS INT), CAST(NULL AS DATETIME), CAST(NULL AS DATETIME), CAST(NULL AS NVARCHAR(MAX))";
            var urunJoin = urunK ? "LEFT JOIN dbo.KurumUrun ku2 ON ku2.Id = k.UrunId" : "";
            var sql = konumK
                ? @"
SELECT k.Id, k.Ad, " + kursSlugSel + @", k.KisaAciklama, k.Aciklama, k.Fiyat, k.Aktif, k.OlusturmaTarihi, k.Online, k.KapakGorsel,
    k.KonumSehir, k.KonumIlce, k.KonumAdres, k.KonumEnlem, k.KonumBoylam, k.KategoriId,
    son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi" + arsivSel + urunSel + ilanSel + @"
FROM dbo.Kurs k
" + urunJoin + @"
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
WHERE k.Id = @kid AND k.KurumId = @kurumId"
                : @"
SELECT k.Id, k.Ad, " + kursSlugSel + @", k.KisaAciklama, k.Aciklama, k.Fiyat, k.Aktif, k.OlusturmaTarihi, k.Online, k.KapakGorsel, k.KategoriId,
    son.Durum, son.Aciklama, son.TalepTarihi, son.IslemTarihi" + arsivSel + urunSel + ilanSel + @"
FROM dbo.Kurs k
" + urunJoin + @"
OUTER APPLY (
    SELECT TOP 1 ko.Durum, ko.Aciklama, ko.TalepTarihi, ko.IslemTarihi
    FROM dbo.KursYayinOnayi ko
    WHERE ko.KursId = k.Id
    ORDER BY ko.TalepTarihi DESC
) son
WHERE k.Id = @kid AND k.KurumId = @kurumId";
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    if (konumK)
                    {
                        detay = new KurumKursModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            KisaAciklama = r.IsDBNull(3) ? null : r.GetString(3),
                            Aciklama = r.IsDBNull(4) ? null : r.GetString(4),
                            Fiyat = r.GetDecimal(5),
                            Aktif = !r.IsDBNull(6) && r.GetBoolean(6),
                            OlusturmaTarihi = r.GetDateTime(7),
                            Online = !r.IsDBNull(8) && r.GetBoolean(8),
                            KapakGorsel = r.IsDBNull(9) ? null : r.GetString(9),
                            KonumSehir = r.IsDBNull(10) ? null : r.GetString(10),
                            KonumIlce = r.IsDBNull(11) ? null : r.GetString(11),
                            KonumAdres = r.IsDBNull(12) ? null : r.GetString(12),
                            KonumEnlem = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                            KonumBoylam = r.IsDBNull(14) ? (decimal?)null : r.GetDecimal(14),
                            SeciliAnaKategoriId = r.GetInt32(15),
                            SonOnayDurumu = r.IsDBNull(16) ? (byte?)null : r.GetByte(16),
                            SonOnayNotu = r.IsDBNull(17) ? null : r.GetString(17),
                            SonOnayTalepTarihi = r.IsDBNull(18) ? (DateTime?)null : r.GetDateTime(18),
                            SonOnayIslemTarihi = r.IsDBNull(19) ? (DateTime?)null : r.GetDateTime(19),
                            ArsivlendiMi = !r.IsDBNull(20) && r.GetBoolean(20),
                            ArsivTarihi = r.IsDBNull(21) ? (DateTime?)null : r.GetDateTime(21),
                            UrunId = r.IsDBNull(22) ? (int?)null : r.GetInt32(22),
                            UrunAd = r.IsDBNull(23) ? null : r.GetString(23),
                            Kontenjan = r.IsDBNull(24) ? (int?)null : Convert.ToInt32(r.GetValue(24)),
                            IlanBaslangicTarihi = r.IsDBNull(25) ? (DateTime?)null : r.GetDateTime(25),
                            IlanBitisTarihi = r.IsDBNull(26) ? (DateTime?)null : r.GetDateTime(26),
                            IlanEkAciklama = r.IsDBNull(27) ? null : r.GetString(27)
                        };
                    }
                    else
                    {
                        detay = new KurumKursModel
                        {
                            Id = r.GetInt32(0),
                            Ad = r.GetString(1),
                            Slug = r.IsDBNull(2) ? null : r.GetString(2),
                            KisaAciklama = r.IsDBNull(3) ? null : r.GetString(3),
                            Aciklama = r.IsDBNull(4) ? null : r.GetString(4),
                            Fiyat = r.GetDecimal(5),
                            Aktif = !r.IsDBNull(6) && r.GetBoolean(6),
                            OlusturmaTarihi = r.GetDateTime(7),
                            Online = !r.IsDBNull(8) && r.GetBoolean(8),
                            KapakGorsel = r.IsDBNull(9) ? null : r.GetString(9),
                            SeciliAnaKategoriId = r.GetInt32(10),
                            SonOnayDurumu = r.IsDBNull(11) ? (byte?)null : r.GetByte(11),
                            SonOnayNotu = r.IsDBNull(12) ? null : r.GetString(12),
                            SonOnayTalepTarihi = r.IsDBNull(13) ? (DateTime?)null : r.GetDateTime(13),
                            SonOnayIslemTarihi = r.IsDBNull(14) ? (DateTime?)null : r.GetDateTime(14),
                            ArsivlendiMi = !r.IsDBNull(15) && r.GetBoolean(15),
                            ArsivTarihi = r.IsDBNull(16) ? (DateTime?)null : r.GetDateTime(16),
                            UrunId = r.IsDBNull(17) ? (int?)null : r.GetInt32(17),
                            UrunAd = r.IsDBNull(18) ? null : r.GetString(18),
                            Kontenjan = r.IsDBNull(19) ? (int?)null : Convert.ToInt32(r.GetValue(19)),
                            IlanBaslangicTarihi = r.IsDBNull(20) ? (DateTime?)null : r.GetDateTime(20),
                            IlanBitisTarihi = r.IsDBNull(21) ? (DateTime?)null : r.GetDateTime(21),
                            IlanEkAciklama = r.IsDBNull(22) ? null : r.GetString(22)
                        };
                    }
                }
            }

            var seciliKat = new List<int>();
            using (var cmd = new SqlCommand("SELECT KategoriId FROM dbo.KursKategori WHERE KursId=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) seciliKat.Add(r.GetInt32(0));
                }
            }
            if (seciliKat.Count == 0 && detay.SeciliAnaKategoriId > 0) seciliKat.Add(detay.SeciliAnaKategoriId);

            var galeri = new List<string>();
            using (var cmd = new SqlCommand("SELECT GorselUrl FROM dbo.KursGorsel WHERE KursId=@id ORDER BY Sira", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) galeri.Add(r.GetString(0));
                }
            }

            if (AuctionRepository.KursSatisTipiKolonuVarMi(conn))
            {
                using (var cmd = new SqlCommand("SELECT ISNULL(SatisTipi, 0) FROM dbo.Kurs WHERE Id = @id AND KurumId = @kurumId", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kursId);
                    cmd.Parameters.AddWithValue("@kurumId", kurumId);
                    detay.SatisTipi = Convert.ToByte(cmd.ExecuteScalar() ?? 0);
                }
            }
            var auctionSnapshot = AuctionRepository.GetEditSnapshot(conn, kursId);
            detay.AcikArtirmaMi = AuctionHelper.IsAuctionSaleType(detay.SatisTipi);

            return new KurumKursDuzenleViewModel
            {
                Id = detay.Id,
                Ad = detay.Ad,
                Slug = detay.Slug,
                SatisTipi = detay.SatisTipi,
                AcikArtirmaMi = detay.AcikArtirmaMi,
                KisaAciklama = detay.KisaAciklama,
                Aciklama = detay.Aciklama,
                Fiyat = detay.Fiyat,
                Online = detay.Online,
                KapakGorsel = detay.KapakGorsel,
                KonumSehir = detay.KonumSehir,
                KonumIlce = detay.KonumIlce,
                KonumAdres = detay.KonumAdres,
                KonumEnlem = detay.KonumEnlem,
                KonumBoylam = detay.KonumBoylam,
                SeciliKategoriIds = seciliKat,
                MevcutGaleriUrls = galeri,
                Aktif = detay.Aktif,
                ArsivlendiMi = detay.ArsivlendiMi,
                ArsivTarihi = detay.ArsivTarihi,
                SonOnayDurumu = detay.SonOnayDurumu,
                UrunId = detay.UrunId,
                UrunAd = detay.UrunAd,
                Kontenjan = detay.Kontenjan,
                IlanBaslangicTarihi = detay.IlanBaslangicTarihi,
                IlanBitisTarihi = detay.IlanBitisTarihi,
                IlanEkAciklama = detay.IlanEkAciklama,
                AuctionId = auctionSnapshot != null ? auctionSnapshot.AuctionId : null,
                AuctionSlug = auctionSnapshot != null ? auctionSnapshot.Slug : null,
                AuctionDurum = auctionSnapshot != null ? (byte?)auctionSnapshot.Durum : null,
                AuctionBaslangicTarihi = auctionSnapshot != null ? auctionSnapshot.BaslangicTarihi : null,
                AuctionBitisTarihi = auctionSnapshot != null ? auctionSnapshot.BitisTarihi : null,
                AuctionAciklanmaTarihi = auctionSnapshot != null ? auctionSnapshot.AciklanmaTarihi : null,
                AuctionBaslangicTeklifTutari = auctionSnapshot != null ? auctionSnapshot.BaslangicTeklifTutari : 0,
                AuctionMinimumArtisTutari = auctionSnapshot != null ? auctionSnapshot.MinimumArtisTutari : 1,
                AuctionDepozitoTutari = auctionSnapshot != null ? auctionSnapshot.DepozitoTutari : 0,
                AuctionKazananSayisi = auctionSnapshot != null ? auctionSnapshot.KazananSayisi : 1,
                AuctionSonDakikaPenceresiDakika = auctionSnapshot != null ? auctionSnapshot.SonDakikaPenceresiDakika : 5,
                AuctionUzatmaDakika = auctionSnapshot != null ? auctionSnapshot.UzatmaDakika : 5,
                AuctionMaksimumUzatmaSayisi = auctionSnapshot != null ? auctionSnapshot.MaksimumUzatmaSayisi : 3,
                AuctionUygulananUzatmaSayisi = auctionSnapshot != null ? auctionSnapshot.UygulananUzatmaSayisi : 0,
                AuctionCurrentBid = auctionSnapshot != null ? auctionSnapshot.GuncelTeklifTutari : null
            };
        }

        private static readonly string[] IzinVerilenUzantilar = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        private string DosyaKaydet(HttpPostedFileBase file, string altKlasor)
        {
            if (file == null || file.ContentLength == 0) return null;
            if (file.ContentLength > MaxGorselBoyutuBytes) return null;
            var ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            if (string.IsNullOrEmpty(ext) || !IzinVerilenUzantilar.Contains(ext)) return null;
            var mime = (file.ContentType ?? "").ToLowerInvariant();
            if (!(mime.Contains("jpeg") || mime.Contains("jpg") || mime.Contains("png") || mime.Contains("gif") || mime.Contains("webp"))) return null;
            var dosyaAdi = Guid.NewGuid().ToString("N") + ext;
            var sanalYol = "~/Content/uploads/" + altKlasor + "/";
            var fizikselKlasor = Server.MapPath(sanalYol);
            if (!Directory.Exists(fizikselKlasor)) Directory.CreateDirectory(fizikselKlasor);
            var fizikselYol = Path.Combine(fizikselKlasor, dosyaAdi);
            file.SaveAs(fizikselYol);
            return "/Content/uploads/" + altKlasor + "/" + dosyaAdi;
        }

        private string YuklenenDosyaFizikselYolu(string sanalUrl)
        {
            if (string.IsNullOrWhiteSpace(sanalUrl)) return null;
            try
            {
                var v = sanalUrl.Trim();
                if (!v.StartsWith("~/", StringComparison.Ordinal))
                    v = "~/" + v.TrimStart('/');
                return Server.MapPath(v);
            }
            catch
            {
                return null;
            }
        }

        private static void SilUploadedDosyaGuvenli(string fizikselYol)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(fizikselYol) && System.IO.File.Exists(fizikselYol))
                    System.IO.File.Delete(fizikselYol);
            }
            catch
            {
                /* yoksay */
            }
        }

        private bool UploadAltKlasorGuvenliMi(string altKlasor)
        {
            if (string.IsNullOrWhiteSpace(altKlasor)) return false;
            foreach (var c in altKlasor.Trim())
            {
                if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                    return false;
            }
            return true;
        }

        private bool FizikselYolIzinliUploadKokununAltindaMi(string fizikselTamYol, string altKlasor)
        {
            if (!UploadAltKlasorGuvenliMi(altKlasor)) return false;
            try
            {
                var kok = Path.GetFullPath(Server.MapPath("~/Content/uploads/" + altKlasor.Trim() + "/"));
                var tam = Path.GetFullPath(fizikselTamYol);
                return tam.StartsWith(kok, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private void SilUploadedSanalUrlWhitelist(string sanalUrl, string altKlasor)
        {
            if (!UploadAltKlasorGuvenliMi(altKlasor)) return;
            if (string.IsNullOrWhiteSpace(sanalUrl)) return;
            var alt = altKlasor.Trim();
            var v = sanalUrl.Trim().Replace('\\', '/');
            if (v.IndexOf("..", StringComparison.Ordinal) >= 0) return;

            var beklenen = "/Content/uploads/" + alt + "/";
            if (!v.StartsWith(beklenen, StringComparison.OrdinalIgnoreCase)) return;

            var dosyaAdi = v.Substring(beklenen.Length);
            if (string.IsNullOrEmpty(dosyaAdi) || dosyaAdi.IndexOf('/') >= 0 || dosyaAdi.IndexOf('\\') >= 0) return;

            var ext = Path.GetExtension(dosyaAdi).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext) || !IzinVerilenUzantilar.Contains(ext)) return;

            var fiz = YuklenenDosyaFizikselYolu(v);
            if (string.IsNullOrWhiteSpace(fiz)) return;
            if (!FizikselYolIzinliUploadKokununAltindaMi(fiz, alt)) return;
            SilUploadedDosyaGuvenli(fiz);
        }

        private bool GorselSanalUrlDbdeKullaniliyorMu(SqlConnection conn, string sanalUrl)
        {
            if (string.IsNullOrWhiteSpace(sanalUrl)) return false;
            var u = sanalUrl.Trim();
            using (var cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Urun WHERE KapakGorsel = @u) THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@u", u);
                if (Convert.ToInt32(cmd.ExecuteScalar()) != 0) return true;
            }
            using (var cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Kurs WHERE KapakGorsel = @u) THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@u", u);
                if (Convert.ToInt32(cmd.ExecuteScalar()) != 0) return true;
            }
            using (var cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Ilan WHERE KapakGorsel = @u) THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@u", u);
                if (Convert.ToInt32(cmd.ExecuteScalar()) != 0) return true;
            }
            if (!KursGorselTablosuVarMi(conn)) return false;
            using (var cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.KursGorsel WHERE GorselUrl = @u) THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@u", u);
                return Convert.ToInt32(cmd.ExecuteScalar()) != 0;
            }
        }

        private DestekMerkeziViewModel BuildDestekMerkeziModel(int kullaniciId, int rol, int? seciliId)
        {
            var model = new DestekMerkeziViewModel { PanelRol = rol, OturumKullaniciId = kullaniciId };
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                model.DestekTablosuHazir = DestekTalepTablosuVarMi(conn);
                model.MesajTablosuHazir = model.DestekTablosuHazir && DestekTalepMesajHelper.TabloVarMi(conn);
                if (!model.DestekTablosuHazir) return model;
                model.Talepler = GetDestekTalepleriForKullanici(conn, kullaniciId);
            }

            model.AcikTalep = model.Talepler.Count(x => x.Durum == 0);
            model.IslemdeTalep = model.Talepler.Count(x => x.Durum == 1);
            model.KapaliTalep = model.Talepler.Count(x => x.Durum == 2);
            model.SeciliTalep = seciliId.HasValue ? model.Talepler.FirstOrDefault(x => x.Id == seciliId.Value) : null;
            if (model.SeciliTalep == null) model.SeciliTalep = model.Talepler.FirstOrDefault();

            if (model.SeciliTalep != null && model.MesajTablosuHazir)
            {
                using (var conn = new SqlConnection(ConnStr))
                {
                    conn.Open();
                    model.Mesajlar = DestekTalepMesajHelper.GetMesajlar(conn, model.SeciliTalep.Id);
                }
                model.SohbetKapali = model.SeciliTalep.Durum == 2;
                model.MesajGonderebilir = !model.SohbetKapali;
            }

            return model;
        }

        private List<DestekTalepKaydiViewModel> GetDestekTalepleriForKullanici(SqlConnection conn, int kullaniciId)
        {
            var list = new List<DestekTalepKaydiViewModel>();
            var genisletildi = DestekTalepGenisletmeKolonlariVarMi(conn);
            var sql = genisletildi
                ? @"SELECT d.Id, d.Baslik, d.Icerik, d.Durum, d.OlusturmaTarihi, d.GuncellemeTarihi, d.Cevap,
ISNULL(p.Ad + ' ' + p.Soyad, '') AS AtananAdSoyad, ISNULL(d.GonderenRol, 9), d.TalepKategori, d.HazirBaslik, d.KaynakUrl
FROM dbo.DestekTalep d
LEFT JOIN dbo.Kullanici p ON p.Id = d.AtananKullaniciId
WHERE d.AcanKullaniciId = @u
ORDER BY CASE WHEN d.Durum = 0 THEN 0 WHEN d.Durum = 1 THEN 1 ELSE 2 END, d.OlusturmaTarihi DESC"
                : @"SELECT d.Id, d.Baslik, d.Icerik, d.Durum, d.OlusturmaTarihi, d.GuncellemeTarihi, d.Cevap,
ISNULL(p.Ad + ' ' + p.Soyad, '') AS AtananAdSoyad
FROM dbo.DestekTalep d
LEFT JOIN dbo.Kullanici p ON p.Id = d.AtananKullaniciId
WHERE d.AcanKullaniciId = @u
ORDER BY CASE WHEN d.Durum = 0 THEN 0 WHEN d.Durum = 1 THEN 1 ELSE 2 END, d.OlusturmaTarihi DESC";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var item = new DestekTalepKaydiViewModel
                        {
                            Id = r.GetInt32(0),
                            Baslik = r.GetString(1),
                            Icerik = r.GetString(2),
                            Durum = r.GetByte(3),
                            OlusturmaTarihi = r.GetDateTime(4),
                            GuncellemeTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5),
                            Cevap = r.IsDBNull(6) ? null : r.GetString(6),
                            AtananAdSoyad = r.IsDBNull(7) ? null : r.GetString(7)
                        };

                        if (genisletildi)
                        {
                            item.GonderenRol = r.IsDBNull(8) ? (byte)9 : r.GetByte(8);
                            item.TalepKategori = r.IsDBNull(9) ? null : r.GetString(9);
                            item.HazirBaslik = r.IsDBNull(10) ? null : r.GetString(10);
                            item.KaynakUrl = r.IsDBNull(11) ? null : r.GetString(11);
                        }

                        list.Add(item);
                    }
                }
            }

            return list;
        }

        private ActionResult CreateDestekTalepForCurrentUser(string redirectAction, int beklenenRol, string tempDataKey, string kategori, string hazirBaslik, string baslik, string icerik, string kaynakUrl)
        {
            var rol = Session["UserRol"] as int?;
            var kullaniciId = Session["UserId"] as int?;
            if (!rol.HasValue || !kullaniciId.HasValue || rol.Value != beklenenRol)
                return RedirectToAction("Login", new { tab = "giris" });

            kategori = NormalizeDestekKategori(kategori, rol.Value);
            hazirBaslik = (hazirBaslik ?? string.Empty).Trim();
            baslik = (baslik ?? string.Empty).Trim();
            icerik = (icerik ?? string.Empty).Trim();
            kaynakUrl = (kaynakUrl ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(baslik) && !string.IsNullOrWhiteSpace(hazirBaslik))
                baslik = hazirBaslik;

            if (string.IsNullOrWhiteSpace(kategori))
            {
                TempData[tempDataKey] = "Lutfen destek kategorisi seçin.";
                return RedirectToAction(redirectAction);
            }

            if (string.IsNullOrWhiteSpace(baslik) || string.IsNullOrWhiteSpace(icerik))
            {
                TempData[tempDataKey] = "Baslik ve detay zorunludur.";
                return RedirectToAction(redirectAction);
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!DestekTalepTablosuVarMi(conn))
                {
                    TempData[tempDataKey] = "Destek modülü su an kullanilamiyor.";
                    return RedirectToAction(redirectAction);
                }

                var genisletildi = DestekTalepGenisletmeKolonlariVarMi(conn);
                var insertSql = genisletildi
                    ? @"INSERT INTO dbo.DestekTalep (Baslik, Icerik, AcanKullaniciId, AtananKullaniciId, Durum, GonderenRol, TalepKategori, HazirBaslik, KaynakUrl)
OUTPUT INSERTED.Id
VALUES (@baslik, @icerik, @acan, NULL, 0, @rol, @kategori, @hazirBaslik, @kaynakUrl)"
                    : @"INSERT INTO dbo.DestekTalep (Baslik, Icerik, AcanKullaniciId, AtananKullaniciId, Durum)
OUTPUT INSERTED.Id
VALUES (@baslik, @icerik, @acan, NULL, 0)";

                int talepId;
                using (var cmd = new SqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@baslik", baslik);
                    cmd.Parameters.AddWithValue("@icerik", icerik);
                    cmd.Parameters.AddWithValue("@acan", kullaniciId.Value);
                    if (genisletildi)
                    {
                        cmd.Parameters.AddWithValue("@rol", rol.Value);
                        cmd.Parameters.AddWithValue("@kategori", kategori);
                        cmd.Parameters.AddWithValue("@hazirBaslik", string.IsNullOrWhiteSpace(hazirBaslik) ? (object)DBNull.Value : hazirBaslik);
                        cmd.Parameters.AddWithValue("@kaynakUrl", string.IsNullOrWhiteSpace(kaynakUrl) ? (object)DBNull.Value : kaynakUrl);
                    }
                    talepId = Convert.ToInt32(cmd.ExecuteScalar());
                }

                if (DestekTalepMesajHelper.TabloVarMi(conn))
                    DestekTalepMesajHelper.InsertMesaj(conn, talepId, kullaniciId.Value, icerik);
            }

            TempData[tempDataKey] = "Destek talebiniz alindi. Personel yanıtlarini bu ekrandan takip edebilirsiniz.";
            return RedirectToAction(redirectAction);
        }

        private ActionResult DestekMesajGonderForCurrentUser(string redirectAction, int beklenenRol, string tempDataKey, int talepId, string icerik)
        {
            var rol = Session["UserRol"] as int?;
            var kullaniciId = Session["UserId"] as int?;
            if (!rol.HasValue || !kullaniciId.HasValue || rol.Value != beklenenRol)
                return RedirectToAction("Login", new { tab = "giris" });

            icerik = (icerik ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(icerik))
            {
                TempData[tempDataKey] = "Mesaj metni zorunludur.";
                return RedirectToAction(redirectAction, new { id = talepId });
            }

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (!DestekTalepTablosuVarMi(conn))
                {
                    TempData[tempDataKey] = "Destek modülü su an kullanilamiyor.";
                    return RedirectToAction(redirectAction);
                }

                if (!DestekTalepMesajHelper.KullaniciTalepSahibiMi(conn, talepId, kullaniciId.Value))
                {
                    TempData[tempDataKey] = "Bu talebe erişiminiz yok.";
                    return RedirectToAction(redirectAction);
                }

                if (DestekTalepMesajHelper.TalepKapaliMi(conn, talepId))
                {
                    TempData[tempDataKey] = "Kapali taleplere mesaj gönderilemez.";
                    return RedirectToAction(redirectAction, new { id = talepId });
                }

                if (!DestekTalepMesajHelper.TabloVarMi(conn))
                {
                    TempData[tempDataKey] = "Mesajlasma henüz aktif degil.";
                    return RedirectToAction(redirectAction, new { id = talepId });
                }

                DestekTalepMesajHelper.InsertMesaj(conn, talepId, kullaniciId.Value, icerik);
            }

            TempData[tempDataKey] = "Mesajiniz gönderildi.";
            return RedirectToAction(redirectAction, new { id = talepId });
        }

        private static string NormalizeDestekKategori(string kategori, int rol)
        {
            var kod = (kategori ?? string.Empty).Trim().ToLowerInvariant();
            if (rol == 0)
            {
                switch (kod)
                {
                    case "odeme_sorunu":
                    case "kurum_sikayet":
                    case "hesap_erisim":
                    case "kurs_erisim":
                    case "icerik_sorunu":
                    case "diger":
                        return kod;
                }
            }
            if (rol == 1)
            {
                switch (kod)
                {
                    case "odeme_sorunu":
                    case "ogrenci_sikayet":
                    case "hesap_erisim":
                    case "yayin_sorunu":
                    case "iletisim_sorunu":
                    case "diger":
                        return kod;
                }
            }
            return null;
        }

        private bool IsKurum()
        {
            var rol = Session["UserRol"] as int?;
            return rol.HasValue && rol.Value == 1;
        }

        private bool IsOgrenci()
        {
            var rol = Session["UserRol"] as int?;
            return rol.HasValue && rol.Value == 0;
        }

        private int? GetSepetId(SqlConnection conn, int kullaniciId)
        {
            using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.Sepet WHERE KullaniciId=@kullaniciId ORDER BY Id DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                var val = cmd.ExecuteScalar();
                return val == null ? (int?)null : Convert.ToInt32(val);
            }
        }

        private int GetOrCreateSepetId(SqlConnection conn, int kullaniciId)
        {
            var id = GetSepetId(conn, kullaniciId);
            if (id.HasValue) return id.Value;
            using (var cmd = new SqlCommand("INSERT INTO dbo.Sepet (KullaniciId) VALUES (@kullaniciId); SELECT CAST(SCOPE_IDENTITY() AS INT);", conn))
            {
                cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                return (int)cmd.ExecuteScalar();
            }
        }

        private SepetKursSnapshot GetKursForCart(SqlConnection conn, int kursId, bool hemenAl = false)
        {
            if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, kursId)) return null;
            var yayinFiltre = KursArsivKolonlariVarMi(conn) ? "Aktif=1 AND ISNULL(ArsivlendiMi, 0) = 0" : "Aktif=1";
            if (!hemenAl)
            {
                var satisTipFiltre = AuctionRepository.KursSatisTipiKolonuVarMi(conn) ? " AND ISNULL(SatisTipi, 0) = 0" : "";
                using (var cmd = new SqlCommand(@"SELECT Id, Fiyat FROM dbo.Kurs WHERE Id=@id AND " + yayinFiltre + satisTipFiltre, conn))
                {
                    cmd.Parameters.AddWithValue("@id", kursId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        return new SepetKursSnapshot { KursId = r.GetInt32(0), Fiyat = r.GetDecimal(1) };
                    }
                }
            }

            if (!AuctionRepository.KursSatisTipiKolonuVarMi(conn)) return null;
            if (!AuctionRepository.TryGetAuctionBuyNowPrice(conn, kursId, out var buyPrice)) return null;
            using (var cmd = new SqlCommand(@"SELECT Id FROM dbo.Kurs WHERE Id=@id AND " + yayinFiltre + " AND ISNULL(SatisTipi,0)=" + AuctionHelper.SatisTipiAcikArtirma, conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull) return null;
                return new SepetKursSnapshot { KursId = kursId, Fiyat = buyPrice };
            }
        }

        private OdemeViewModel BuildOdemeModel(int kullaniciId)
        {
            var model = new OdemeViewModel();
            var aktifKupon = Session["AktifKuponKodu"] as string;
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var sepetId = GetSepetId(conn, kullaniciId);
                if (!sepetId.HasValue) return model;
                var mpCheckoutSelOdeme = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniSqlExpression(conn, "k");
                using (var cmd = new SqlCommand(@"SELECT sk.KursId, k.Ad, sk.FiyatSnapshot, sk.Adet, " + mpCheckoutSelOdeme + @" AS MpCheckout
                                                  FROM dbo.SepetKalem sk
                                                  INNER JOIN dbo.Kurs k ON k.Id = sk.KursId
                                                  WHERE sk.SepetId = @sepetId
                                                    AND NOT EXISTS (
                                                        SELECT 1 FROM dbo.OgrenciKurs ok
                                                        WHERE ok.KullaniciId = @kullaniciId AND ok.KursId = sk.KursId
                                                    )", conn))
                {
                    cmd.Parameters.AddWithValue("@sepetId", sepetId.Value);
                    cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                    var kaldirilacak = new List<int>();
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var item = new SepetKalemViewModel
                            {
                                KursId = r.GetInt32(0),
                                KursAd = r.GetString(1),
                                Fiyat = r.GetDecimal(2),
                                Adet = r.GetInt32(3)
                            };
                            if (!r.IsDBNull(4) && !r.GetBoolean(4))
                            {
                                kaldirilacak.Add(item.KursId);
                                continue;
                            }
                            model.Kalemler.Add(item);
                            model.Toplam += item.Fiyat * item.Adet;
                        }
                    }
                    foreach (var kid in kaldirilacak.Distinct())
                    {
                        using (var del = new SqlCommand("DELETE FROM dbo.SepetKalem WHERE SepetId=@sepetId AND KursId=@kursId", conn))
                        {
                            del.Parameters.AddWithValue("@sepetId", sepetId.Value);
                            del.Parameters.AddWithValue("@kursId", kid);
                            del.ExecuteNonQuery();
                        }
                    }
                }

                if (model.Kalemler.Count > 0 && KuponHelper.TabloVarMi(conn))
                {
                    model.PanelKuponlari = KuponHelper.GetKullaniciKuponlari(conn, kullaniciId);
                    if (!string.IsNullOrWhiteSpace(aktifKupon))
                    {
                        var girdi = model.Kalemler.Select(k => new SepetKalemKuponGirdi
                        {
                            KursId = k.KursId,
                            Fiyat = k.Fiyat,
                            Adet = k.Adet
                        }).ToList();
                        var sonuc = KuponHelper.DogrulaVeHesapla(conn, aktifKupon, kullaniciId, girdi);
                        if (sonuc.Basarili)
                        {
                            model.KuponKodu = sonuc.Kod;
                            model.KuponId = sonuc.KuponId;
                            model.KuponAd = sonuc.Ad;
                            model.KuponFinansman = sonuc.Finansman;
                            model.KuponIndirim = sonuc.IndirimToplam;
                            model.KapsamDisiKalemSayisi = sonuc.KapsamDisiKalemSayisi;
                        }
                        else
                        {
                            model.KuponHata = sonuc.Mesaj;
                            Session.Remove("AktifKuponKodu");
                        }
                    }
                }
            }
            return model;
        }

        public ActionResult KayitBasarili()
        {
            return View();
        }

        public ActionResult KurumBasvuruBasarili()
        {
            return View();
        }

        [HttpGet]
        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public ActionResult SifremiUnuttum()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SifremiUnuttum(string eposta)
        {
            TempData["ŞifremiUnuttumMesaj"] = "Şifre sıfırlama özelliği yakında eklenecek.";
            return RedirectToAction("Login", new { tab = "giris" });
        }
    }

    public class KurumKursModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public int? UrunId { get; set; }
        public string UrunAd { get; set; }
        public byte SatisTipi { get; set; }
        public bool AcikArtirmaMi { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal Fiyat { get; set; }
        public bool Aktif { get; set; }
        public bool ArsivlendiMi { get; set; }
        public DateTime? ArsivTarihi { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public bool Online { get; set; }
        public string KapakGorsel { get; set; }
        public int SeciliAnaKategoriId { get; set; }
        /// <summary>Son KursYayinOnayi.Durum: 0=beklemede, 1=onaylandı, 2=reddedildi.</summary>
        public byte? SonOnayDurumu { get; set; }
        public string SonOnayNotu { get; set; }
        public DateTime? SonOnayTalepTarihi { get; set; }
        public DateTime? SonOnayIslemTarihi { get; set; }
        public int OgrenciSayisi { get; set; }
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public int? Kontenjan { get; set; }
        public DateTime? IlanBaslangicTarihi { get; set; }
        public DateTime? IlanBitisTarihi { get; set; }
        public string IlanEkAciklama { get; set; }
        public int FavoriSayisi { get; set; }
        public decimal? OrtalamaPuan { get; set; }
        public int DegerlendirmeSayisi { get; set; }
        public int BekleyenSoruSayisi { get; set; }
        public int OkunmamisMesajSayisi { get; set; }
        public int? AuctionId { get; set; }
        public string AuctionSlug { get; set; }
        public byte? AuctionDurum { get; set; }
        public DateTime? AuctionBaslangicTarihi { get; set; }
        public DateTime? AuctionBitisTarihi { get; set; }
        public DateTime? AuctionAciklanmaTarihi { get; set; }
        public decimal? AuctionCurrentBid { get; set; }
        public decimal? AuctionDeposit { get; set; }
        public int AuctionWinnerCount { get; set; }
    }

    public class KurumUrunModel
    {
        public int Id { get; set; }
        public int KurumId { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal? Fiyat { get; set; }
        public int? KategoriId { get; set; }
        public bool Online { get; set; }
        public string KapakGorsel { get; set; }
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public bool Aktif { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
    }

    public class KurumIzinliUrunModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal VarsayilanFiyat { get; set; }
        public int KategoriId { get; set; }
        public string KategoriAd { get; set; }
        public bool Online { get; set; }
        public string KapakGorsel { get; set; }
        public bool Aktif { get; set; }
        /// <summary>Personelin urun kartina yazdigi yonerge; yalnizca kurum ilan formunda gosterilir.</summary>
        public string KurumIcinNot { get; set; }
    }

    public class KurumIlanModel
    {
        public int Id { get; set; }
        public int KurumId { get; set; }
        public int UrunId { get; set; }
        public int? KursId { get; set; }
        public string Baslik { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal Fiyat { get; set; }
        public int? Kontenjan { get; set; }
        public DateTime? IlanBaslangicTarihi { get; set; }
        public DateTime? IlanBitisTarihi { get; set; }
        public string IlanEkAciklama { get; set; }
        public string KapakGorsel { get; set; }
        public bool Online { get; set; }
        public bool Aktif { get; set; }
        public byte SatisTipi { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        public string UrunAd { get; set; }
        public string KategoriAd { get; set; }
        public int KategoriId { get; set; }
        public bool TaslakMi { get; set; }
        public bool SilindiMi { get; set; }
        public decimal? HemenAlFiyat { get; set; }
        /// <summary>Site icinden sepet ve odeme acik (premium ilan).</summary>
        public bool MarketplaceCheckoutIzni { get; set; } = true;
        /// <summary>Yayın paketi ek ücreti ödendiyse true; kolon yoksa true varsayilir.</summary>
        public bool YayinEkUcretOdendiMi { get; set; } = true;
        public decimal? YayinEkUcretToplamTry { get; set; }
        public bool YayinBekleyenSliderHero { get; set; }
        /// <summary>0=Beklemede (personel onayinda), 1=Onaylandi, 2=Reddedildi. Kolon yoksa Onaylandi varsayilir.</summary>
        public byte OnayDurumu { get; set; } = 1;
        public string OnayNotu { get; set; }
    }

    public sealed class KurumIlanYayinOdemeViewModel
    {
        public int IlanId { get; set; }
        public string Baslik { get; set; }
        public decimal ToplamTry { get; set; }
        public decimal PesinOdemeTry { get; set; }
        public byte ReklamOdemeModu { get; set; }
        public decimal MarketplaceTutarTry { get; set; }
        public decimal SliderTutarTry { get; set; }
        public decimal AcikArtirmaUcretTry { get; set; }
        public bool IsAuction { get; set; }
        public bool MarketplaceCheckoutIzni { get; set; }
        public bool BekleyenSliderHero { get; set; }
        public int IlanGun { get; set; }
        public int SliderFaturalandirmaGun { get; set; }
        public bool TabloKampanyaHazir { get; set; }
        public bool SliderKolonHazir { get; set; }
        public bool BakiyeTablosuHazir { get; set; }
        public decimal MevcutBakiye { get; set; }
        public decimal MinBakiyeLimit { get; set; }
        public bool HarcamaUygun { get; set; }
    }

    public class KurumBakiyeViewModel
    {
        public bool BakiyeTablosuHazir { get; set; }
        public decimal Bakiye { get; set; }
        public decimal BekleyenBakiye { get; set; }
        public decimal MinBakiyeLimit { get; set; }
        public List<KurumBakiyeHareketSatir> Hareketler { get; set; } = new List<KurumBakiyeHareketSatir>();
        public List<KurumBekleyenBakiyeSatir> BekleyenKayitlar { get; set; } = new List<KurumBekleyenBakiyeSatir>();
    }

    public class KurumIlanFormModel
    {
        public int Id { get; set; }
        public int UrunId { get; set; }
        public int? KursId { get; set; }
        public string Baslik { get; set; }
        public string Slug { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal? Fiyat { get; set; }
        public int? Kontenjan { get; set; }
        public DateTime? IlanBaslangicTarihi { get; set; }
        public DateTime? IlanBitisTarihi { get; set; }
        public string IlanEkAciklama { get; set; }
        public string KapakGorsel { get; set; }
        public bool Online { get; set; }
        public bool Aktif { get; set; }
        public bool TaslakMi { get; set; }
        /// <summary>Yayinlanmis (taslak olmayan) ilanda satis tipi degistirilemez.</summary>
        public bool SatisTipiKilitli { get; set; }
        public byte SatisTipi { get; set; }
        public int KategoriId { get; set; }
        public DateTime? AuctionBaslangicTarihi { get; set; }
        public DateTime? AuctionBitisTarihi { get; set; }
        public DateTime? AuctionAciklanmaTarihi { get; set; }
        public decimal? AuctionBaslangicTeklifTutari { get; set; }
        public decimal? AuctionMinimumArtisTutari { get; set; }
        public decimal? AuctionDepozitoTutari { get; set; }
        public int? AuctionKazananSayisi { get; set; }
        public int? AuctionSonDakikaPenceresiDakika { get; set; }
        public int? AuctionUzatmaDakika { get; set; }
        public int? AuctionMaksimumUzatmaSayisi { get; set; }
        /// <summary>Acik artirmali ilanlarda opsiyonel satin alma fiyati (kontenjandan duser).</summary>
        public decimal? HemenAlFiyat { get; set; }
        /// <summary>Premium: site icinden satin alim ve muzayede/hemen al acik.</summary>
        public bool MarketplaceCheckoutIzni { get; set; } = true;
        /// <summary>Ana sayfa slider vitrin paketi (ücretlendirilir).</summary>
        public bool OpsiyonAnaSayfaSlider { get; set; }
        public List<string> MevcutGaleriUrls { get; set; } = new List<string>();
        public List<KurumIzinliUrunModel> IzinliUrunler { get; set; } = new List<KurumIzinliUrunModel>();
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public bool VarsayilanKonumuKaydet { get; set; }
        public byte OnayDurumu { get; set; } = 1;
        public string OnayNotu { get; set; }
    }

    public sealed class KursDuzenlemeRow
    {
        public bool Aktif { get; set; }
        public bool ArsivlendiMi { get; set; }
        public string KapakGorsel { get; set; }
        public int KategoriId { get; set; }
    }

    public sealed class HazirKurumKonumModel
    {
        public string Sehir { get; set; }
        public string Ilce { get; set; }
        public string Adres { get; set; }
        public decimal? Enlem { get; set; }
        public decimal? Boylam { get; set; }
    }

    public class KurumPanelViewModel
    {
        public int ToplamKurs { get; set; }
        public int YayindaKurs { get; set; }
        public int AcikArtirmaKurs { get; set; }
        public int BekleyenYayinTalebi { get; set; }
        public int SonDurumuRed { get; set; }
        public decimal ToplamSatisGeliri { get; set; }
        public int SonYediGunSiparisSayisi { get; set; }
        public int OkunmamisMesajSayisi { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public bool FavoriTablosuHazir { get; set; }
        public bool YorumTablosuHazir { get; set; }
        public int ToplamOgrenciSayisi { get; set; }
        public int ToplamFavoriSayisi { get; set; }
        public int ToplamYorumSayisi { get; set; }
        public int YanitBekleyenSoruSayisi { get; set; }
        public decimal OrtalamaPuan { get; set; }
        public List<KurumKursModel> SonKurslar { get; set; } = new List<KurumKursModel>();
        public List<KurumKursModel> PopulerKurslar { get; set; } = new List<KurumKursModel>();
        public List<KurumKursModel> DikkatGerektirenKurslar { get; set; } = new List<KurumKursModel>();
        public List<KurumMesajOzetSatiriModel> SonMesajlar { get; set; } = new List<KurumMesajOzetSatiriModel>();
    }

    public class KurumSatisOzetiViewModel
    {
        public decimal ToplamGelir { get; set; }
        public decimal SonOtuzGunGelir { get; set; }
        public int TamamlananSiparisSayisi { get; set; }
        public int SonYediGunSiparis { get; set; }
        public int ToplamOgrenciSayisi { get; set; }
        public int ToplamFavoriSayisi { get; set; }
        public int ToplamYorumSayisi { get; set; }
        public int YanitBekleyenSoruSayisi { get; set; }
        public decimal OrtalamaPuan { get; set; }
        public bool FavoriTablosuHazir { get; set; }
        public bool YorumTablosuHazir { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public List<KurumKursSatisSatiriModel> KursBazli { get; set; } = new List<KurumKursSatisSatiriModel>();
        public List<KurumSonSiparisSatiriModel> SonSiparisler { get; set; } = new List<KurumSonSiparisSatiriModel>();
        public List<KurumKursModel> EnCokFavorilenenKurslar { get; set; } = new List<KurumKursModel>();
        public List<KurumKursModel> EnCokYorumAlanKurslar { get; set; } = new List<KurumKursModel>();
        public List<KurumMesajOzetSatiriModel> MesajHareketi { get; set; } = new List<KurumMesajOzetSatiriModel>();
    }

    public class KurumKursSatisSatiriModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public int SatilanAdet { get; set; }
        public decimal Gelir { get; set; }
    }

    public class KurumSonSiparisSatiriModel
    {
        public int SiparisId { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public string OgrenciAdSoyad { get; set; }
        public decimal KurumPayi { get; set; }
    }

    public class OgrenciProfilViewModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string Email { get; set; }
        public string Telefon { get; set; }
        public DateTime KayitTarihi { get; set; }
        public DateTime? SonGirisTarihi { get; set; }
        public int KayitliKursSayisi { get; set; }
        public string ProfilFotoUrl { get; set; }
        public string BekleyenEmail { get; set; }
        public DateTime? EmailDegisimTalepTarihi { get; set; }
        public bool EmailDegisimEskiOnaylandi { get; set; }
        public bool EmailDegisimYeniOnaylandi { get; set; }
        public int EmailKodTekrarBeklemeSn { get; set; }
    }

    public class KurumProfilViewModel
    {
        public string Ad { get; set; }
        public string VergiNo { get; set; }
        public string Email { get; set; }
        public string Telefon { get; set; }
        public string Adres { get; set; }
        public string Aciklama { get; set; }
        public string Slug { get; set; }
        public string LogoUrl { get; set; }
        public bool LogoKolonuHazir { get; set; }
        public bool SlugKolonuHazir { get; set; }
        public string BekleyenEmail { get; set; }
        public DateTime? EmailDegisimTalepTarihi { get; set; }
        public bool EmailDegisimEskiOnaylandi { get; set; }
        public bool EmailDegisimYeniOnaylandi { get; set; }
        public int EmailKodTekrarBeklemeSn { get; set; }
        public bool KonumKolonuHazir { get; set; }
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }

        // ----- 042: Profil detay alanlari -----
        public bool DetayKolonlariHazir { get; set; }
        public string KapakGorselUrl { get; set; }
        public string WebSitesi { get; set; }
        public string WhatsappNumara { get; set; }
        public string Instagram { get; set; }
        public string Facebook { get; set; }
        public string Youtube { get; set; }
        public string LinkedIn { get; set; }
        public bool EmailGosterilsinMi { get; set; } = true;
        public bool TelefonGosterilsinMi { get; set; } = true;
        public bool WhatsappGosterilsinMi { get; set; } = true;
        public bool AdresGosterilsinMi { get; set; } = true;
        public bool KonumGosterilsinMi { get; set; } = true;
        public bool WebGosterilsinMi { get; set; } = true;
        public bool SosyalGosterilsinMi { get; set; } = true;
        public bool CalismaSaatleriGosterilsinMi { get; set; } = true;
        public List<kursolog.Helpers.KurumCalismaSaatiGun> CalismaSaatleri { get; set; } = new List<kursolog.Helpers.KurumCalismaSaatiGun>();
    }

    public class KurumIletisimMesajViewModel
    {
        public List<kursolog.Helpers.KurumIletisimMesajSatir> Mesajlar { get; set; } = new List<kursolog.Helpers.KurumIletisimMesajSatir>();
        public bool TabloHazir { get; set; }
    }

    public class KurumBuyumeViewModel
    {
        public bool UrunIlanV2Hazir { get; set; }
        public bool IlanMarketplaceKolonuHazir { get; set; }
        public int ToplamYayinIlan { get; set; }
        public int PremiumMarketplaceIlan { get; set; }
        public int BilgilendirmeIlan { get; set; }
        public int MuzayedeIlanSayisi { get; set; }
        public bool AcikArtirmaSistemiHazir { get; set; }
        public int AktifMuzayedeKaydi { get; set; }
        public bool VitrinKampanyaTablosuHazir { get; set; }
        public int SliderBekleyenTalep { get; set; }
        public int SliderYayindaSlot { get; set; }
        public int SliderReddedilenTalep { get; set; }
        public bool KurumVitrinSayfasiHazir { get; set; }
        public decimal SliderGunlukFiyat { get; set; }
        public int SliderMinGun { get; set; }
        public int SliderMaxGun { get; set; }
    }

    public class KurumSliderReklamListeViewModel
    {
        public bool TabloHazir { get; set; }
        public List<KurumSliderReklamListeSatirModel> Satirlar { get; set; } = new List<KurumSliderReklamListeSatirModel>();
    }

    public class KurumVitrinViewModel
    {
        public int KurumId { get; set; }
        public string KurumSlug { get; set; }
        public bool VitrinModuluHazir { get; set; }
        public string VitrinAciklama { get; set; } = "";
        public List<string> GaleriUrls { get; set; } = new List<string>();
    }

    public class KurumSliderReklamListeSatirModel
    {
        public int Id { get; set; }
        public int KursId { get; set; }
        public string KursBaslik { get; set; }
        public DateTime BaslangicUtc { get; set; }
        public DateTime BitisUtc { get; set; }
        public decimal Tutar { get; set; }
        public byte Durum { get; set; }
        public bool OdendiMi { get; set; }
        public string SliderGorselUrl { get; set; }
    }

    public class KurumSliderReklamTalebiViewModel
    {
        public decimal GunlukUcret { get; set; }
        public int MinGun { get; set; }
        public int MaxGun { get; set; }
        public bool TabloHazir { get; set; }
        public bool SliderKolonHazir { get; set; }
        public List<KurumSliderKursSecenegi> Kurslar { get; set; } = new List<KurumSliderKursSecenegi>();
    }

    public class KurumSliderKursSecenegi
    {
        public int KursId { get; set; }
        public string Baslik { get; set; }
    }

    public class KurumMesajOzetSatiriModel
    {
        public int OgrenciId { get; set; }
        public string OgrenciAdSoyad { get; set; }
        public int Okunmamis { get; set; }
        public DateTime? SonMesajTarihi { get; set; }
        public string SonMesajOzeti { get; set; }
        public int? SonKaynakKursId { get; set; }
        public string SonKaynakKursAd { get; set; }
        public int KursId { get; set; }
        public string KursAd { get; set; }
    }

    public class KurumKursDetayViewModel
    {
        public KurumKursModel Kurs { get; set; }
        public List<KurumKursOnaySatirModel> OnayGecmisi { get; set; } = new List<KurumKursOnaySatirModel>();
        public bool BekleyenTalepVar { get; set; }
        public bool YenidenTalepGoster { get; set; }
    }

    public class OgrenciKursSoruOzetModel
    {
        public int SoruId { get; set; }
        public string SoruMetni { get; set; }
        public string KurumCevap { get; set; }
        public bool Yayinlandi { get; set; }
        public DateTime SoruTarihi { get; set; }
        public string KursAd { get; set; }
        public int KursId { get; set; }
        public string KursSlug { get; set; }
    }

    public class KurumKursSorularViewModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public List<KurumKursSoruSatirModel> Satirlar { get; set; } = new List<KurumKursSoruSatirModel>();
    }

    public class KurumKursSoruSatirModel
    {
        public int SoruId { get; set; }
        public string SoruMetni { get; set; }
        public string KurumCevap { get; set; }
        public bool Yayinlandi { get; set; }
        public DateTime SoruTarihi { get; set; }
        public string OgrenciAd { get; set; }
        public string OgrenciSoyad { get; set; }
        public string OgrenciEmail { get; set; }
    }

    public class KurumKursOnaySatirModel
    {
        public int Id { get; set; }
        public byte Durum { get; set; }
        public string Aciklama { get; set; }
        public DateTime TalepTarihi { get; set; }
        public DateTime? IslemTarihi { get; set; }
        public string IslemYapanAd { get; set; }
    }

    public class KurumKursDuzenleViewModel
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public string Slug { get; set; }
        public int? UrunId { get; set; }
        public string UrunAd { get; set; }
        public byte SatisTipi { get; set; }
        public bool AcikArtirmaMi { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public decimal Fiyat { get; set; }
        public bool Online { get; set; }
        public string KapakGorsel { get; set; }
        public List<int> SeciliKategoriIds { get; set; } = new List<int>();
        public List<string> MevcutGaleriUrls { get; set; } = new List<string>();
        public bool Aktif { get; set; }
        public bool ArsivlendiMi { get; set; }
        public DateTime? ArsivTarihi { get; set; }
        public byte? SonOnayDurumu { get; set; }
        public string KonumSehir { get; set; }
        public string KonumIlce { get; set; }
        public string KonumAdres { get; set; }
        public decimal? KonumEnlem { get; set; }
        public decimal? KonumBoylam { get; set; }
        public int? Kontenjan { get; set; }
        public DateTime? IlanBaslangicTarihi { get; set; }
        public DateTime? IlanBitisTarihi { get; set; }
        public string IlanEkAciklama { get; set; }
        public int? AuctionId { get; set; }
        public string AuctionSlug { get; set; }
        public byte? AuctionDurum { get; set; }
        public DateTime? AuctionBaslangicTarihi { get; set; }
        public DateTime? AuctionBitisTarihi { get; set; }
        public DateTime? AuctionAciklanmaTarihi { get; set; }
        public decimal AuctionBaslangicTeklifTutari { get; set; }
        public decimal AuctionMinimumArtisTutari { get; set; }
        public decimal AuctionDepozitoTutari { get; set; }
        public int AuctionKazananSayisi { get; set; }
        public int AuctionSonDakikaPenceresiDakika { get; set; }
        public int AuctionUzatmaDakika { get; set; }
        public int AuctionMaksimumUzatmaSayisi { get; set; }
        public int AuctionUygulananUzatmaSayisi { get; set; }
        public decimal? AuctionCurrentBid { get; set; }
    }

    public class SepetKursSnapshot
    {
        public int KursId { get; set; }
        public decimal Fiyat { get; set; }
    }

    public class SepetKalemViewModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KurumAd { get; set; }
        public decimal Fiyat { get; set; }
        public int Adet { get; set; }
        public string KapakGorsel { get; set; }
    }

    public class SepetViewModel
    {
        public List<SepetKalemViewModel> Kalemler { get; set; } = new List<SepetKalemViewModel>();
        public decimal Toplam { get; set; }
    }

    public class OdemeViewModel : SepetViewModel
    {
        public string KuponKodu { get; set; }
        public decimal KuponIndirim { get; set; }
        public int? KuponId { get; set; }
        public string KuponAd { get; set; }
        public byte KuponFinansman { get; set; }
        public string KuponHata { get; set; }
        public int KapsamDisiKalemSayisi { get; set; }
        public decimal Odenecek { get { return System.Math.Max(0m, Toplam - KuponIndirim); } }
        public List<KuponOzet> PanelKuponlari { get; set; } = new List<KuponOzet>();
    }

    public class KurumKuponFormViewModel
    {
        public int? Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public string Aciklama { get; set; }
        public byte IndirimTipi { get; set; } = KuponIndirimTipi.Yuzde;
        public decimal IndirimDeger { get; set; }
        public decimal? MaxIndirimTavanTry { get; set; }
        public decimal? MinSepetTutarTry { get; set; }
        public DateTime? BaslangicUtc { get; set; }
        public DateTime? BitisUtc { get; set; }
        public int? ToplamKullanimLimit { get; set; }
        public int? KullaniciBasiLimit { get; set; } = 1;
        public bool KullaniciAktifEdebilir { get; set; }
        public bool Gizli { get; set; }
        public string BannerMetin { get; set; }
        public bool Aktif { get; set; } = true;
        public bool TumKurumKapsami { get; set; }
        public List<int> SeciliIlanIds { get; set; } = new List<int>();
        public List<int> SeciliKategoriIds { get; set; } = new List<int>();
        public List<KuponHedefSatir> Hedefler { get; set; } = new List<KuponHedefSatir>();
        public List<KuponSelectItem> KurumIlanlari { get; set; } = new List<KuponSelectItem>();
        public List<KuponSelectItem> KurumKategorileri { get; set; } = new List<KuponSelectItem>();
    }

    public class KurumKuponDetayViewModel
    {
        public KuponOzet Kupon { get; set; }
        public List<KuponKullanimSatir> Kullanimlar { get; set; } = new List<KuponKullanimSatir>();
        public Dictionary<string, string> HedefAdlari { get; set; } = new Dictionary<string, string>();
    }

    public class OgrenciKuponlarimViewModel
    {
        public bool TabloHazir { get; set; }
        public List<KuponOzet> Aktif { get; set; } = new List<KuponOzet>();
        public List<KuponOzet> AktiveEdilebilir { get; set; } = new List<KuponOzet>();
    }

    public class OgrenciKursViewModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KursSlug { get; set; }
        public string KisaAciklama { get; set; }
        public string KapakGorsel { get; set; }
        public string KurumAd { get; set; }
        public int KurumId { get; set; }
        public string KurumSlug { get; set; }
        public DateTime SatinAlmaTarihi { get; set; }
        public decimal? OrtalamaPuan { get; set; }
        public int DegerlendirmeSayisi { get; set; }
        public bool FavorilendiMi { get; set; }
        public bool ArsivlendiMi { get; set; }
        public DateTime? ArsivTarihi { get; set; }
    }

    public class DestekTalepKaydiViewModel
    {
        public int Id { get; set; }
        public string Baslik { get; set; }
        public string Icerik { get; set; }
        public byte Durum { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        public string Cevap { get; set; }
        public string AtananAdSoyad { get; set; }
        public byte GonderenRol { get; set; }
        public string TalepKategori { get; set; }
        public string HazirBaslik { get; set; }
        public string KaynakUrl { get; set; }
    }

    public class DestekMerkeziViewModel
    {
        public int PanelRol { get; set; }
        public bool DestekTablosuHazir { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public bool SohbetKapali { get; set; }
        public bool MesajGonderebilir { get; set; }
        public int OturumKullaniciId { get; set; }
        public int AcikTalep { get; set; }
        public int IslemdeTalep { get; set; }
        public int KapaliTalep { get; set; }
        public DestekTalepKaydiViewModel SeciliTalep { get; set; }
        public List<DestekTalepKaydiViewModel> Talepler { get; set; } = new List<DestekTalepKaydiViewModel>();
        public List<DestekTalepMesajSatir> Mesajlar { get; set; } = new List<DestekTalepMesajSatir>();
    }

    public class KurumKursOgrencileriViewModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public List<KurumKursOgrenciSatiriModel> Ogrenciler { get; set; } = new List<KurumKursOgrenciSatiriModel>();
    }

    public class KurumKursOgrenciSatiriModel
    {
        public int KullaniciId { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string Email { get; set; }
        public string Telefon { get; set; }
        public DateTime SatinAlmaTarihi { get; set; }
        public int OkunmamisKurumaMesaj { get; set; }
    }

    public class KursOgrenciSohbetViewModel
    {
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
        public string KurumSlug { get; set; }
        public int? KaynakKursId { get; set; }
        public string KaynakKursAd { get; set; }
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KursSlug { get; set; }
        public int DigerKullaniciId { get; set; }
        public string DigerAdSoyad { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public bool KurumTarafi { get; set; }
        public int OturumKullaniciId { get; set; }
        public string DigerEmail { get; set; }
        public string DigerTelefon { get; set; }
        public List<KursOgrenciMesajSatiriModel> Mesajlar { get; set; } = new List<KursOgrenciMesajSatiriModel>();
    }

    public class KursOgrenciMesajSatiriModel
    {
        public int Id { get; set; }
        public int GonderenKullaniciId { get; set; }
        public string GonderenAdSoyad { get; set; }
        public byte GonderenRol { get; set; }
        public string Icerik { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    /// <summary>
    /// Giriş yapılmamışsa Login sayfasına yönlendirir.
    /// </summary>
    public class AuthorizeSessionAttribute : AuthorizeAttribute
    {
        protected override bool AuthorizeCore(System.Web.HttpContextBase httpContext)
        {
            return httpContext.Session != null && httpContext.Session["UserId"] != null;
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            filterContext.Result = new RedirectResult("~/Account/Login?tab=giris");
        }
    }
}
