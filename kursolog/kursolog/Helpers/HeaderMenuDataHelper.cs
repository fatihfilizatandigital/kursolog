using System;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using kursolog.Models;

namespace kursolog.Helpers
{
    public static class HeaderMenuDataHelper
    {
        private static string ConnStr => Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
            ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;

        public static HeaderUserMenuViewModel Build(HttpSessionStateBase session)
        {
            var model = new HeaderUserMenuViewModel();
            if (session == null || session["UserId"] == null)
                return model;

            var userId = session["UserId"] as int?;
            if (!userId.HasValue)
                return model;

            model.IsLoggedIn = true;
            model.UserId = userId.Value;
            model.Rol = session["UserRol"] as int? ?? 0;
            model.Ad = (session["UserAd"] as string ?? string.Empty).Trim();
            model.Soyad = (session["UserSoyad"] as string ?? string.Empty).Trim();
            model.ProfilFotoUrl = (session["UserProfilFotoUrl"] as string ?? string.Empty).Trim();
            model.TamAd = (model.Ad + " " + model.Soyad).Trim();
            model.KisaAd = string.Join(" ", new[] { model.Ad, string.IsNullOrWhiteSpace(model.Soyad) ? null : char.ToUpper(model.Soyad[0]).ToString() + "." }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (string.IsNullOrWhiteSpace(model.KisaAd))
                model.KisaAd = string.IsNullOrWhiteSpace(model.TamAd) ? "Hesabim" : model.TamAd;
            model.BasHarfler = (model.Ad.Length > 0 ? char.ToUpper(model.Ad[0]).ToString() : "H")
                + (model.Soyad.Length > 0 ? char.ToUpper(model.Soyad[0]).ToString() : string.Empty);

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                if (model.Rol == 0)
                {
                    model.SepetUrunSayisi = SepetUrunSayisi(conn, userId.Value);
                    model.FavoriSayisi = FavoriSayisi(conn, userId.Value);
                    model.OkunmamisMesajSayisi = OgrenciOkunmamisMesajSayisi(conn, userId.Value);
                }
            }

            return model;
        }

        private static int SepetUrunSayisi(SqlConnection conn, int kullaniciId)
        {
            using (var cmd = new SqlCommand(@"
SELECT ISNULL(SUM(sk.Adet), 0)
FROM dbo.Sepet s
LEFT JOIN dbo.SepetKalem sk ON sk.SepetId = s.Id
WHERE s.KullaniciId = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            }
        }

        private static int FavoriSayisi(SqlConnection conn, int kullaniciId)
        {
            if (!FavoriTablosuVarMi(conn)) return 0;
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KursFavori WHERE KullaniciId = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            }
        }

        private static int OgrenciOkunmamisMesajSayisi(SqlConnection conn, int kullaniciId)
        {
            if (!KursOgrenciMesajTablosuVarMi(conn)) return 0;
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
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            }
        }

        private static bool FavoriTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursFavori'", conn))
                return cmd.ExecuteScalar() != null;
        }

        private static bool KursOgrenciMesajTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KursOgrenciMesaj'", conn))
                return cmd.ExecuteScalar() != null;
        }
    }
}
