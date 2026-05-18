using System;
using System.Data;
using System.Data.SqlClient;

namespace kursolog.Helpers
{
    /// <summary>
    /// Premium marketplace (site icinden satin alim) bayraklari — kolon yoksa geriye donuk olarak acik kabul edilir.
    /// </summary>
    public static class MarketplaceCheckoutHelper
    {
        public static bool KursMarketplaceCheckoutIzniKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'MarketplaceCheckoutIzni')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        public static bool IlanMarketplaceCheckoutIzniKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'MarketplaceCheckoutIzni')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        /// <summary>SELECT listesinde kullanilir; acik DataReader varken ayri sorgu calistirmaz.</summary>
        public static string KursMarketplaceCheckoutIzniSqlExpression(SqlConnection conn, string tableAlias = "k", SqlTransaction tran = null)
        {
            return KursMarketplaceCheckoutIzniKolonuVarMi(conn, tran)
                ? "CAST(ISNULL(" + tableAlias + ".MarketplaceCheckoutIzni, 1) AS BIT)"
                : "CAST(1 AS BIT)";
        }

        /// <summary>Kolon yoksa true (legacy).</summary>
        public static bool KursMarketplaceCheckoutIzni(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            if (!KursMarketplaceCheckoutIzniKolonuVarMi(conn, tran)) return true;
            using (var cmd = new SqlCommand("SELECT CAST(ISNULL(MarketplaceCheckoutIzni, 1) AS BIT) FROM dbo.Kurs WHERE Id=@id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToBoolean(o);
            }
        }
    }
}
