using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace kursolog.Helpers
{
    public static class KurumBakiyeHareketTipi
    {
        public const byte SatisGeliri = 1;
        public const byte ReklamHarcama = 2;
        public const byte BakiyeYukleme = 3;
        public const byte ManuelDuzeltme = 4;
        public const byte BakiyeCekim = 5;
        public const byte BekleyenSerbest = 7;
        public const byte ReklamIade = 8;
    }

    public class KurumBakiyeHareketSatir
    {
        public int Id { get; set; }
        public decimal Tutar { get; set; }
        public decimal BakiyeSonrasi { get; set; }
        public byte HareketTipi { get; set; }
        public string ReferansTipi { get; set; }
        public int? ReferansId { get; set; }
        public string Aciklama { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public string OlusturanAdSoyad { get; set; }

        public string HareketTipiMetin
        {
            get
            {
                switch (HareketTipi)
                {
                    case KurumBakiyeHareketTipi.SatisGeliri: return "Satis geliri";
                    case KurumBakiyeHareketTipi.ReklamHarcama: return "Reklam harcamasi";
                    case KurumBakiyeHareketTipi.BakiyeYukleme: return "Bakiye yukleme";
                    case KurumBakiyeHareketTipi.ManuelDuzeltme: return "Manuel duzeltme";
                    case KurumBakiyeHareketTipi.BakiyeCekim: return "Bakiye cekimi";
                    case KurumBakiyeHareketTipi.BekleyenSerbest: return "Bekleyen bakiye serbest";
                    case KurumBakiyeHareketTipi.ReklamIade: return "Reklam iadesi";
                    default: return "Diger";
                }
            }
        }
    }

    public class KurumBekleyenBakiyeSatir
    {
        public int Id { get; set; }
        public int? SiparisId { get; set; }
        public decimal Tutar { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime SerbestKalmaTarihi { get; set; }
        public byte Durum { get; set; }
        public string IadeTalepAciklama { get; set; }

        public string DurumMetin
        {
            get
            {
                switch (Durum)
                {
                    case KurumBekleyenDurum.Beklemede: return "Beklemede";
                    case KurumBekleyenDurum.Serbest: return "Serbest";
                    case KurumBekleyenDurum.IadeTalep: return "Iade talebi";
                    case KurumBekleyenDurum.IadeOnay: return "Iade onaylandi";
                    case KurumBekleyenDurum.IadeRed: return "Iade reddedildi";
                    default: return "Diger";
                }
            }
        }
    }

    public class KurumBakiyeUygulaSonuc
    {
        public bool Basarili { get; set; }
        public string Mesaj { get; set; }
        public decimal YeniBakiye { get; set; }
    }

    public static class KurumBakiyeHelper
    {
        public const decimal MinBakiyeLimit = -1000m;
        public const int SatisBeklemeGun = 15;

        public static bool TabloVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KurumBakiye'", conn, tran))
                return cmd.ExecuteScalar() != null;
        }

        public static bool BekleyenBakiyeKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.KurumBakiye', N'BekleyenBakiye')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static bool BekleyenTabloVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'KurumBekleyenBakiye'", conn))
                return cmd.ExecuteScalar() != null;
        }

        public static decimal GetBakiye(SqlConnection conn, int kurumId, SqlTransaction tran = null)
        {
            if (!TabloVarMi(conn, tran)) return 0m;
            using (var cmd = new SqlCommand("SELECT Bakiye FROM dbo.KurumBakiye WHERE KurumId = @k", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return 0m;
                return Convert.ToDecimal(o);
            }
        }

        public static decimal GetBekleyenBakiye(SqlConnection conn, int kurumId, SqlTransaction tran = null)
        {
            if (!TabloVarMi(conn) || !BekleyenBakiyeKolonuVarMi(conn)) return 0m;
            using (var cmd = new SqlCommand("SELECT BekleyenBakiye FROM dbo.KurumBakiye WHERE KurumId = @k", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return 0m;
                return Convert.ToDecimal(o);
            }
        }

        private static void SetBekleyenBakiye(SqlConnection conn, SqlTransaction tran, int kurumId, decimal yeniBekleyen)
        {
            using (var cmd = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.KurumBakiye WHERE KurumId = @k)
    UPDATE dbo.KurumBakiye SET BekleyenBakiye = @b, GuncellemeTarihi = GETUTCDATE() WHERE KurumId = @k;
ELSE
    INSERT INTO dbo.KurumBakiye (KurumId, Bakiye, BekleyenBakiye) VALUES (@k, 0, @b);", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@b", yeniBekleyen);
                cmd.ExecuteNonQuery();
            }
        }

        public static bool HarcamaUygunMu(decimal mevcutBakiye, decimal harcamaTutari)
        {
            if (harcamaTutari <= 0m) return true;
            return mevcutBakiye - harcamaTutari >= MinBakiyeLimit;
        }

        public static KurumBakiyeUygulaSonuc UygulaHareket(
            SqlConnection conn,
            SqlTransaction tran,
            int kurumId,
            decimal tutar,
            byte hareketTipi,
            string referansTipi,
            int? referansId,
            string aciklama,
            int? olusturanKullaniciId)
        {
            var sonuc = new KurumBakiyeUygulaSonuc();
            if (!TabloVarMi(conn, tran))
            {
                sonuc.Mesaj = "Bakiye modulu henuz aktif degil.";
                return sonuc;
            }

            if (tutar == 0m)
            {
                sonuc.Basarili = true;
                sonuc.YeniBakiye = GetBakiye(conn, kurumId, tran);
                return sonuc;
            }

            var mevcut = GetBakiye(conn, kurumId, tran);
            var yeni = mevcut + tutar;

            if (tutar < 0m && yeni < MinBakiyeLimit)
            {
                sonuc.Mesaj = "Bakiye limiti asildi. Minimum bakiye " + MinBakiyeLimit.ToString("0.##") + " TL'dir. Lutfen bakiye yukleyin.";
                sonuc.YeniBakiye = mevcut;
                return sonuc;
            }

            using (var upsert = new SqlCommand(@"
IF EXISTS (SELECT 1 FROM dbo.KurumBakiye WHERE KurumId = @k)
    UPDATE dbo.KurumBakiye SET Bakiye = @b, GuncellemeTarihi = GETUTCDATE() WHERE KurumId = @k;
ELSE
    INSERT INTO dbo.KurumBakiye (KurumId, Bakiye) VALUES (@k, @b);", conn, tran))
            {
                upsert.Parameters.AddWithValue("@k", kurumId);
                upsert.Parameters.AddWithValue("@b", yeni);
                upsert.ExecuteNonQuery();
            }

            using (var ins = new SqlCommand(@"
INSERT INTO dbo.KurumBakiyeHareket (KurumId, Tutar, BakiyeSonrasi, HareketTipi, ReferansTipi, ReferansId, Aciklama, OlusturanKullaniciId)
VALUES (@k, @t, @bs, @tip, @refTip, @refId, @acik, @uid)", conn, tran))
            {
                ins.Parameters.AddWithValue("@k", kurumId);
                ins.Parameters.AddWithValue("@t", tutar);
                ins.Parameters.AddWithValue("@bs", yeni);
                ins.Parameters.AddWithValue("@tip", hareketTipi);
                ins.Parameters.AddWithValue("@refTip", string.IsNullOrWhiteSpace(referansTipi) ? (object)DBNull.Value : referansTipi.Trim());
                ins.Parameters.AddWithValue("@refId", referansId.HasValue ? (object)referansId.Value : DBNull.Value);
                ins.Parameters.AddWithValue("@acik", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                ins.Parameters.AddWithValue("@uid", olusturanKullaniciId.HasValue ? (object)olusturanKullaniciId.Value : DBNull.Value);
                ins.ExecuteNonQuery();
            }

            sonuc.Basarili = true;
            sonuc.YeniBakiye = yeni;
            return sonuc;
        }

        public static List<KurumBakiyeHareketSatir> GetHareketler(SqlConnection conn, int kurumId, int limit = 30)
        {
            var list = new List<KurumBakiyeHareketSatir>();
            if (!TabloVarMi(conn)) return list;

            using (var cmd = new SqlCommand(@"
SELECT TOP (@lim) h.Id, h.Tutar, h.BakiyeSonrasi, h.HareketTipi, h.ReferansTipi, h.ReferansId, h.Aciklama, h.OlusturmaTarihi,
ISNULL(NULLIF(LTRIM(RTRIM(k.Ad + N' ' + k.Soyad)), N''), k.Email) AS OlusturanAd
FROM dbo.KurumBakiyeHareket h
LEFT JOIN dbo.Kullanici k ON k.Id = h.OlusturanKullaniciId
WHERE h.KurumId = @kid
ORDER BY h.OlusturmaTarihi DESC, h.Id DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kurumId);
                cmd.Parameters.AddWithValue("@lim", limit < 1 ? 30 : limit);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumBakiyeHareketSatir
                        {
                            Id = r.GetInt32(0),
                            Tutar = r.GetDecimal(1),
                            BakiyeSonrasi = r.GetDecimal(2),
                            HareketTipi = r.GetByte(3),
                            ReferansTipi = r.IsDBNull(4) ? null : r.GetString(4),
                            ReferansId = r.IsDBNull(5) ? (int?)null : r.GetInt32(5),
                            Aciklama = r.IsDBNull(6) ? null : r.GetString(6),
                            OlusturmaTarihi = r.GetDateTime(7),
                            OlusturanAdSoyad = r.IsDBNull(8) ? null : r.GetString(8)
                        });
                    }
                }
            }

            return list;
        }

        public static int? GetKurumIdForKurs(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT KurumId FROM dbo.Kurs WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return null;
                return Convert.ToInt32(o);
            }
        }

        public static void SatisGeliriKaydet(SqlConnection conn, SqlTransaction tran, int siparisId, IEnumerable<Tuple<int, decimal>> kurumTutarlar, int? olusturanKullaniciId)
        {
            if (!BekleyenTabloVarMi(conn))
            {
                SatisGeliriAnindaKaydet(conn, tran, siparisId, kurumTutarlar, olusturanKullaniciId);
                return;
            }
            SatisBekleyenKaydet(conn, tran, siparisId, kurumTutarlar);
        }

        public static void SatisGeliriAnindaKaydet(SqlConnection conn, SqlTransaction tran, int siparisId, IEnumerable<Tuple<int, decimal>> kurumTutarlar, int? olusturanKullaniciId)
        {
            if (!TabloVarMi(conn) || kurumTutarlar == null) return;
            foreach (var satir in kurumTutarlar)
            {
                if (satir.Item1 <= 0 || satir.Item2 <= 0m) continue;
                UygulaHareket(conn, tran, satir.Item1, satir.Item2, KurumBakiyeHareketTipi.SatisGeliri,
                    "Siparis", siparisId, "Siparis #" + siparisId + " satis geliri", olusturanKullaniciId);
            }
        }

        public static void SatisBekleyenKaydet(SqlConnection conn, SqlTransaction tran, int siparisId, IEnumerable<Tuple<int, decimal>> kurumTutarlar)
        {
            if (!TabloVarMi(conn) || !BekleyenTabloVarMi(conn) || kurumTutarlar == null) return;
            var serbest = DateTime.UtcNow.AddDays(SatisBeklemeGun);
            foreach (var satir in kurumTutarlar)
            {
                if (satir.Item1 <= 0 || satir.Item2 <= 0m) continue;
                using (var ins = new SqlCommand(@"
INSERT INTO dbo.KurumBekleyenBakiye (KurumId, SiparisId, Tutar, SerbestKalmaTarihi, Durum)
VALUES (@k, @s, @t, @serbest, 0)", conn, tran))
                {
                    ins.Parameters.AddWithValue("@k", satir.Item1);
                    ins.Parameters.AddWithValue("@s", siparisId);
                    ins.Parameters.AddWithValue("@t", satir.Item2);
                    ins.Parameters.AddWithValue("@serbest", serbest);
                    ins.ExecuteNonQuery();
                }
                var mevcutB = GetBekleyenBakiye(conn, satir.Item1, tran);
                SetBekleyenBakiye(conn, tran, satir.Item1, mevcutB + satir.Item2);
            }
        }

        public static void SerbestBekleyenleriIsle(SqlConnection conn, int kurumId, int? kullaniciId)
        {
            if (!TabloVarMi(conn) || !BekleyenTabloVarMi(conn)) return;
            var list = new List<Tuple<int, decimal>>();
            using (var cmd = new SqlCommand(@"
SELECT Id, Tutar FROM dbo.KurumBekleyenBakiye
WHERE KurumId = @k AND Durum = 0 AND SerbestKalmaTarihi <= GETUTCDATE()", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(Tuple.Create(r.GetInt32(0), r.GetDecimal(1)));
                }
            }
            foreach (var row in list)
            {
                SqlTransaction tran = null;
                try
                {
                    tran = conn.BeginTransaction();
                    using (var upd = new SqlCommand("UPDATE dbo.KurumBekleyenBakiye SET Durum = 1 WHERE Id = @id AND Durum = 0", conn, tran))
                    {
                        upd.Parameters.AddWithValue("@id", row.Item1);
                        if (upd.ExecuteNonQuery() != 1) { tran.Rollback(); continue; }
                    }
                    var bek = GetBekleyenBakiye(conn, kurumId, tran);
                    SetBekleyenBakiye(conn, tran, kurumId, Math.Max(0m, bek - row.Item2));
                    UygulaHareket(conn, tran, kurumId, row.Item2, KurumBakiyeHareketTipi.SatisGeliri,
                        "BekleyenBakiye", row.Item1, "Siparis geliri (15 gun bekleme sonrasi)", kullaniciId);
                    tran.Commit();
                }
                catch
                {
                    if (tran != null) try { tran.Rollback(); } catch { }
                }
            }
        }

        public static bool IadeTalebiOlustur(SqlConnection conn, int kurumId, int bekleyenId, string aciklama, out string mesaj)
        {
            mesaj = null;
            if (!BekleyenTabloVarMi(conn)) { mesaj = "Bekleyen bakiye modulu aktif degil."; return false; }
            using (var cmd = new SqlCommand(@"
UPDATE dbo.KurumBekleyenBakiye SET Durum = 2, IadeTalepAciklama = @a, IadeTalepTarihi = GETUTCDATE()
WHERE Id = @id AND KurumId = @k AND Durum = 0", conn))
            {
                cmd.Parameters.AddWithValue("@id", bekleyenId);
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@a", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama.Trim());
                if (cmd.ExecuteNonQuery() != 1)
                {
                    mesaj = "Talep olusturulamadi. Kayit bulunamadi veya zaten islenmis.";
                    return false;
                }
            }
            return true;
        }

        public static List<KurumBekleyenBakiyeSatir> GetBekleyenKayitlar(SqlConnection conn, int kurumId, int limit = 30)
        {
            var list = new List<KurumBekleyenBakiyeSatir>();
            if (!BekleyenTabloVarMi(conn)) return list;
            using (var cmd = new SqlCommand(@"
SELECT TOP (@lim) Id, SiparisId, Tutar, OlusturmaTarihi, SerbestKalmaTarihi, Durum, IadeTalepAciklama
FROM dbo.KurumBekleyenBakiye WHERE KurumId = @k
ORDER BY OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@k", kurumId);
                cmd.Parameters.AddWithValue("@lim", limit);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KurumBekleyenBakiyeSatir
                        {
                            Id = r.GetInt32(0),
                            SiparisId = r.IsDBNull(1) ? (int?)null : r.GetInt32(1),
                            Tutar = r.GetDecimal(2),
                            OlusturmaTarihi = r.GetDateTime(3),
                            SerbestKalmaTarihi = r.GetDateTime(4),
                            Durum = r.GetByte(5),
                            IadeTalepAciklama = r.IsDBNull(6) ? null : r.GetString(6)
                        });
                    }
                }
            }
            return list;
        }

        public static bool PersonelIadeIsle(SqlConnection conn, int bekleyenId, bool onayla, string not, int personelId, out string mesaj)
        {
            mesaj = null;
            if (!BekleyenTabloVarMi(conn)) { mesaj = "Tablo yok."; return false; }
            int kurumId;
            decimal tutar;
            byte durum;
            using (var cmd = new SqlCommand("SELECT KurumId, Tutar, Durum FROM dbo.KurumBekleyenBakiye WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", bekleyenId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) { mesaj = "Kayit bulunamadi."; return false; }
                    kurumId = r.GetInt32(0);
                    tutar = r.GetDecimal(1);
                    durum = r.GetByte(2);
                }
            }
            if (durum != KurumBekleyenDurum.IadeTalep) { mesaj = "Kayit iade talebi durumunda degil."; return false; }
            SqlTransaction tran = null;
            try
            {
                tran = conn.BeginTransaction();
                var yeniDurum = onayla ? KurumBekleyenDurum.IadeOnay : KurumBekleyenDurum.IadeRed;
                using (var upd = new SqlCommand(@"
UPDATE dbo.KurumBekleyenBakiye SET Durum = @d, PersonelIslemNotu = @n, PersonelIslemTarihi = GETUTCDATE(), PersonelKullaniciId = @p
WHERE Id = @id AND Durum = 2", conn, tran))
                {
                    upd.Parameters.AddWithValue("@d", yeniDurum);
                    upd.Parameters.AddWithValue("@n", string.IsNullOrWhiteSpace(not) ? (object)DBNull.Value : not.Trim());
                    upd.Parameters.AddWithValue("@p", personelId);
                    upd.Parameters.AddWithValue("@id", bekleyenId);
                    if (upd.ExecuteNonQuery() != 1) { tran.Rollback(); mesaj = "Guncellenemedi."; return false; }
                }
                if (onayla)
                {
                    var bek = GetBekleyenBakiye(conn, kurumId, tran);
                    SetBekleyenBakiye(conn, tran, kurumId, Math.Max(0m, bek - tutar));
                }
                tran.Commit();
                mesaj = onayla ? "Iade onaylandi." : "Iade reddedildi.";
                return true;
            }
            catch (Exception ex)
            {
                if (tran != null) try { tran.Rollback(); } catch { }
                mesaj = ex.Message;
                return false;
            }
        }

        public static void ReklamIadeUygula(SqlConnection conn, SqlTransaction tran, int kurumId, decimal tutar, int? ilanReklamId, int? kullaniciId, string aciklama)
        {
            if (tutar <= 0m) return;
            UygulaHareket(conn, tran, kurumId, tutar, KurumBakiyeHareketTipi.ReklamIade,
                "IlanReklam", ilanReklamId, aciklama, kullaniciId);
        }
    }
}
