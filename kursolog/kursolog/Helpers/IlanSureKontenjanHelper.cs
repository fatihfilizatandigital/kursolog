using System;
using System.Globalization;
using System.Web;

namespace kursolog.Helpers
{
    /// <summary>İlan yayın süresi ve kontenjan: sınırsız veya gün sayısı (slider mantığına benzer).</summary>
    public static class IlanSureKontenjanHelper
    {
        public const int MinYayinGun = IlanYayinEkstraHelper.MinIlanGunFiyat;
        public const int MaxYayinGun = IlanYayinEkstraHelper.MaxIlanGunFiyat;
        public const int VarsayilanYayinGun = 7;

        public sealed class Sonuc
        {
            public int? Kontenjan { get; set; }
            public DateTime? IlanBaslangicTarihi { get; set; }
            public DateTime? IlanBitisTarihi { get; set; }
            public int FiyatlandirmaGun { get; set; }
            public bool SureSinirsiz { get; set; }
            public bool KontenjanSinirsiz { get; set; }
            public string Hata { get; set; }
            public bool Basarili => string.IsNullOrEmpty(Hata);
        }

        public static Sonuc FormdanUygula(HttpRequestBase request, int? mevcutKontenjan, DateTime? mevcutBas, DateTime? mevcutBitis)
        {
            var sonuc = new Sonuc();
            var sureSinirsiz = FormBool(request, "IlanSureSinirsiz");
            var kontSinirsiz = FormBool(request, "KontenjanSinirsiz");

            sonuc.SureSinirsiz = sureSinirsiz;
            sonuc.KontenjanSinirsiz = kontSinirsiz;

            if (kontSinirsiz)
                sonuc.Kontenjan = null;
            else
            {
                var k = ParsePositiveInt(request.Form["Kontenjan"]) ?? mevcutKontenjan;
                if (!k.HasValue || k.Value < 1)
                {
                    sonuc.Hata = "Kontenjan sınırı kullanmak için en az 1 kişi girin veya sınırsız seçeneğini işaretleyin.";
                    return sonuc;
                }
                sonuc.Kontenjan = k.Value;
            }

            if (sureSinirsiz)
            {
                sonuc.IlanBaslangicTarihi = null;
                sonuc.IlanBitisTarihi = null;
                sonuc.FiyatlandirmaGun = 0;
                return sonuc;
            }

            var gun = ParsePositiveInt(request.Form["IlanYayinGun"]);
            if (!gun.HasValue)
            {
                var basStr = request.Form["IlanBaslangicTarihi"];
                var bitStr = request.Form["IlanBitisTarihi"];
                var bas = ParseLocalDateTime(basStr) ?? mevcutBas;
                var bit = ParseLocalDateTime(bitStr) ?? mevcutBitis;
                if (!bas.HasValue || !bit.HasValue)
                {
                    sonuc.Hata = "Yayın süresi için gün sayısı girin veya başlangıç/bitiş tarihlerini doldurun; süresiz yayın için kutuyu işaretleyin.";
                    return sonuc;
                }
                if (bit.Value <= bas.Value)
                {
                    sonuc.Hata = "İlan bitiş zamanı, başlangıçtan sonra olmalıdır.";
                    return sonuc;
                }
                sonuc.IlanBaslangicTarihi = ToUtc(bas.Value);
                sonuc.IlanBitisTarihi = ToUtc(bit.Value);
                sonuc.FiyatlandirmaGun = IlanYayinEkstraHelper.IlanFiyatlandirmaGunSayisi(sonuc.IlanBaslangicTarihi, sonuc.IlanBitisTarihi);
                return sonuc;
            }

            if (gun.Value < MinYayinGun || gun.Value > MaxYayinGun)
            {
                sonuc.Hata = "Yayın süresi " + MinYayinGun + "–" + MaxYayinGun + " gün arasında olmalıdır.";
                return sonuc;
            }

            var basUtc = DateTime.UtcNow;
            sonuc.IlanBaslangicTarihi = basUtc;
            sonuc.IlanBitisTarihi = basUtc.Date.AddDays(gun.Value).AddHours(23).AddMinutes(59).AddSeconds(59);
            sonuc.FiyatlandirmaGun = gun.Value;
            return sonuc;
        }

        public static void ViewBagDoldur(System.Web.Mvc.Controller controller, DateTime? bas, DateTime? bitis, int? kontenjan)
        {
            var sureSinirsiz = !bitis.HasValue;
            int? gun = null;
            if (!sureSinirsiz && bas.HasValue && bitis.HasValue)
            {
                var g = (int)Math.Ceiling((bitis.Value - bas.Value).TotalDays);
                if (g >= MinYayinGun && g <= MaxYayinGun) gun = g;
            }
            controller.ViewBag.IlanSureSinirsiz = sureSinirsiz;
            controller.ViewBag.IlanYayinGun = gun ?? VarsayilanYayinGun;
            controller.ViewBag.KontenjanSinirsiz = !kontenjan.HasValue;
            controller.ViewBag.IlanSureGelismisTarih = !sureSinirsiz && !gun.HasValue && bas.HasValue && bitis.HasValue;
        }

        private static bool FormBool(HttpRequestBase request, string name)
        {
            var v = request.Form[name];
            return string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(v, "on", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(v, "1", StringComparison.OrdinalIgnoreCase);
        }

        private static int? ParsePositiveInt(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0)
                return n;
            if (int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out n) && n > 0)
                return n;
            return null;
        }

        private static DateTime? ParseLocalDateTime(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var d))
                return d;
            if (DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out d))
                return d;
            return null;
        }

        private static DateTime ToUtc(DateTime local)
        {
            if (local.Kind == DateTimeKind.Utc) return local;
            return DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
        }
    }
}
