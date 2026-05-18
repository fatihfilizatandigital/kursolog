using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace kursolog.Helpers
{
    public static class PersonelRbacService
    {
        private static string ConnStr => Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
            ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;

        public static PersonelYetkiContext GetContext(int kullaniciId, int userRol)
        {
            var context = new PersonelYetkiContext();
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (var cmd = new SqlCommand(@"
SELECT DISTINCT
    r.Kod AS RolKod,
    r.Ad AS RolAd,
    y.Kod AS YetkiKod,
    pm.Kod AS ModulKod
FROM dbo.KullaniciRol kr
INNER JOIN dbo.Rol r ON r.Id = kr.RolId AND r.Aktif = 1
LEFT JOIN dbo.RolYetki ry ON ry.RolId = r.Id
LEFT JOIN dbo.YetkiKodu y ON y.Kod = ry.YetkiKodu AND y.Aktif = 1
LEFT JOIN dbo.PanelModul pm ON pm.Id = y.ModulId AND pm.Aktif = 1
WHERE kr.KullaniciId = @uid AND kr.Aktif = 1", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", kullaniciId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            if (!r.IsDBNull(0)) context.RolKodlari.Add(r.GetString(0));
                            if (!r.IsDBNull(1)) context.RolAdlari.Add(r.GetString(1));
                            if (!r.IsDBNull(2)) context.YetkiKodlari.Add(r.GetString(2));
                            if (!r.IsDBNull(3)) context.ModulKodlari.Add(r.GetString(3));
                        }
                    }
                }
            }

            if (context.RolKodlari.Contains("admin", StringComparer.OrdinalIgnoreCase) || userRol >= 3)
            {
                foreach (var yetki in PersonelIzinKatalogu.TumYetkiKodlari)
                {
                    context.YetkiKodlari.Add(yetki);
                }

                foreach (var modul in PersonelIzinKatalogu.Moduller.Select(x => x.Kod))
                {
                    context.ModulKodlari.Add(modul);
                }
            }

            return context.Normalize();
        }

        public static List<string> GetYetkiler(int kullaniciId, int userRol)
        {
            return GetContext(kullaniciId, userRol).YetkiKodlari.ToList();
        }

        public static bool HasYetki(HttpSessionStateBase session, string yetkiKodu)
        {
            if (session == null || session["UserId"] == null) return false;
            var rol = session["UserRol"] as int?;
            if (!rol.HasValue || rol.Value < 2) return false;
            if (rol.Value >= 3 || IsAdminSession(session)) return true;
            var list = session["PersonelYetkiler"] as string[];
            if (list == null) return false;
            return list.Contains(yetkiKodu, StringComparer.OrdinalIgnoreCase);
        }

        public static bool HasAnyYetki(HttpSessionStateBase session, params string[] yetkiKodlari)
        {
            if (yetkiKodlari == null || yetkiKodlari.Length == 0) return false;
            return yetkiKodlari.Any(x => HasYetki(session, x));
        }

        public static bool IsAdminSession(HttpSessionStateBase session)
        {
            if (session == null) return false;
            var rolKodlari = session["PersonelRolKodlari"] as string[];
            return rolKodlari != null && rolKodlari.Contains("admin", StringComparer.OrdinalIgnoreCase);
        }
    }

    public sealed class PersonelYetkiContext
    {
        public HashSet<string> RolKodlari { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> RolAdlari { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> YetkiKodlari { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ModulKodlari { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public PersonelYetkiContext Normalize()
        {
            return this;
        }
    }
}
