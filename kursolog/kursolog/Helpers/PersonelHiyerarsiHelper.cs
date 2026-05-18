using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace kursolog.Helpers
{
    /// <summary>
    /// Personel listesi / yönetim kapsamı: üst-alt ilişkisi, admin hesap koruması, rol atama üst küme kontrolü.
    /// </summary>
    public static class PersonelHiyerarsiHelper
    {
        public static bool IsTamYetkili(HttpSessionStateBase session)
        {
            if (session == null) return false;
            var rol = session["UserRol"] as int?;
            if (rol.HasValue && rol.Value >= 3) return true;
            return PersonelRbacService.IsAdminSession(session);
        }

        public static int? CurrentUserId(HttpSessionStateBase session)
        {
            return session?["UserId"] as int?;
        }

        public static HashSet<int> GetPersonelAltAgaci(SqlConnection conn, int kokId)
        {
            var ids = new HashSet<int>();
            using (var cmd = new SqlCommand(@"
;WITH Sub AS (
    SELECT Id FROM dbo.Kullanici WHERE UstKullaniciId = @root AND Rol IN (2, 3)
    UNION ALL
    SELECT k.Id FROM dbo.Kullanici k INNER JOIN Sub s ON k.UstKullaniciId = s.Id WHERE k.Rol IN (2, 3)
)
SELECT Id FROM Sub", conn))
            {
                cmd.Parameters.AddWithValue("@root", kokId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) ids.Add(r.GetInt32(0));
                }
            }
            return ids;
        }

        /// <summary>Kendisi ve tüm alt personeller (doğrudan / dolaylı).</summary>
        public static HashSet<int> GetPersonelErisimAgaci(SqlConnection conn, int currentUserId)
        {
            var ids = new HashSet<int> { currentUserId };
            foreach (var x in GetPersonelAltAgaci(conn, currentUserId)) ids.Add(x);
            return ids;
        }

        public static bool HedefKorumaliYoneticiHesabi(SqlConnection conn, int kullaniciId)
        {
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN EXISTS (
    SELECT 1 FROM dbo.Kullanici WHERE Id=@id AND Rol >= 3
    UNION ALL
    SELECT 1 FROM dbo.KullaniciRol kr
    INNER JOIN dbo.Rol r ON r.Id = kr.RolId
    WHERE kr.KullaniciId = @id AND kr.Aktif = 1 AND LOWER(r.Kod) = N'admin'
) THEN 1 ELSE 0 END", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar()) != 0;
            }
        }

        public static bool PanelPersoneliVarMi(SqlConnection conn, int kullaniciId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.Kullanici WHERE Id=@id AND Rol IN (2,3)", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        public static bool PersonelGorunur(SqlConnection conn, HttpSessionStateBase session, int hedefId)
        {
            var uid = CurrentUserId(session);
            if (!uid.HasValue) return false;
            if (hedefId == uid.Value) return true;
            if (!PanelPersoneliVarMi(conn, hedefId)) return false;
            if (IsTamYetkili(session)) return true;
            if (HedefKorumaliYoneticiHesabi(conn, hedefId)) return false;
            return GetPersonelErisimAgaci(conn, uid.Value).Contains(hedefId);
        }

        public static bool PersonelYonetilebilir(SqlConnection conn, HttpSessionStateBase session, int hedefId)
        {
            var uid = CurrentUserId(session);
            if (!uid.HasValue) return false;
            if (IsTamYetkili(session))
                return PanelPersoneliVarMi(conn, hedefId);
            if (HedefKorumaliYoneticiHesabi(conn, hedefId)) return false;
            if (hedefId == uid.Value) return true;
            return GetPersonelErisimAgaci(conn, uid.Value).Contains(hedefId);
        }

        public static bool RolAtanabilirMi(SqlConnection conn, HttpSessionStateBase session, int rolId)
        {
            if (IsTamYetkili(session)) return true;
            string kod;
            using (var cmd = new SqlCommand("SELECT Kod FROM dbo.Rol WHERE Id=@id AND Aktif=1", conn))
            {
                cmd.Parameters.AddWithValue("@id", rolId);
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull) return false;
                kod = Convert.ToString(o);
            }
            if (string.Equals(kod, "admin", StringComparison.OrdinalIgnoreCase)) return false;

            var assignerYetki = new HashSet<string>(session["PersonelYetkiler"] as string[] ?? new string[0], StringComparer.OrdinalIgnoreCase);
            var rolYetkiler = new List<string>();
            using (var cmd = new SqlCommand("SELECT YetkiKodu FROM dbo.RolYetki WHERE RolId=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", rolId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) rolYetkiler.Add(r.GetString(0));
                }
            }

            return rolYetkiler.All(assignerYetki.Contains);
        }

        public static bool UstAtamasiGecerliMi(SqlConnection conn, int hedefId, int? yeniUstId)
        {
            if (!yeniUstId.HasValue) return true;
            if (yeniUstId.Value == hedefId) return false;
            if (!PanelPersoneliVarMi(conn, yeniUstId.Value)) return false;
            var altlar = GetPersonelAltAgaci(conn, hedefId);
            return !altlar.Contains(yeniUstId.Value);
        }
    }
}
