using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;

namespace kursolog.Helpers
{
    public static class IlanReklamOzellikKodu
    {
        public const string Marketplace = "Marketplace";
        public const string Slider = "Slider";
    }

    /// <summary>0=Peşin toplu, 1=Planlı günlük kesinti, 2=İlan aktifken günlük (süre opsiyonel)</summary>
    public static class IlanReklamOdemeModu
    {
        public const byte PesinToplu = 0;
        public const byte GunlukPlanli = 1;
        public const byte IlanSureBoyunca = 2;
    }

    public static class KurumBekleyenDurum
    {
        public const byte Beklemede = 0;
        public const byte Serbest = 1;
        public const byte IadeTalep = 2;
        public const byte IadeOnay = 3;
        public const byte IadeRed = 4;
    }

    public class IlanReklamOzellikSatir
    {
        public int Id { get; set; }
        public int IlanId { get; set; }
        public string OzellikKodu { get; set; }
        public bool Aktif { get; set; }
        public int? PlanlananGun { get; set; }
        public int? KalanGun { get; set; }
        public DateTime? BaslangicUtc { get; set; }
        public DateTime? BitisUtc { get; set; }
        public byte OdemeModu { get; set; }
        public decimal ToplamAnlasilanTry { get; set; }
        public decimal OdenenTry { get; set; }
        public decimal? GunlukTry { get; set; }
        public DateTime? SonKesintiGunUtc { get; set; }
        public bool ErkenSonlandiMi { get; set; }

        public int EtkinKalanGun
        {
            get
            {
                if (ErkenSonlandiMi || !Aktif) return 0;
                if (KalanGun.HasValue) return Math.Max(0, KalanGun.Value);
                if (BitisUtc.HasValue && BaslangicUtc.HasValue)
                {
                    var k = (int)Math.Ceiling((BitisUtc.Value - DateTime.UtcNow).TotalDays);
                    return Math.Max(0, k);
                }
                return PlanlananGun ?? 0;
            }
        }

        public decimal KalanOdenecekTry
        {
            get
            {
                if (OdemeModu == IlanReklamOdemeModu.PesinToplu) return 0m;
                var kalan = ToplamAnlasilanTry - OdenenTry;
                return kalan > 0m ? kalan : 0m;
            }
        }
    }

    public static class IlanReklamOzellikHelper
    {
        public static bool TabloVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'IlanReklamOzellik'", conn, tran))
                return cmd.ExecuteScalar() != null;
        }

        public static int MaxReklamGun(int ilanGun, int? istenenGun)
        {
            if (ilanGun <= 0) return istenenGun.HasValue && istenenGun.Value > 0 ? istenenGun.Value : 0;
            if (!istenenGun.HasValue || istenenGun.Value <= 0) return ilanGun;
            return Math.Min(istenenGun.Value, ilanGun);
        }

        public static List<IlanReklamOzellikSatir> GetForIlan(SqlConnection conn, int ilanId, SqlTransaction tran = null)
        {
            var list = new List<IlanReklamOzellikSatir>();
            if (!TabloVarMi(conn, tran)) return list;
            using (var cmd = new SqlCommand(@"
SELECT Id, IlanId, OzellikKodu, Aktif, PlanlananGun, KalanGun, BaslangicUtc, BitisUtc, OdemeModu,
       ToplamAnlasilanTry, OdenenTry, GunlukTry, SonKesintiGunUtc, ErkenSonlandiMi
FROM dbo.IlanReklamOzellik WHERE IlanId = @i ORDER BY OzellikKodu", conn, tran))
            {
                cmd.Parameters.AddWithValue("@i", ilanId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(ReadRow(r));
                }
            }
            return list;
        }

        private static IlanReklamOzellikSatir ReadRow(SqlDataReader r)
        {
            return new IlanReklamOzellikSatir
            {
                Id = r.GetInt32(0),
                IlanId = r.GetInt32(1),
                OzellikKodu = r.GetString(2),
                Aktif = r.GetBoolean(3),
                PlanlananGun = r.IsDBNull(4) ? (int?)null : r.GetInt32(4),
                KalanGun = r.IsDBNull(5) ? (int?)null : r.GetInt32(5),
                BaslangicUtc = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6),
                BitisUtc = r.IsDBNull(7) ? (DateTime?)null : r.GetDateTime(7),
                OdemeModu = r.GetByte(8),
                ToplamAnlasilanTry = r.GetDecimal(9),
                OdenenTry = r.GetDecimal(10),
                GunlukTry = r.IsDBNull(11) ? (decimal?)null : r.GetDecimal(11),
                SonKesintiGunUtc = r.IsDBNull(12) ? (DateTime?)null : r.GetDateTime(12),
                ErkenSonlandiMi = r.GetBoolean(13)
            };
        }

        public static void UpsertPlan(SqlConnection conn, SqlTransaction tran, int ilanId, string kod, bool secili,
            int? planGun, byte odemeModu, decimal toplamTry, decimal gunlukTry)
        {
            if (!TabloVarMi(conn, tran) || !secili || toplamTry <= 0m) return;
            using (var cmd = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.IlanReklamOzellik WHERE IlanId = @i AND OzellikKodu = @k)
    UPDATE dbo.IlanReklamOzellik SET
        PlanlananGun = @pg, OdemeModu = @om, ToplamAnlasilanTry = @top, GunlukTry = @gunluk,
        GuncellemeTarihi = GETUTCDATE()
    WHERE IlanId = @i AND OzellikKodu = @k AND Aktif = 0 AND ErkenSonlandiMi = 0
ELSE
    INSERT INTO dbo.IlanReklamOzellik (IlanId, OzellikKodu, PlanlananGun, OdemeModu, ToplamAnlasilanTry, GunlukTry)
    VALUES (@i, @k, @pg, @om, @top, @gunluk);", conn, tran))
            {
                cmd.Parameters.AddWithValue("@i", ilanId);
                cmd.Parameters.AddWithValue("@k", kod);
                cmd.Parameters.AddWithValue("@pg", planGun.HasValue ? (object)planGun.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@om", odemeModu);
                cmd.Parameters.AddWithValue("@top", toplamTry);
                cmd.Parameters.AddWithValue("@gunluk", gunlukTry > 0m ? (object)gunlukTry : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public static decimal PesinTahsilat(decimal toplam, byte odemeModu, int planGun)
        {
            if (odemeModu == IlanReklamOdemeModu.PesinToplu) return toplam;
            if (odemeModu == IlanReklamOdemeModu.GunlukPlanli && planGun > 0 && toplam > 0m)
                return Math.Round(toplam / planGun, 2, MidpointRounding.AwayFromZero);
            return 0m;
        }

        public static void AktiveEt(SqlConnection conn, SqlTransaction tran, int reklamId, int planGun, DateTime basUtc)
        {
            var bit = planGun > 0 ? basUtc.AddDays(planGun) : (DateTime?)null;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.IlanReklamOzellik SET Aktif = 1, BaslangicUtc = @bas, BitisUtc = @bit,
    KalanGun = @kg, SonKesintiGunUtc = CAST(@bas AS DATE), GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", reklamId);
                cmd.Parameters.AddWithValue("@bas", basUtc);
                cmd.Parameters.AddWithValue("@bit", bit.HasValue ? (object)bit.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@kg", planGun > 0 ? (object)planGun : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public static decimal? IadeTutariHesapla(IlanReklamOzellikSatir r)
        {
            if (!r.Aktif && !r.ErkenSonlandiMi) return null;
            var kalanGun = r.EtkinKalanGun;
            if (r.OdemeModu == IlanReklamOdemeModu.PesinToplu)
            {
                if (r.PlanlananGun.GetValueOrDefault(0) <= 0) return 0m;
                var gunluk = r.ToplamAnlasilanTry / r.PlanlananGun.Value;
                return Math.Round(gunluk * kalanGun, 2, MidpointRounding.AwayFromZero);
            }
            return r.KalanOdenecekTry;
        }

        public static void ErkenSonlandir(SqlConnection conn, SqlTransaction tran, int reklamId)
        {
            using (var cmd = new SqlCommand(@"
UPDATE dbo.IlanReklamOzellik SET Aktif = 0, ErkenSonlandiMi = 1, KalanGun = 0, BitisUtc = GETUTCDATE(), GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", reklamId);
                cmd.ExecuteNonQuery();
            }
        }

        public static void UzatGun(SqlConnection conn, SqlTransaction tran, int reklamId, int ekGun, int maxGun)
        {
            if (ekGun <= 0) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.IlanReklamOzellik SET
    PlanlananGun = CASE WHEN PlanlananGun IS NULL THEN @ek ELSE PlanlananGun + @ek END,
    KalanGun = CASE WHEN KalanGun IS NULL THEN @ek ELSE KalanGun + @ek END,
    BitisUtc = CASE WHEN BitisUtc IS NULL THEN NULL ELSE DATEADD(day, @ek, BitisUtc) END,
    ToplamAnlasilanTry = ToplamAnlasilanTry + (ISNULL(GunlukTry,0) * @ek),
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id AND Aktif = 1 AND ErkenSonlandiMi = 0", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", reklamId);
                cmd.Parameters.AddWithValue("@ek", ekGun);
                cmd.ExecuteNonQuery();
            }
            if (maxGun > 0)
            {
                using (var cap = new SqlCommand(@"
UPDATE dbo.IlanReklamOzellik SET PlanlananGun = @m, KalanGun = CASE WHEN KalanGun > @m THEN @m ELSE KalanGun END WHERE Id = @id AND PlanlananGun > @m", conn, tran))
                {
                    cap.Parameters.AddWithValue("@id", reklamId);
                    cap.Parameters.AddWithValue("@m", maxGun);
                    cap.ExecuteNonQuery();
                }
            }
        }

        public static void ProcessGunlukKesintiler(SqlConnection conn, int kurumId, int? kullaniciId, int maxIslem = 20)
        {
            if (!TabloVarMi(conn) || !KurumBakiyeHelper.TabloVarMi(conn)) return;
            var bugun = DateTime.UtcNow.Date;
            var list = new List<Tuple<int, int, decimal, string>>();
            using (var cmd = new SqlCommand(@"
SELECT r.Id, r.IlanId, r.GunlukTry, r.OzellikKodu
FROM dbo.IlanReklamOzellik r
INNER JOIN dbo.Ilan i ON i.Id = r.IlanId AND i.KurumId = @k
WHERE r.Aktif = 1 AND r.ErkenSonlandiMi = 0
  AND r.OdemeModu IN (1, 2)
  AND r.GunlukTry IS NOT NULL AND r.GunlukTry > 0
  AND r.OdenenTry < r.ToplamAnlasilanTry
  AND (r.SonKesintiGunUtc IS NULL OR r.SonKesintiGunUtc < @bugun)
  AND (r.KalanGun IS NULL OR r.KalanGun > 0)
  AND (i.TaslakMi = 0) AND (i.SilindiMi = 0 OR i.SilindiMi IS NULL)
  AND (i.IlanBitisTarihi IS NULL OR i.IlanBitisTarihi > GETUTCDATE())", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@bugun", bugun);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(Tuple.Create(r.GetInt32(0), r.GetInt32(1), r.GetDecimal(2), r.GetString(3)));
                }
            }
            var n = 0;
            foreach (var item in list)
            {
                if (n >= maxIslem) break;
                var kes = item.Item3;
                var sonuc = KurumBakiyeHelper.UygulaHareket(conn, null, kurumId, -kes,
                    KurumBakiyeHareketTipi.ReklamHarcama, "IlanReklam", item.Item1,
                    "Gunluk reklam kesintisi " + item.Item4 + " ilan #" + item.Item2, kullaniciId);
                if (!sonuc.Basarili) continue;
                using (var upd = new SqlCommand(@"
UPDATE dbo.IlanReklamOzellik SET OdenenTry = OdenenTry + @k, SonKesintiGunUtc = @bugun,
    KalanGun = CASE WHEN KalanGun IS NULL THEN NULL ELSE CASE WHEN KalanGun <= 1 THEN 0 ELSE KalanGun - 1 END END,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn))
                {
                    upd.Parameters.AddWithValue("@id", item.Item1);
                    upd.Parameters.AddWithValue("@k", kes);
                    upd.Parameters.AddWithValue("@bugun", bugun);
                    upd.ExecuteNonQuery();
                }
                n++;
            }
        }
    }
}
