using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;

namespace kursolog.Helpers
{
    public class KurumCalismaSaatiGun
    {
        public string GunKodu { get; set; }   // pazartesi, sali, ...
        public string GunAdi { get; set; }    // Pazartesi
        public bool Kapali { get; set; }
        public string Acilis { get; set; }    // HH:mm
        public string Kapanis { get; set; }
    }

    public class KurumIletisimMesajSatir
    {
        public int Id { get; set; }
        public int KurumId { get; set; }
        public int? GonderenKullaniciId { get; set; }
        public string AdSoyad { get; set; }
        public string Email { get; set; }
        public string Telefon { get; set; }
        public string Konu { get; set; }
        public string Mesaj { get; set; }
        public bool OkundumMi { get; set; }
        public string IpAdresi { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    public class KurumProfilDetayBilgi
    {
        public string KapakGorselUrl { get; set; }
        public string WebSitesi { get; set; }
        public string WhatsappNumara { get; set; }
        public string Instagram { get; set; }
        public string Facebook { get; set; }
        public string Youtube { get; set; }
        public string LinkedIn { get; set; }
        public string CalismaSaatleriJson { get; set; }
        public bool EmailGosterilsinMi { get; set; } = true;
        public bool TelefonGosterilsinMi { get; set; } = true;
        public bool WhatsappGosterilsinMi { get; set; } = true;
        public bool AdresGosterilsinMi { get; set; } = true;
        public bool KonumGosterilsinMi { get; set; } = true;
        public bool WebGosterilsinMi { get; set; } = true;
        public bool SosyalGosterilsinMi { get; set; } = true;
        public bool CalismaSaatleriGosterilsinMi { get; set; } = true;
    }

    public static class KurumProfilDetayHelper
    {
        public static readonly string[] GunKodlari = new[]
        {
            "pazartesi", "sali", "carsamba", "persembe", "cuma", "cumartesi", "pazar"
        };

        public static readonly string[] GunAdlari = new[]
        {
            "Pazartesi", "Sal\u0131", "\u00c7ar\u015famba", "Per\u015fembe", "Cuma", "Cumartesi", "Pazar"
        };

        public static bool KolonlarHazirMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'KapakGorselUrl')", conn, tran))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static bool IletisimMesajTablosuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KurumIletisimMesaj'", conn, tran))
                return cmd.ExecuteScalar() != null;
        }

        public static KurumProfilDetayBilgi GetDetay(SqlConnection conn, int kurumId, SqlTransaction tran = null)
        {
            var d = new KurumProfilDetayBilgi();
            if (!KolonlarHazirMi(conn, tran)) return d;
            using (var cmd = new SqlCommand(@"
SELECT KapakGorselUrl, WebSitesi, WhatsappNumara, Instagram, Facebook, Youtube, LinkedIn, CalismaSaatleriJson,
       EmailGosterilsinMi, TelefonGosterilsinMi, WhatsappGosterilsinMi, AdresGosterilsinMi,
       KonumGosterilsinMi, WebGosterilsinMi, SosyalGosterilsinMi, CalismaSaatleriGosterilsinMi
FROM dbo.Kurum WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return d;
                    d.KapakGorselUrl = r.IsDBNull(0) ? null : r.GetString(0);
                    d.WebSitesi = r.IsDBNull(1) ? null : r.GetString(1);
                    d.WhatsappNumara = r.IsDBNull(2) ? null : r.GetString(2);
                    d.Instagram = r.IsDBNull(3) ? null : r.GetString(3);
                    d.Facebook = r.IsDBNull(4) ? null : r.GetString(4);
                    d.Youtube = r.IsDBNull(5) ? null : r.GetString(5);
                    d.LinkedIn = r.IsDBNull(6) ? null : r.GetString(6);
                    d.CalismaSaatleriJson = r.IsDBNull(7) ? null : r.GetString(7);
                    d.EmailGosterilsinMi = !r.IsDBNull(8) && r.GetBoolean(8);
                    d.TelefonGosterilsinMi = !r.IsDBNull(9) && r.GetBoolean(9);
                    d.WhatsappGosterilsinMi = !r.IsDBNull(10) && r.GetBoolean(10);
                    d.AdresGosterilsinMi = !r.IsDBNull(11) && r.GetBoolean(11);
                    d.KonumGosterilsinMi = !r.IsDBNull(12) && r.GetBoolean(12);
                    d.WebGosterilsinMi = !r.IsDBNull(13) && r.GetBoolean(13);
                    d.SosyalGosterilsinMi = !r.IsDBNull(14) && r.GetBoolean(14);
                    d.CalismaSaatleriGosterilsinMi = !r.IsDBNull(15) && r.GetBoolean(15);
                }
            }
            return d;
        }

        public static void UpdateDetay(SqlConnection conn, SqlTransaction tran, int kurumId, KurumProfilDetayBilgi d)
        {
            if (!KolonlarHazirMi(conn, tran)) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Kurum SET
    KapakGorselUrl = @kapak,
    WebSitesi = @web,
    WhatsappNumara = @wa,
    Instagram = @ins,
    Facebook = @fb,
    Youtube = @yt,
    LinkedIn = @li,
    CalismaSaatleriJson = @cs,
    EmailGosterilsinMi = @gEmail,
    TelefonGosterilsinMi = @gTel,
    WhatsappGosterilsinMi = @gWa,
    AdresGosterilsinMi = @gAdres,
    KonumGosterilsinMi = @gKonum,
    WebGosterilsinMi = @gWeb,
    SosyalGosterilsinMi = @gSosyal,
    CalismaSaatleriGosterilsinMi = @gSaat,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                cmd.Parameters.AddWithValue("@kapak", (object)NormalizeOrNull(d.KapakGorselUrl, 500) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@web", (object)NormalizeOrNull(d.WebSitesi, 300) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@wa", (object)NormalizeOrNull(d.WhatsappNumara, 30) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ins", (object)NormalizeOrNull(d.Instagram, 200) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@fb", (object)NormalizeOrNull(d.Facebook, 200) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@yt", (object)NormalizeOrNull(d.Youtube, 200) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@li", (object)NormalizeOrNull(d.LinkedIn, 200) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@cs", (object)NormalizeOrNull(d.CalismaSaatleriJson, int.MaxValue) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@gEmail", d.EmailGosterilsinMi);
                cmd.Parameters.AddWithValue("@gTel", d.TelefonGosterilsinMi);
                cmd.Parameters.AddWithValue("@gWa", d.WhatsappGosterilsinMi);
                cmd.Parameters.AddWithValue("@gAdres", d.AdresGosterilsinMi);
                cmd.Parameters.AddWithValue("@gKonum", d.KonumGosterilsinMi);
                cmd.Parameters.AddWithValue("@gWeb", d.WebGosterilsinMi);
                cmd.Parameters.AddWithValue("@gSosyal", d.SosyalGosterilsinMi);
                cmd.Parameters.AddWithValue("@gSaat", d.CalismaSaatleriGosterilsinMi);
                cmd.ExecuteNonQuery();
            }
        }

        private static string NormalizeOrNull(string v, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            v = v.Trim();
            if (maxLen > 0 && v.Length > maxLen) v = v.Substring(0, maxLen);
            return v;
        }

        public static List<KurumCalismaSaatiGun> CalismaSaatleriParse(string json)
        {
            var list = new List<KurumCalismaSaatiGun>();
            for (var i = 0; i < GunKodlari.Length; i++)
                list.Add(new KurumCalismaSaatiGun { GunKodu = GunKodlari[i], GunAdi = GunAdlari[i], Kapali = false, Acilis = "09:00", Kapanis = "18:00" });

            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                var obj = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (obj == null) return list;
                foreach (var g in list)
                {
                    if (!obj.ContainsKey(g.GunKodu)) continue;
                    var gunObj = obj[g.GunKodu] as Dictionary<string, object>;
                    if (gunObj == null) continue;
                    if (gunObj.ContainsKey("kapali"))
                    {
                        var k = gunObj["kapali"];
                        g.Kapali = k is bool ? (bool)k : false;
                    }
                    if (gunObj.ContainsKey("acilis")) g.Acilis = Convert.ToString(gunObj["acilis"]);
                    if (gunObj.ContainsKey("kapanis")) g.Kapanis = Convert.ToString(gunObj["kapanis"]);
                    g.Acilis = NormalizeSaat(g.Acilis);
                    g.Kapanis = NormalizeSaat(g.Kapanis);
                }
            }
            catch
            {
                // Bozuk JSON varsa default'lara dön
            }
            return list;
        }

        public static string CalismaSaatleriSerialize(IEnumerable<KurumCalismaSaatiGun> gunler)
        {
            if (gunler == null) return null;
            var sb = new StringBuilder();
            sb.Append('{');
            var first = true;
            foreach (var g in gunler)
            {
                if (g == null || string.IsNullOrWhiteSpace(g.GunKodu)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(EscapeJson(g.GunKodu)).Append('"').Append(':').Append('{');
                sb.Append("\"kapali\":").Append(g.Kapali ? "true" : "false");
                sb.Append(",\"acilis\":\"").Append(EscapeJson(NormalizeSaat(g.Acilis))).Append('\"');
                sb.Append(",\"kapanis\":\"").Append(EscapeJson(NormalizeSaat(g.Kapanis))).Append('\"');
                sb.Append('}');
            }
            sb.Append('}');
            return sb.ToString();
        }

        public static string NormalizeSaat(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "00:00";
            s = s.Trim();
            if (s.Length == 4 && s[1] == ':') s = "0" + s;
            if (s.Length >= 5)
            {
                var hh = s.Substring(0, 2);
                var mm = s.Substring(3, 2);
                int hi, mi;
                if (int.TryParse(hh, out hi) && int.TryParse(mm, out mi))
                {
                    if (hi < 0) hi = 0; if (hi > 23) hi = 23;
                    if (mi < 0) mi = 0; if (mi > 59) mi = 59;
                    return hi.ToString("00") + ":" + mi.ToString("00");
                }
            }
            return "00:00";
        }

        private static string EscapeJson(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            var sb = new StringBuilder(v.Length);
            foreach (var c in v)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("X4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string GunKodundenAd(string gunKodu)
        {
            var idx = Array.IndexOf(GunKodlari, gunKodu);
            return idx >= 0 ? GunAdlari[idx] : gunKodu;
        }

        public static string BugununGunKodu()
        {
            var d = DateTime.Now.DayOfWeek;
            switch (d)
            {
                case DayOfWeek.Monday: return "pazartesi";
                case DayOfWeek.Tuesday: return "sali";
                case DayOfWeek.Wednesday: return "carsamba";
                case DayOfWeek.Thursday: return "persembe";
                case DayOfWeek.Friday: return "cuma";
                case DayOfWeek.Saturday: return "cumartesi";
                default: return "pazar";
            }
        }

        // ----- Iletisim mesajlari -----

        public static int IletisimMesajKaydet(SqlConnection conn, SqlTransaction tran, int kurumId, string adSoyad, string email, string telefon, string konu, string mesaj, int? kullaniciId, string ipAdresi)
        {
            if (!IletisimMesajTablosuVarMi(conn, tran)) return 0;
            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.KurumIletisimMesaj (KurumId, GonderenKullaniciId, AdSoyad, Email, Telefon, Konu, Mesaj, IpAdresi)
VALUES (@k, @uid, @ad, @em, @tel, @kn, @ms, @ip);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@uid", kullaniciId.HasValue ? (object)kullaniciId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@ad", (object)NormalizeOrNull(adSoyad, 150) ?? "");
                cmd.Parameters.AddWithValue("@em", (object)NormalizeOrNull(email, 256) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@tel", (object)NormalizeOrNull(telefon, 30) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@kn", (object)NormalizeOrNull(konu, 200) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ms", (object)NormalizeOrNull(mesaj, int.MaxValue) ?? "");
                cmd.Parameters.AddWithValue("@ip", (object)NormalizeOrNull(ipAdresi, 60) ?? DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static List<KurumIletisimMesajSatir> GetIletisimMesajlari(SqlConnection conn, int kurumId, int take = 200, SqlTransaction tran = null)
        {
            var list = new List<KurumIletisimMesajSatir>();
            if (!IletisimMesajTablosuVarMi(conn, tran)) return list;
            using (var cmd = new SqlCommand(@"
SELECT TOP (@take) Id, KurumId, GonderenKullaniciId, AdSoyad, Email, Telefon, Konu, Mesaj, OkundumMi, IpAdresi, OlusturmaTarihi
FROM dbo.KurumIletisimMesaj
WHERE KurumId = @k
ORDER BY OlusturmaTarihi DESC", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@take", take);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumIletisimMesajSatir
                        {
                            Id = r.GetInt32(0),
                            KurumId = r.GetInt32(1),
                            GonderenKullaniciId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2),
                            AdSoyad = r.IsDBNull(3) ? "" : r.GetString(3),
                            Email = r.IsDBNull(4) ? null : r.GetString(4),
                            Telefon = r.IsDBNull(5) ? null : r.GetString(5),
                            Konu = r.IsDBNull(6) ? null : r.GetString(6),
                            Mesaj = r.IsDBNull(7) ? "" : r.GetString(7),
                            OkundumMi = !r.IsDBNull(8) && r.GetBoolean(8),
                            IpAdresi = r.IsDBNull(9) ? null : r.GetString(9),
                            OlusturmaTarihi = r.GetDateTime(10)
                        });
                    }
                }
            }
            return list;
        }

        public static int OkunmamisSayisi(SqlConnection conn, int kurumId)
        {
            if (!IletisimMesajTablosuVarMi(conn)) return 0;
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KurumIletisimMesaj WHERE KurumId = @k AND OkundumMi = 0", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static void OkunduIsaretle(SqlConnection conn, int mesajId, int kurumId)
        {
            if (!IletisimMesajTablosuVarMi(conn)) return;
            using (var cmd = new SqlCommand("UPDATE dbo.KurumIletisimMesaj SET OkundumMi = 1 WHERE Id = @id AND KurumId = @k", conn))
            {
                cmd.Parameters.AddWithValue("@id", mesajId);
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.ExecuteNonQuery();
            }
        }

        public static void OkunmamisToplu(SqlConnection conn, int kurumId)
        {
            if (!IletisimMesajTablosuVarMi(conn)) return;
            using (var cmd = new SqlCommand("UPDATE dbo.KurumIletisimMesaj SET OkundumMi = 1 WHERE KurumId = @k AND OkundumMi = 0", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.ExecuteNonQuery();
            }
        }

        public static string NormalizeSosyalUrl(string raw, string platform)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = raw.Trim();
            if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return raw;
            var handle = raw.TrimStart('@');
            switch ((platform ?? "").ToLowerInvariant())
            {
                case "instagram": return "https://instagram.com/" + handle;
                case "facebook": return "https://facebook.com/" + handle;
                case "youtube": return "https://youtube.com/" + handle;
                case "linkedin": return "https://linkedin.com/" + handle;
                case "web": return "https://" + raw;
                default: return raw;
            }
        }

        public static string WhatsappUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length == 0) return null;
            return "https://wa.me/" + digits;
        }
    }
}
