using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace kursolog.Helpers
{
    public static class VitrinKampanyaAlanlari
    {
        public const byte HomeHeroSlider = 1;
        public const byte PopulerSlider = 2;
    }

    /// <summary>KursVitrinKampanya.Durum kodlari.</summary>
    public static class VitrinKampanyaDurumlari
    {
        public const byte Reddedildi = 0;
        public const byte Yayinda = 1;
        public const byte Beklemede = 2;
    }

    public static class VitrinKampanyaHedefTip
    {
        public const byte TumTurkiye = 1;
        public const byte Sehir = 2;
        public const byte Ilce = 3;
    }

    public static class VitrinKampanyaOlusturanRol
    {
        public const byte Kurum = 1;
        public const byte Personel = 2;
    }

    public sealed class VitrinKampanyaSlot
    {
        public int Id { get; set; }
        public int? KursId { get; set; }
        public string SliderGorselUrl { get; set; }
        public string YonlendirmeUrl { get; set; }
        public string Baslik { get; set; }
        public byte OlusturanRol { get; set; }
    }

    public sealed class VitrinKampanyaYonetimSatir
    {
        public int Id { get; set; }
        public byte Alan { get; set; }
        public int? KursId { get; set; }
        public string KursAd { get; set; }
        public string KurumAd { get; set; }
        public string SliderGorselUrl { get; set; }
        public string YonlendirmeUrl { get; set; }
        public string Baslik { get; set; }
        public byte HedefTip { get; set; }
        public string HedefKodlarJson { get; set; }
        public byte OlusturanRol { get; set; }
        public byte Durum { get; set; }
        public bool OdendiMi { get; set; }
        public decimal Tutar { get; set; }
        public DateTime BaslangicUtc { get; set; }
        public DateTime BitisUtc { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    /// <summary>Ana sayfa sponsorlu slotlari icin kampanya okuma.</summary>
    public static class VitrinKampanyaHelper
    {
        public static bool TabloVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.KursVitrinKampanya', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn, tran))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        public static bool SliderGorselUrlKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.KursVitrinKampanya', N'SliderGorselUrl')", conn, tran))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        public static bool YeniKolonlarHazirMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.KursVitrinKampanya', N'HedefTip')", conn, tran))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        public static bool KampanyaKonumdaGorulurMu(byte hedefTip, string hedefKodlarJson, string kullaniciSehir, string kullaniciIlce)
        {
            if (hedefTip == VitrinKampanyaHedefTip.TumTurkiye) return true;
            if (string.IsNullOrWhiteSpace(hedefKodlarJson)) return true;
            var kodlar = ParseHedefKodlar(hedefKodlarJson);
            if (kodlar.Count == 0) return true;
            if (hedefTip == VitrinKampanyaHedefTip.Sehir)
            {
                if (string.IsNullOrWhiteSpace(kullaniciSehir)) return true; // konum belirtilmemis - tum kampanyalari goster
                return kodlar.Any(k => string.Equals(k, kullaniciSehir, StringComparison.OrdinalIgnoreCase));
            }
            if (hedefTip == VitrinKampanyaHedefTip.Ilce)
            {
                if (string.IsNullOrWhiteSpace(kullaniciIlce)) return true;
                return kodlar.Any(k => string.Equals(k, kullaniciIlce, StringComparison.OrdinalIgnoreCase));
            }
            return true;
        }

        public static List<string> ParseHedefKodlar(string json)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                var arr = ser.Deserialize<object[]>(json);
                if (arr == null) return list;
                foreach (var a in arr)
                {
                    var s = Convert.ToString(a);
                    if (!string.IsNullOrWhiteSpace(s)) list.Add(s.Trim());
                }
            }
            catch
            {
                // fallback - virgulle ayrilmis string
                foreach (var p in json.Split(','))
                {
                    var s = p.Trim();
                    if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                }
            }
            return list;
        }

        public static string SerializeHedefKodlar(IEnumerable<string> kodlar)
        {
            if (kodlar == null) return null;
            var sb = new System.Text.StringBuilder();
            sb.Append('[');
            var first = true;
            foreach (var k in kodlar)
            {
                if (string.IsNullOrWhiteSpace(k)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"');
                foreach (var c in k.Trim())
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        default:
                            if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("X4"));
                            else sb.Append(c);
                            break;
                    }
                }
                sb.Append('"');
            }
            sb.Append(']');
            return sb.ToString();
        }

        /// <summary>Aktif kampanya slotlari (BitisUtc ASC ile odeme onceligi). Konum filtresi varsa server-side veya client-side filtrelenir.</summary>
        public static List<VitrinKampanyaSlot> GetAktifSlotlar(SqlConnection conn, byte alan, int maxTake, string kullaniciSehir = null, string kullaniciIlce = null)
        {
            var list = new List<VitrinKampanyaSlot>();
            if (!TabloVarMi(conn) || maxTake <= 0) return list;

            var sliderSel = SliderGorselUrlKolonuVarMi(conn) ? "v.SliderGorselUrl" : "CAST(NULL AS NVARCHAR(500))";
            var yeniHazir = YeniKolonlarHazirMi(conn);
            var yenSel = yeniHazir
                ? "v.YonlendirmeUrl, v.Baslik, ISNULL(v.OlusturanRol,1), ISNULL(v.HedefTip,1), v.HedefKodlarJson"
                : "CAST(NULL AS NVARCHAR(500)), CAST(NULL AS NVARCHAR(200)), CAST(1 AS TINYINT), CAST(1 AS TINYINT), CAST(NULL AS NVARCHAR(MAX))";

            using (var cmd = new SqlCommand($@"
SELECT TOP (@take) v.Id, v.KursId, {sliderSel}, {yenSel}
FROM dbo.KursVitrinKampanya v
WHERE v.Alan = @alan
  AND v.Durum = @durumYayinda
  AND v.OdendiMi = 1
  AND v.BaslangicUtc <= SYSUTCDATETIME()
  AND v.BitisUtc > SYSUTCDATETIME()
ORDER BY v.BitisUtc ASC, v.Id ASC", conn))
            {
                cmd.Parameters.AddWithValue("@take", maxTake);
                cmd.Parameters.AddWithValue("@alan", alan);
                cmd.Parameters.AddWithValue("@durumYayinda", VitrinKampanyaDurumlari.Yayinda);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var hedefTip = r.GetByte(6);
                        var hedefKodlar = r.IsDBNull(7) ? null : r.GetString(7);
                        if (yeniHazir && !KampanyaKonumdaGorulurMu(hedefTip, hedefKodlar, kullaniciSehir, kullaniciIlce))
                            continue;
                        list.Add(new VitrinKampanyaSlot
                        {
                            Id = r.GetInt32(0),
                            KursId = r.IsDBNull(1) ? (int?)null : r.GetInt32(1),
                            SliderGorselUrl = r.IsDBNull(2) ? null : r.GetString(2),
                            YonlendirmeUrl = r.IsDBNull(3) ? null : r.GetString(3),
                            Baslik = r.IsDBNull(4) ? null : r.GetString(4),
                            OlusturanRol = r.GetByte(5)
                        });
                    }
                }
            }
            return list;
        }

        /// <summary>Aktif kampanyali kurs Id sirasi (BitisUtc ASC ile odeme onceligi).</summary>
        public static List<int> GetAktifKursIdleri(SqlConnection conn, byte alan, int maxTake)
        {
            return GetAktifSlotlar(conn, alan, maxTake).Where(s => s.KursId.HasValue).Select(s => s.KursId.Value).ToList();
        }

        public static List<VitrinKampanyaYonetimSatir> GetYonetimListesi(SqlConnection conn, byte? alan = null, byte? durum = null, byte? olusturanRol = null, int take = 200)
        {
            var list = new List<VitrinKampanyaYonetimSatir>();
            if (!TabloVarMi(conn)) return list;
            var sliderSel = SliderGorselUrlKolonuVarMi(conn) ? "v.SliderGorselUrl" : "CAST(NULL AS NVARCHAR(500))";
            var yeniHazir = YeniKolonlarHazirMi(conn);
            var yenSel = yeniHazir
                ? "v.YonlendirmeUrl, v.Baslik, ISNULL(v.OlusturanRol,1), ISNULL(v.HedefTip,1), v.HedefKodlarJson"
                : "CAST(NULL AS NVARCHAR(500)), CAST(NULL AS NVARCHAR(200)), CAST(1 AS TINYINT), CAST(1 AS TINYINT), CAST(NULL AS NVARCHAR(MAX))";
            var wh = "WHERE 1=1";
            if (alan.HasValue) wh += " AND v.Alan = @alan";
            if (durum.HasValue) wh += " AND v.Durum = @durum";
            if (olusturanRol.HasValue) wh += " AND ISNULL(v.OlusturanRol,1) = @rol";
            using (var cmd = new SqlCommand($@"
SELECT TOP (@take)
    v.Id, v.Alan, v.KursId,
    ISNULL(k.Ad, N''), ISNULL(ku.Ad, N''),
    {sliderSel}, {yenSel},
    v.Durum, v.OdendiMi, ISNULL(v.Tutar,0), v.BaslangicUtc, v.BitisUtc, v.OlusturmaTarihi
FROM dbo.KursVitrinKampanya v
LEFT JOIN dbo.Kurs k ON k.Id = v.KursId
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
" + wh + @"
ORDER BY v.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@take", take);
                if (alan.HasValue) cmd.Parameters.AddWithValue("@alan", alan.Value);
                if (durum.HasValue) cmd.Parameters.AddWithValue("@durum", durum.Value);
                if (olusturanRol.HasValue) cmd.Parameters.AddWithValue("@rol", olusturanRol.Value);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new VitrinKampanyaYonetimSatir
                        {
                            Id = r.GetInt32(0),
                            Alan = r.GetByte(1),
                            KursId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2),
                            KursAd = r.GetString(3),
                            KurumAd = r.GetString(4),
                            SliderGorselUrl = r.IsDBNull(5) ? null : r.GetString(5),
                            YonlendirmeUrl = r.IsDBNull(6) ? null : r.GetString(6),
                            Baslik = r.IsDBNull(7) ? null : r.GetString(7),
                            OlusturanRol = r.GetByte(8),
                            HedefTip = r.GetByte(9),
                            HedefKodlarJson = r.IsDBNull(10) ? null : r.GetString(10),
                            Durum = r.GetByte(11),
                            OdendiMi = !r.IsDBNull(12) && r.GetBoolean(12),
                            Tutar = r.GetDecimal(13),
                            BaslangicUtc = r.GetDateTime(14),
                            BitisUtc = r.GetDateTime(15),
                            OlusturmaTarihi = r.GetDateTime(16)
                        });
                    }
                }
            }
            return list;
        }

        public static VitrinKampanyaYonetimSatir GetById(SqlConnection conn, int id)
        {
            var liste = GetYonetimListesi(conn, take: int.MaxValue);
            return liste.FirstOrDefault(x => x.Id == id);
        }
    }
}
