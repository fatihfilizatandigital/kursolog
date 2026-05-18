using System;
using System.Data.SqlClient;
using kursolog.Controllers;

namespace kursolog.Helpers
{
    public static class KursDetaySocialLoader
    {
        public static bool SoruYorumTablolariVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(@"SELECT CASE WHEN OBJECT_ID(N'dbo.KursSoru', N'U') IS NOT NULL
                AND OBJECT_ID(N'dbo.KursOgrenciYorum', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        /// <summary>
        /// Kurs detay veya acik artirma sayfasi icin soru / yorum listelerini doldurur.
        /// </summary>
        public static void PopulateSocial(
            KursDetayViewModel model,
            SqlConnection conn,
            int kursId,
            int? oturumKullaniciId,
            int? oturumRol,
            bool refreshCourseStats = false,
            bool kursaKayitliAlreadyResolved = false)
        {
            model.OturumKullaniciId = oturumKullaniciId;
            model.OturumOgrenciMi = oturumRol == 0;
            model.YayindakiKursSorular.Clear();
            model.KendiKursSorularim.Clear();
            model.OgrenciYorumlari.Clear();

            if (refreshCourseStats)
            {
                using (var cmd = new SqlCommand(
                    "SELECT Ad, OrtalamaPuan, DegerlendirmeSayisi FROM dbo.Kurs WHERE Id=@id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", kursId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            model.Ad = r.IsDBNull(0) ? null : r.GetString(0);
                            model.OrtalamaPuan = r.IsDBNull(1) ? (decimal?)null : r.GetDecimal(1);
                            model.DegerlendirmeSayisi = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
                        }
                    }
                }
            }

            if (!kursaKayitliAlreadyResolved && oturumKullaniciId.HasValue)
            {
                using (var cmd = new SqlCommand(
                    "SELECT 1 FROM dbo.OgrenciKurs WHERE KursId=@k AND KullaniciId=@u", conn))
                {
                    cmd.Parameters.AddWithValue("@k", kursId);
                    cmd.Parameters.AddWithValue("@u", oturumKullaniciId.Value);
                    model.KursaKayitli = cmd.ExecuteScalar() != null;
                }
            }

            model.SosyalTablolarHazir = SoruYorumTablolariVarMi(conn);
            if (!model.SosyalTablolarHazir)
                return;

            using (var cmd = new SqlCommand(@"SELECT s.Id, s.SoruMetni, s.KurumCevapMetni
FROM dbo.KursSoru s WHERE s.KursId = @kid AND s.Yayinlandi = 1 ORDER BY s.OlusturmaTarihi", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        model.YayindakiKursSorular.Add(new KursDetaySoruCevapModel
                        {
                            SoruId = r.GetInt32(0),
                            Soru = r.GetString(1),
                            Cevap = r.IsDBNull(2) ? "" : r.GetString(2)
                        });
                    }
                }
            }

            if (oturumKullaniciId.HasValue && model.OturumOgrenciMi)
            {
                using (var cmd = new SqlCommand(@"SELECT s.Id, s.SoruMetni, s.KurumCevapMetni, s.Yayinlandi, s.OlusturmaTarihi
FROM dbo.KursSoru s WHERE s.KursId = @kid AND s.SoranKullaniciId = @u ORDER BY s.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kursId);
                    cmd.Parameters.AddWithValue("@u", oturumKullaniciId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.KendiKursSorularim.Add(new KursDetayKendiSoruModel
                            {
                                SoruId = r.GetInt32(0),
                                Soru = r.GetString(1),
                                Cevap = r.IsDBNull(2) ? null : r.GetString(2),
                                Yayinlandi = r.GetBoolean(3),
                                SoruTarihi = r.GetDateTime(4)
                            });
                        }
                    }
                }
            }

            if (model.KursaKayitli && oturumKullaniciId.HasValue)
            {
                using (var cmd = new SqlCommand(@"SELECT y.Yorum, y.Puan, y.OlusturmaTarihi, u.Ad, u.Soyad
FROM dbo.KursOgrenciYorum y
INNER JOIN dbo.Kullanici u ON u.Id = y.KullaniciId
WHERE y.KursId = @kid
ORDER BY y.OlusturmaTarihi DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@kid", kursId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            model.OgrenciYorumlari.Add(new KursDetayOgrenciYorumModel
                            {
                                Ad = r.GetString(3),
                                Soyad = r.GetString(4),
                                Yorum = r.GetString(0),
                                Puan = r.GetByte(1),
                                Tarih = r.GetDateTime(2)
                            });
                        }
                    }
                }
            }
        }
    }
}
