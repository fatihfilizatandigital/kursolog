using System;
using System.Data.SqlClient;
using kursolog.Controllers;

namespace kursolog.Helpers
{
    public static class KurumDegerlendirmeHelper
    {
        public static bool TabloVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KurumOgrenciYorum'", conn))
                return cmd.ExecuteScalar() != null;
        }

        public static bool KurumPuanKolonlariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurum', N'OrtalamaPuan')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static bool OgrenciKurumdanSatinAlmisMi(SqlConnection conn, int kurumId, int kullaniciId)
        {
            using (var cmd = new SqlCommand(@"SELECT TOP 1 1
FROM dbo.OgrenciKurs ok
INNER JOIN dbo.Kurs k ON k.Id = ok.KursId
WHERE k.KurumId = @kurum AND ok.KullaniciId = @uid", conn))
            {
                cmd.Parameters.AddWithValue("@kurum", kurumId);
                cmd.Parameters.AddWithValue("@uid", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        public static bool KullaniciKurumYorumuVarMi(SqlConnection conn, int kurumId, int kullaniciId)
        {
            if (!TabloVarMi(conn)) return false;
            using (var cmd = new SqlCommand(
                "SELECT COUNT(1) FROM dbo.KurumOgrenciYorum WHERE KurumId = @k AND KullaniciId = @u", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0;
            }
        }

        public static void GuncelleKurumPuanIstatistik(SqlConnection conn, int kurumId)
        {
            if (!TabloVarMi(conn) || !KurumPuanKolonlariVarMi(conn)) return;
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Kurum
SET OrtalamaPuan = src.OrtalamaPuan,
    DegerlendirmeSayisi = src.DegerlendirmeSayisi
FROM dbo.Kurum ku
INNER JOIN (
    SELECT KurumId,
           CAST(AVG(CAST(Puan AS DECIMAL(10,2))) AS DECIMAL(3,2)) AS OrtalamaPuan,
           COUNT(1) AS DegerlendirmeSayisi
    FROM dbo.KurumOgrenciYorum
    WHERE KurumId = @kid
    GROUP BY KurumId
) src ON src.KurumId = ku.Id
WHERE ku.Id = @kid;

IF @@ROWCOUNT = 0
    UPDATE dbo.Kurum SET OrtalamaPuan = NULL, DegerlendirmeSayisi = 0 WHERE Id = @kid;", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                cmd.ExecuteNonQuery();
            }
        }

        public static void PopulateKurumSayfa(KurumSayfaViewModel model, SqlConnection conn, int? oturumKullaniciId, int? oturumRol)
        {
            model.KurumYorumTablosuHazir = TabloVarMi(conn);
            model.KurumOgrenciYorumlari.Clear();
            if (!model.KurumYorumTablosuHazir) return;

            YukleKurumPuanOzeti(model, conn, model.Id);
            YukleYorumListesi(model.KurumOgrenciYorumlari, conn, model.Id);

            var ogrenci = oturumRol == 0 && oturumKullaniciId.HasValue;
            model.OturumKullaniciId = oturumKullaniciId;
            if (!ogrenci) return;

            model.KurumdanSatinAlmis = OgrenciKurumdanSatinAlmisMi(conn, model.Id, oturumKullaniciId.Value);
            model.KurumYorumBirakabilir = model.KurumdanSatinAlmis
                && !KullaniciKurumYorumuVarMi(conn, model.Id, oturumKullaniciId.Value);
        }

        public static void PopulateKursDetay(KursDetayViewModel model, SqlConnection conn, int? oturumKullaniciId, int? oturumRol)
        {
            model.KurumYorumTablosuHazir = TabloVarMi(conn);
            model.KurumOgrenciYorumlari.Clear();
            if (!model.KurumYorumTablosuHazir) return;

            YukleKurumPuanOzeti(model, conn, model.KurumId);
            YukleYorumListesi(model.KurumOgrenciYorumlari, conn, model.KurumId);

            var ogrenci = oturumRol == 0 && oturumKullaniciId.HasValue;
            if (!ogrenci) return;

            model.KurumdanSatinAlmis = OgrenciKurumdanSatinAlmisMi(conn, model.KurumId, oturumKullaniciId.Value);
            model.KurumYorumBirakabilir = model.KurumdanSatinAlmis
                && !KullaniciKurumYorumuVarMi(conn, model.KurumId, oturumKullaniciId.Value);
        }

        private static void YukleKurumPuanOzeti(IKurumDegerlendirmeOzeti model, SqlConnection conn, int kurumId)
        {
            if (KurumPuanKolonlariVarMi(conn))
            {
                using (var cmd = new SqlCommand(
                    "SELECT OrtalamaPuan, DegerlendirmeSayisi FROM dbo.Kurum WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kurumId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            model.KurumOrtalamaPuan = r.IsDBNull(0) ? (decimal?)null : r.GetDecimal(0);
                            model.KurumDegerlendirmeSayisi = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                        }
                    }
                }
                return;
            }

            using (var cmd = new SqlCommand(@"SELECT
    CAST(AVG(CAST(Puan AS DECIMAL(10,2))) AS DECIMAL(3,2)),
    COUNT(1)
FROM dbo.KurumOgrenciYorum WHERE KurumId = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read() && !r.IsDBNull(1) && Convert.ToInt32(r.GetValue(1)) > 0)
                    {
                        model.KurumOrtalamaPuan = r.IsDBNull(0) ? (decimal?)null : r.GetDecimal(0);
                        model.KurumDegerlendirmeSayisi = Convert.ToInt32(r.GetValue(1));
                    }
                }
            }
        }

        private static void YukleYorumListesi(
            System.Collections.Generic.List<KursDetayOgrenciYorumModel> hedef,
            SqlConnection conn,
            int kurumId)
        {
            using (var cmd = new SqlCommand(@"SELECT y.Yorum, y.Puan, y.OlusturmaTarihi, u.Ad, u.Soyad
FROM dbo.KurumOgrenciYorum y
INNER JOIN dbo.Kullanici u ON u.Id = y.KullaniciId
WHERE y.KurumId = @kid
ORDER BY y.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        hedef.Add(new KursDetayOgrenciYorumModel
                        {
                            Yorum = r.GetString(0),
                            Puan = r.GetByte(1),
                            Tarih = r.GetDateTime(2),
                            Ad = r.GetString(3),
                            Soyad = r.GetString(4)
                        });
                    }
                }
            }
        }
    }

    public interface IKurumDegerlendirmeOzeti
    {
        decimal? KurumOrtalamaPuan { get; set; }
        int KurumDegerlendirmeSayisi { get; set; }
    }
}
