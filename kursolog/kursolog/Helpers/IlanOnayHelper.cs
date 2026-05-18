using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;

namespace kursolog.Helpers
{
    public static class IlanOnayDurumu
    {
        public const byte Beklemede = 0;
        public const byte Onaylandi = 1;
        public const byte Reddedildi = 2;
    }

    public class IlanOnayBekleyenSatir
    {
        public int Id { get; set; }
        public string Baslik { get; set; }
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
        public int? KursId { get; set; }
        public string KursAd { get; set; }
        public decimal Fiyat { get; set; }
        public string KapakGorsel { get; set; }
        public string KisaAciklama { get; set; }
        public string Aciklama { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        public byte OnayDurumu { get; set; }
        public string OnayNotu { get; set; }
    }

    public static class IlanOnayHelper
    {
        public static bool KolonlarHazirMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'OnayDurumu')", conn, tran))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static string KritikAlanHashHesapla(string baslik, string aciklama, string kisaAciklama, string kapakGorsel)
        {
            var raw = (baslik ?? "").Trim() + "|" +
                      (aciklama ?? "").Trim() + "|" +
                      (kisaAciklama ?? "").Trim() + "|" +
                      (kapakGorsel ?? "").Trim();
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool OnayGerekliMi(string eskiHash, string yeniHash)
        {
            if (string.IsNullOrEmpty(eskiHash) || string.IsNullOrEmpty(yeniHash)) return true;
            return !string.Equals(eskiHash, yeniHash, StringComparison.OrdinalIgnoreCase);
        }

        public static void IlanOnayBekletmeyeAl(SqlConnection conn, SqlTransaction tran, int ilanId, string yeniHash)
        {
            if (!KolonlarHazirMi(conn, tran)) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Ilan SET
    OnayDurumu = @bekleme,
    OnayNotu = NULL,
    Aktif = 0,
    KritikAlanHash = @h,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@bekleme", IlanOnayDurumu.Beklemede);
                cmd.Parameters.AddWithValue("@id", ilanId);
                cmd.Parameters.AddWithValue("@h", (object)yeniHash ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public static void OnaylaIlan(SqlConnection conn, SqlTransaction tran, int ilanId, int? personelId)
        {
            if (!KolonlarHazirMi(conn, tran)) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Ilan SET
    OnayDurumu = @onay,
    OnayNotu = NULL,
    SonOnayTarihi = GETUTCDATE(),
    SonOnaylayanKullaniciId = @uid,
    Aktif = CASE WHEN ISNULL(TaslakMi, 0) = 1 THEN Aktif ELSE 1 END,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@onay", IlanOnayDurumu.Onaylandi);
                cmd.Parameters.AddWithValue("@id", ilanId);
                cmd.Parameters.AddWithValue("@uid", personelId.HasValue ? (object)personelId.Value : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public static void RedIlan(SqlConnection conn, SqlTransaction tran, int ilanId, string not, int? personelId)
        {
            if (!KolonlarHazirMi(conn, tran)) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Ilan SET
    OnayDurumu = @red,
    OnayNotu = @not,
    SonOnayTarihi = GETUTCDATE(),
    SonOnaylayanKullaniciId = @uid,
    Aktif = 0,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@red", IlanOnayDurumu.Reddedildi);
                cmd.Parameters.AddWithValue("@id", ilanId);
                cmd.Parameters.AddWithValue("@not", string.IsNullOrWhiteSpace(not) ? (object)DBNull.Value : not.Trim());
                cmd.Parameters.AddWithValue("@uid", personelId.HasValue ? (object)personelId.Value : DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public static List<IlanOnayBekleyenSatir> GetBekleyenIlanlar(SqlConnection conn, int take = 100)
        {
            var list = new List<IlanOnayBekleyenSatir>();
            if (!KolonlarHazirMi(conn)) return list;
            using (var cmd = new SqlCommand(@"
SELECT TOP (@take) i.Id, i.Baslik, i.KurumId, ISNULL(ku.Ad,'') AS KurumAd,
       i.KursId, ISNULL(k.Ad,'') AS KursAd, i.Fiyat, ISNULL(i.KapakGorsel,''),
       ISNULL(i.KisaAciklama,''), ISNULL(i.Aciklama,''), i.OlusturmaTarihi, i.GuncellemeTarihi,
       ISNULL(i.OnayDurumu, 0), ISNULL(i.OnayNotu, '')
FROM dbo.Ilan i
INNER JOIN dbo.Kurum ku ON ku.Id = i.KurumId
LEFT JOIN dbo.Kurs k ON k.Id = i.KursId
WHERE i.OnayDurumu = 0 AND ISNULL(i.SilindiMi, 0) = 0
ORDER BY i.GuncellemeTarihi DESC, i.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@take", take);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new IlanOnayBekleyenSatir
                        {
                            Id = r.GetInt32(0),
                            Baslik = r.GetString(1),
                            KurumId = r.GetInt32(2),
                            KurumAd = r.GetString(3),
                            KursId = r.IsDBNull(4) ? (int?)null : r.GetInt32(4),
                            KursAd = r.GetString(5),
                            Fiyat = r.GetDecimal(6),
                            KapakGorsel = r.GetString(7),
                            KisaAciklama = r.GetString(8),
                            Aciklama = r.GetString(9),
                            OlusturmaTarihi = r.GetDateTime(10),
                            GuncellemeTarihi = r.IsDBNull(11) ? (DateTime?)null : r.GetDateTime(11),
                            OnayDurumu = r.GetByte(12),
                            OnayNotu = r.GetString(13)
                        });
                    }
                }
            }
            return list;
        }

        public static int BekleyenSayisi(SqlConnection conn)
        {
            if (!KolonlarHazirMi(conn)) return 0;
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Ilan WHERE OnayDurumu = 0 AND ISNULL(SilindiMi,0)=0", conn))
                return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public static string GetIlanKritikAlanHash(SqlConnection conn, int ilanId, SqlTransaction tran = null)
        {
            if (!KolonlarHazirMi(conn, tran)) return null;
            using (var cmd = new SqlCommand("SELECT KritikAlanHash FROM dbo.Ilan WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", ilanId);
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? null : (string)o;
            }
        }
    }
}
