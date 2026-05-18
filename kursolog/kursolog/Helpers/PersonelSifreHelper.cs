using System;
using System.Data.SqlClient;
using System.Web;

namespace kursolog.Helpers
{
    public static class PersonelSifreHelper
    {
        public static bool KolonVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kullanici', N'SifreDegistirmeZorunlu')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static bool SifreDegistirmeZorunluMu(SqlConnection conn, int kullaniciId)
        {
            if (!KolonVarMi(conn)) return false;
            using (var cmd = new SqlCommand(
                "SELECT CAST(ISNULL(SifreDegistirmeZorunlu, 0) AS BIT) FROM dbo.Kullanici WHERE Id = @id AND Rol IN (2,3)", conn))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value && Convert.ToBoolean(o);
            }
        }

        public static void ZorunluIsaretle(SqlConnection conn, int kullaniciId, SqlTransaction tran = null)
        {
            if (!KolonVarMi(conn)) return;
            using (var cmd = new SqlCommand(
                "UPDATE dbo.Kullanici SET SifreDegistirmeZorunlu = 1 WHERE Id = @id AND Rol IN (2,3)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                cmd.ExecuteNonQuery();
            }
        }

        public static void ZorunluluguKaldir(SqlConnection conn, int kullaniciId, SqlTransaction tran = null)
        {
            if (!KolonVarMi(conn)) return;
            using (var cmd = new SqlCommand(
                "UPDATE dbo.Kullanici SET SifreDegistirmeZorunlu = 0 WHERE Id = @id AND Rol IN (2,3)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kullaniciId);
                cmd.ExecuteNonQuery();
            }
        }

        public static void OturumaYansit(HttpSessionStateBase session, bool zorunlu)
        {
            if (session == null) return;
            session["PersonelSifreDegistirmeZorunlu"] = zorunlu;
        }

        public static bool OturumdaZorunluMu(HttpSessionStateBase session)
        {
            return session != null && session["PersonelSifreDegistirmeZorunlu"] as bool? == true;
        }

        /// <summary>Admin veya personeller.sifre.yonet ile alt personel sifresi sifirlanabilir.</summary>
        public static bool SifreSifirlayabilirMi(SqlConnection conn, HttpSessionStateBase session, int hedefId)
        {
            if (!PersonelHiyerarsiHelper.PersonelYonetilebilir(conn, session, hedefId))
                return false;
            if (PersonelHiyerarsiHelper.IsTamYetkili(session))
                return true;
            return PersonelRbacService.HasYetki(session, YetkiKodlari.PersonelSifreYonet);
        }
    }
}
