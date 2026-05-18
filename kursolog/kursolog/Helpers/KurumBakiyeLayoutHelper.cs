using System;
using System.Data.SqlClient;
using System.Web;

namespace kursolog.Helpers
{
    public class KurumBakiyeHeaderOzet
    {
        public bool TabloHazir { get; set; }
        public decimal Bakiye { get; set; }
        public decimal BekleyenBakiye { get; set; }
        public decimal MinLimit { get; set; }
    }

    public static class KurumBakiyeLayoutHelper
    {
        public static KurumBakiyeHeaderOzet GetHeaderOzet(HttpContextBase ctx, string connStr)
        {
            var ozet = new KurumBakiyeHeaderOzet { MinLimit = KurumBakiyeHelper.MinBakiyeLimit };
            if (ctx?.Session == null) return ozet;
            var rol = ctx.Session["UserRol"] as int?;
            if (!rol.HasValue || rol.Value != 1) return ozet;
            var kurumIdObj = ctx.Session["KurumId"];
            if (kurumIdObj == null) return ozet;
            var kurumId = Convert.ToInt32(kurumIdObj);
            try
            {
                using (var conn = new SqlConnection(connStr))
                {
                    conn.Open();
                    if (!KurumBakiyeHelper.TabloVarMi(conn)) return ozet;
                    ozet.TabloHazir = true;
                    KurumBakiyeHelper.SerbestBekleyenleriIsle(conn, kurumId, null);
                    IlanReklamOzellikHelper.ProcessGunlukKesintiler(conn, kurumId, ctx.Session["UserId"] as int?);
                    ozet.Bakiye = KurumBakiyeHelper.GetBakiye(conn, kurumId);
                    ozet.BekleyenBakiye = KurumBakiyeHelper.GetBekleyenBakiye(conn, kurumId);
                }
            }
            catch
            {
                // Header must not break layout
            }
            return ozet;
        }
    }
}
