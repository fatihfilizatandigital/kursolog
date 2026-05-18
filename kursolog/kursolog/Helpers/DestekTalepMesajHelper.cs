using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace kursolog.Helpers
{
    public class DestekTalepMesajSatir
    {
        public int Id { get; set; }
        public int GonderenKullaniciId { get; set; }
        public string GonderenAdSoyad { get; set; }
        public string Icerik { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
    }

    public class DestekTalepSohbetPartialModel
    {
        public int TalepId { get; set; }
        public byte Durum { get; set; }
        public bool MesajTablosuHazir { get; set; }
        public bool MesajGonderebilir { get; set; }
        public int OturumKullaniciId { get; set; }
        public string MesajGonderAction { get; set; }
        public string MesajGonderController { get; set; }
        public object RouteValues { get; set; }
        public List<DestekTalepMesajSatir> Mesajlar { get; set; } = new List<DestekTalepMesajSatir>();
    }

    public static class DestekTalepMesajHelper
    {
        public static bool TabloVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'DestekTalepMesaj'", conn))
                return cmd.ExecuteScalar() != null;
        }

        public static bool TalepKapaliMi(SqlConnection conn, int talepId)
        {
            using (var cmd = new SqlCommand("SELECT Durum FROM dbo.DestekTalep WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", talepId);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return true;
                return Convert.ToByte(o) == 2;
            }
        }

        public static bool KullaniciTalepSahibiMi(SqlConnection conn, int talepId, int kullaniciId)
        {
            using (var cmd = new SqlCommand(
                "SELECT 1 FROM dbo.DestekTalep WHERE Id = @id AND AcanKullaniciId = @u", conn))
            {
                cmd.Parameters.AddWithValue("@id", talepId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        public static void EnsureLegacyMesajlar(SqlConnection conn, int talepId)
        {
            if (!TabloVarMi(conn)) return;

            using (var countCmd = new SqlCommand(
                "SELECT COUNT(1) FROM dbo.DestekTalepMesaj WHERE DestekTalepId = @id", conn))
            {
                countCmd.Parameters.AddWithValue("@id", talepId);
                if (Convert.ToInt32(countCmd.ExecuteScalar() ?? 0) > 0) return;
            }

            int? acanId = null;
            string icerik = null;
            string cevap = null;
            int? atananId = null;
            DateTime olusturma = DateTime.UtcNow;
            DateTime? guncelleme = null;

            using (var cmd = new SqlCommand(
                @"SELECT AcanKullaniciId, Icerik, Cevap, AtananKullaniciId, OlusturmaTarihi, GuncellemeTarihi
FROM dbo.DestekTalep WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", talepId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    acanId = r.IsDBNull(0) ? (int?)null : r.GetInt32(0);
                    icerik = r.IsDBNull(1) ? null : r.GetString(1);
                    cevap = r.IsDBNull(2) ? null : r.GetString(2);
                    atananId = r.IsDBNull(3) ? (int?)null : r.GetInt32(3);
                    olusturma = r.GetDateTime(4);
                    guncelleme = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5);
                }
            }

            if (acanId.HasValue && !string.IsNullOrWhiteSpace(icerik))
                InsertMesaj(conn, talepId, acanId.Value, icerik.Trim(), olusturma);

            if (!string.IsNullOrWhiteSpace(cevap))
            {
                var gonderen = atananId;
                if (!gonderen.HasValue)
                {
                    using (var staffCmd = new SqlCommand(
                        "SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol >= 2 ORDER BY Id", conn))
                    {
                        var o = staffCmd.ExecuteScalar();
                        if (o != null && o != DBNull.Value) gonderen = Convert.ToInt32(o);
                    }
                }

                if (gonderen.HasValue)
                    InsertMesaj(conn, talepId, gonderen.Value, cevap.Trim(), guncelleme ?? olusturma);
            }
        }

        public static List<DestekTalepMesajSatir> GetMesajlar(SqlConnection conn, int talepId)
        {
            var list = new List<DestekTalepMesajSatir>();
            if (!TabloVarMi(conn)) return list;

            EnsureLegacyMesajlar(conn, talepId);

            using (var cmd = new SqlCommand(
                @"SELECT m.Id, m.GonderenKullaniciId,
ISNULL(NULLIF(LTRIM(RTRIM(k.Ad + N' ' + k.Soyad)), N''), k.Email) AS GonderenAd,
m.Icerik, m.OlusturmaTarihi
FROM dbo.DestekTalepMesaj m
INNER JOIN dbo.Kullanici k ON k.Id = m.GonderenKullaniciId
WHERE m.DestekTalepId = @id
ORDER BY m.OlusturmaTarihi ASC, m.Id ASC", conn))
            {
                cmd.Parameters.AddWithValue("@id", talepId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new DestekTalepMesajSatir
                        {
                            Id = r.GetInt32(0),
                            GonderenKullaniciId = r.GetInt32(1),
                            GonderenAdSoyad = r.IsDBNull(2) ? "Kullanici" : r.GetString(2),
                            Icerik = r.GetString(3),
                            OlusturmaTarihi = r.GetDateTime(4)
                        });
                    }
                }
            }

            return list;
        }

        public static bool InsertMesaj(SqlConnection conn, int talepId, int gonderenId, string icerik, DateTime? olusturma = null, SqlTransaction tran = null)
        {
            if (!TabloVarMi(conn) || string.IsNullOrWhiteSpace(icerik)) return false;

            var sql = olusturma.HasValue
                ? @"INSERT INTO dbo.DestekTalepMesaj (DestekTalepId, GonderenKullaniciId, Icerik, OlusturmaTarihi)
VALUES (@talep, @gonderen, @icerik, @tarih)"
                : @"INSERT INTO dbo.DestekTalepMesaj (DestekTalepId, GonderenKullaniciId, Icerik)
VALUES (@talep, @gonderen, @icerik)";

            using (var cmd = new SqlCommand(sql, conn, tran))
            {
                cmd.Parameters.AddWithValue("@talep", talepId);
                cmd.Parameters.AddWithValue("@gonderen", gonderenId);
                cmd.Parameters.AddWithValue("@icerik", icerik.Trim());
                if (olusturma.HasValue)
                    cmd.Parameters.AddWithValue("@tarih", olusturma.Value);
                cmd.ExecuteNonQuery();
            }

            using (var upd = new SqlCommand(
                "UPDATE dbo.DestekTalep SET GuncellemeTarihi = GETUTCDATE() WHERE Id = @id", conn, tran))
            {
                upd.Parameters.AddWithValue("@id", talepId);
                upd.ExecuteNonQuery();
            }

            return true;
        }

        public static void TalepDurumIslemdeYap(SqlConnection conn, int talepId, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(
                "UPDATE dbo.DestekTalep SET Durum = 1, GuncellemeTarihi = GETUTCDATE() WHERE Id = @id AND Durum = 0", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", talepId);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
