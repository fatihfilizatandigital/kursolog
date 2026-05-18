using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;

namespace kursolog.Helpers
{
    public static class KuponIndirimTipi
    {
        public const byte Yuzde = 1;
        public const byte Tutar = 2;
    }

    public static class KuponFinansman
    {
        public const byte Kurum = 1;
        public const byte Platform = 2;
    }

    public static class KuponHedefTipi
    {
        public const byte Ilan = 1;
        public const byte Kurum = 2;
        public const byte Kategori = 3;
    }

    public class KuponOzet
    {
        public int Id { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public string Aciklama { get; set; }
        public byte IndirimTipi { get; set; }
        public decimal IndirimDeger { get; set; }
        public decimal? MaxIndirimTavanTry { get; set; }
        public decimal? MinSepetTutarTry { get; set; }
        public byte Finansman { get; set; }
        public int? OlusturanKurumId { get; set; }
        public DateTime? BaslangicUtc { get; set; }
        public DateTime? BitisUtc { get; set; }
        public int? ToplamKullanimLimit { get; set; }
        public int? KullaniciBasiLimit { get; set; }
        public int KullanimSayisi { get; set; }
        public bool KullaniciAktifEdebilir { get; set; }
        public bool Gizli { get; set; }
        public string BannerMetin { get; set; }
        public bool Aktif { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public List<KuponHedefSatir> Hedefler { get; set; } = new List<KuponHedefSatir>();

        public string IndirimMetni
        {
            get
            {
                if (IndirimTipi == KuponIndirimTipi.Yuzde)
                    return "%" + IndirimDeger.ToString("0.##");
                return IndirimDeger.ToString("0.##") + " TL";
            }
        }

        public string FinansmanMetni
        {
            get { return Finansman == KuponFinansman.Platform ? "Platform" : "Kurum"; }
        }

        public string BannerGosterimMetni
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(BannerMetin)) return BannerMetin.Trim();
                return Ad + " - " + IndirimMetni + " indirim";
            }
        }

        public string KapsamOzeti
        {
            get
            {
                if (Hedefler == null || Hedefler.Count == 0) return "Tum ilanlar";
                var ilan = Hedefler.Count(x => x.HedefTip == KuponHedefTipi.Ilan);
                var kurum = Hedefler.Count(x => x.HedefTip == KuponHedefTipi.Kurum);
                var kat = Hedefler.Count(x => x.HedefTip == KuponHedefTipi.Kategori);
                var parts = new List<string>();
                if (ilan > 0) parts.Add(ilan + " ilan");
                if (kurum > 0) parts.Add(kurum + " kurum");
                if (kat > 0) parts.Add(kat + " kategori");
                return string.Join(", ", parts);
            }
        }
    }

    public class KuponHedefSatir
    {
        public byte HedefTip { get; set; }
        public int HedefId { get; set; }
        public string HedefAd { get; set; }
    }

    public class KuponKalemIndirim
    {
        public int KursId { get; set; }
        public int IlanId { get; set; }
        public int KurumId { get; set; }
        public decimal SatirToplam { get; set; }
        public decimal Indirim { get; set; }
    }

    public class KuponDogrulamaSonuc
    {
        public bool Basarili { get; set; }
        public string Mesaj { get; set; }
        public int? KuponId { get; set; }
        public string Kod { get; set; }
        public string Ad { get; set; }
        public byte Finansman { get; set; }
        public decimal IndirimToplam { get; set; }
        public decimal AraToplam { get; set; }
        public decimal Odenecek { get { return Math.Max(0m, AraToplam - IndirimToplam); } }
        public int KapsamDisiKalemSayisi { get; set; }
        public List<KuponKalemIndirim> KalemIndirimleri { get; set; } = new List<KuponKalemIndirim>();
    }

    public class SepetKalemKuponGirdi
    {
        public int KursId { get; set; }
        public decimal Fiyat { get; set; }
        public int Adet { get; set; }
    }

    public class IlanKapsamBilgi
    {
        public int IlanId { get; set; }
        public int KurumId { get; set; }
        public int? UrunId { get; set; }
        public decimal Fiyat { get; set; }
        public HashSet<int> KategoriIds { get; set; } = new HashSet<int>();
    }

    public static class KuponHelper
    {
        public static bool TabloVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'Kupon'", conn, tran))
                return cmd.ExecuteScalar() != null;
        }

        public static bool SiparisKuponKolonlariVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Siparis', N'IndirimTutarTry')", conn, tran))
            {
                var o = cmd.ExecuteScalar();
                return o != null && o != DBNull.Value;
            }
        }

        public static string NormalizeKod(string kod)
        {
            return (kod ?? string.Empty).Trim().ToUpperInvariant();
        }

        public static KuponOzet GetById(SqlConnection conn, int id, SqlTransaction tran = null)
        {
            if (!TabloVarMi(conn, tran)) return null;
            using (var cmd = new SqlCommand(SelectKuponSql + "WHERE Id = @id AND SilindiMi = 0", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", id);
                KuponOzet k;
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    k = ReadKupon(r);
                }
                k.Hedefler = GetHedefler(conn, k.Id, tran);
                return k;
            }
        }

        public static KuponOzet GetByKod(SqlConnection conn, string kod, SqlTransaction tran = null)
        {
            if (!TabloVarMi(conn, tran)) return null;
            var nk = NormalizeKod(kod);
            if (string.IsNullOrEmpty(nk)) return null;
            using (var cmd = new SqlCommand(SelectKuponSql + "WHERE Kod = @kod AND SilindiMi = 0", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kod", nk);
                KuponOzet k;
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    k = ReadKupon(r);
                }
                k.Hedefler = GetHedefler(conn, k.Id, tran);
                return k;
            }
        }

        private const string SelectKuponSql = @"
SELECT Id, Kod, Ad, Aciklama, IndirimTipi, IndirimDeger, MaxIndirimTavanTry, MinSepetTutarTry, Finansman,
       OlusturanKurumId, BaslangicUtc, BitisUtc, ToplamKullanimLimit, KullaniciBasiLimit, KullanimSayisi,
       KullaniciAktifEdebilir, Gizli, BannerMetin, Aktif, OlusturmaTarihi
FROM dbo.Kupon
";

        private static KuponOzet ReadKupon(SqlDataReader r)
        {
            return new KuponOzet
            {
                Id = r.GetInt32(0),
                Kod = r.GetString(1),
                Ad = r.GetString(2),
                Aciklama = r.IsDBNull(3) ? null : r.GetString(3),
                IndirimTipi = r.GetByte(4),
                IndirimDeger = r.GetDecimal(5),
                MaxIndirimTavanTry = r.IsDBNull(6) ? (decimal?)null : r.GetDecimal(6),
                MinSepetTutarTry = r.IsDBNull(7) ? (decimal?)null : r.GetDecimal(7),
                Finansman = r.GetByte(8),
                OlusturanKurumId = r.IsDBNull(9) ? (int?)null : r.GetInt32(9),
                BaslangicUtc = r.IsDBNull(10) ? (DateTime?)null : r.GetDateTime(10),
                BitisUtc = r.IsDBNull(11) ? (DateTime?)null : r.GetDateTime(11),
                ToplamKullanimLimit = r.IsDBNull(12) ? (int?)null : r.GetInt32(12),
                KullaniciBasiLimit = r.IsDBNull(13) ? (int?)null : r.GetInt32(13),
                KullanimSayisi = r.GetInt32(14),
                KullaniciAktifEdebilir = r.GetBoolean(15),
                Gizli = r.GetBoolean(16),
                BannerMetin = r.IsDBNull(17) ? null : r.GetString(17),
                Aktif = r.GetBoolean(18),
                OlusturmaTarihi = r.GetDateTime(19)
            };
        }

        public static List<KuponHedefSatir> GetHedefler(SqlConnection conn, int kuponId, SqlTransaction tran = null)
        {
            var list = new List<KuponHedefSatir>();
            using (var cmd = new SqlCommand("SELECT HedefTip, HedefId FROM dbo.KuponHedef WHERE KuponId = @k", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kuponId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(new KuponHedefSatir { HedefTip = r.GetByte(0), HedefId = r.GetInt32(1) });
                }
            }
            return list;
        }

        public static void SetHedefler(SqlConnection conn, SqlTransaction tran, int kuponId, IEnumerable<KuponHedefSatir> hedefler)
        {
            using (var del = new SqlCommand("DELETE FROM dbo.KuponHedef WHERE KuponId = @k", conn, tran))
            {
                del.Parameters.AddWithValue("@k", kuponId);
                del.ExecuteNonQuery();
            }
            if (hedefler == null) return;
            var seen = new HashSet<string>();
            foreach (var h in hedefler)
            {
                if (h == null) continue;
                if (h.HedefId <= 0) continue;
                var key = h.HedefTip + ":" + h.HedefId;
                if (!seen.Add(key)) continue;
                using (var ins = new SqlCommand("INSERT INTO dbo.KuponHedef (KuponId, HedefTip, HedefId) VALUES (@k, @t, @h)", conn, tran))
                {
                    ins.Parameters.AddWithValue("@k", kuponId);
                    ins.Parameters.AddWithValue("@t", h.HedefTip);
                    ins.Parameters.AddWithValue("@h", h.HedefId);
                    ins.ExecuteNonQuery();
                }
            }
        }

        public static IlanKapsamBilgi GetIlanKapsamFromKursId(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            var info = new IlanKapsamBilgi();
            using (var cmd = new SqlCommand(@"
SELECT TOP 1 i.Id, i.KurumId, i.UrunId, i.Fiyat
FROM dbo.Ilan i
WHERE i.KursId = @k AND ISNULL(i.SilindiMi, 0) = 0
ORDER BY i.Id DESC", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return info;
                    info.IlanId = r.GetInt32(0);
                    info.KurumId = r.GetInt32(1);
                    info.UrunId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2);
                    info.Fiyat = r.GetDecimal(3);
                }
            }
            if (info.UrunId.HasValue)
                info.KategoriIds = GetUrunKategoriIds(conn, info.UrunId.Value, tran);
            return info;
        }

        public static IlanKapsamBilgi GetIlanKapsamFromIlanId(SqlConnection conn, int ilanId, SqlTransaction tran = null)
        {
            var info = new IlanKapsamBilgi { IlanId = ilanId };
            using (var cmd = new SqlCommand("SELECT KurumId, UrunId, Fiyat FROM dbo.Ilan WHERE Id = @i", conn, tran))
            {
                cmd.Parameters.AddWithValue("@i", ilanId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) { info.IlanId = 0; return info; }
                    info.KurumId = r.GetInt32(0);
                    info.UrunId = r.IsDBNull(1) ? (int?)null : r.GetInt32(1);
                    info.Fiyat = r.GetDecimal(2);
                }
            }
            if (info.UrunId.HasValue)
                info.KategoriIds = GetUrunKategoriIds(conn, info.UrunId.Value, tran);
            return info;
        }

        private static HashSet<int> GetUrunKategoriIds(SqlConnection conn, int urunId, SqlTransaction tran = null)
        {
            var set = new HashSet<int>();
            // dbo.UrunKategori varsa coklu, yoksa dbo.Urun.KategoriId
            using (var checkCmd = new SqlCommand(
                @"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = N'dbo' AND TABLE_NAME = N'UrunKategori'", conn, tran))
            {
                if (checkCmd.ExecuteScalar() != null)
                {
                    using (var cmd = new SqlCommand("SELECT KategoriId FROM dbo.UrunKategori WHERE UrunId = @u", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@u", urunId);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read()) set.Add(r.GetInt32(0));
                        }
                    }
                }
            }
            if (set.Count == 0)
            {
                using (var cmd = new SqlCommand("SELECT KategoriId FROM dbo.Urun WHERE Id = @u", conn, tran))
                {
                    cmd.Parameters.AddWithValue("@u", urunId);
                    var o = cmd.ExecuteScalar();
                    if (o != null && o != DBNull.Value) set.Add(Convert.ToInt32(o));
                }
            }
            return set;
        }

        public static int? IlanIdFromKursId(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            var info = GetIlanKapsamFromKursId(conn, kursId, tran);
            return info.IlanId > 0 ? (int?)info.IlanId : null;
        }

        public static bool IlanKapsamdaMi(KuponOzet kupon, IlanKapsamBilgi ilan)
        {
            if (kupon == null || ilan == null || ilan.IlanId <= 0) return false;
            if (kupon.Hedefler == null || kupon.Hedefler.Count == 0) return true;
            foreach (var h in kupon.Hedefler)
            {
                if (h.HedefTip == KuponHedefTipi.Ilan && h.HedefId == ilan.IlanId) return true;
                if (h.HedefTip == KuponHedefTipi.Kurum && h.HedefId == ilan.KurumId) return true;
                if (h.HedefTip == KuponHedefTipi.Kategori && ilan.KategoriIds.Contains(h.HedefId)) return true;
            }
            return false;
        }

        public static int GetKullaniciKullanimSayisi(SqlConnection conn, int kuponId, int kullaniciId, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.KuponKullanim WHERE KuponId = @k AND KullaniciId = @u", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kuponId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static string TarihVeLimitMesaji(SqlConnection conn, KuponOzet k, int kullaniciId, SqlTransaction tran = null)
        {
            if (k == null) return "Kupon bulunamadi.";
            if (!k.Aktif) return "Bu kupon aktif degil.";
            var now = DateTime.UtcNow;
            if (k.BaslangicUtc.HasValue && k.BaslangicUtc.Value > now) return "Kupon henuz gecerli degil.";
            if (k.BitisUtc.HasValue && k.BitisUtc.Value < now) return "Kuponun suresi dolmus.";
            if (k.ToplamKullanimLimit.HasValue && k.KullanimSayisi >= k.ToplamKullanimLimit.Value)
                return "Kupon kullanim limiti dolmus.";
            var kisi = GetKullaniciKullanimSayisi(conn, k.Id, kullaniciId, tran);
            var kisiLimit = k.KullaniciBasiLimit ?? 1;
            if (kisiLimit > 0 && kisi >= kisiLimit) return "Bu kuponu kullanma hakkiniz dolmus.";
            return null;
        }

        public static decimal HesaplaSatirIndirim(KuponOzet k, decimal satirToplam)
        {
            if (k == null || satirToplam <= 0m) return 0m;
            decimal ind;
            if (k.IndirimTipi == KuponIndirimTipi.Yuzde)
            {
                ind = Math.Round(satirToplam * k.IndirimDeger / 100m, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                ind = k.IndirimDeger;
            }
            if (ind > satirToplam) ind = satirToplam;
            return ind > 0m ? ind : 0m;
        }

        public static KuponDogrulamaSonuc DogrulaVeHesapla(SqlConnection conn, string kod, int kullaniciId,
            IList<SepetKalemKuponGirdi> kalemler, SqlTransaction tran = null)
        {
            var sonuc = new KuponDogrulamaSonuc { Basarili = false };
            sonuc.AraToplam = kalemler != null ? kalemler.Sum(x => x.Fiyat * x.Adet) : 0m;
            if (!TabloVarMi(conn, tran))
            {
                sonuc.Mesaj = "Kupon modulu aktif degil.";
                return sonuc;
            }
            var kupon = GetByKod(conn, kod, tran);
            if (kupon == null) { sonuc.Mesaj = "Gecersiz kupon kodu."; return sonuc; }
            var lm = TarihVeLimitMesaji(conn, kupon, kullaniciId, tran);
            if (lm != null) { sonuc.Mesaj = lm; return sonuc; }
            if (kalemler == null || kalemler.Count == 0)
            {
                sonuc.Mesaj = "Sepet bos.";
                return sonuc;
            }
            if (kupon.MinSepetTutarTry.HasValue && sonuc.AraToplam < kupon.MinSepetTutarTry.Value)
            {
                sonuc.Mesaj = "Minimum sepet tutari: " + kupon.MinSepetTutarTry.Value.ToString("0.##") + " TL";
                return sonuc;
            }

            decimal toplamInd = 0m;
            var disi = 0;
            foreach (var km in kalemler)
            {
                var ilan = GetIlanKapsamFromKursId(conn, km.KursId, tran);
                if (!IlanKapsamdaMi(kupon, ilan)) { disi++; continue; }
                var satirTop = km.Fiyat * km.Adet;
                var ind = HesaplaSatirIndirim(kupon, satirTop);
                if (ind <= 0m) continue;
                sonuc.KalemIndirimleri.Add(new KuponKalemIndirim
                {
                    KursId = km.KursId,
                    IlanId = ilan.IlanId,
                    KurumId = ilan.KurumId,
                    SatirToplam = satirTop,
                    Indirim = ind
                });
                toplamInd += ind;
            }
            sonuc.KapsamDisiKalemSayisi = disi;
            if (toplamInd <= 0m)
            {
                sonuc.Mesaj = "Bu kupon sepetinizdeki urunlere uygulanamiyor.";
                return sonuc;
            }

            if (kupon.IndirimTipi == KuponIndirimTipi.Yuzde && kupon.MaxIndirimTavanTry.HasValue
                && toplamInd > kupon.MaxIndirimTavanTry.Value)
            {
                var oran = kupon.MaxIndirimTavanTry.Value / toplamInd;
                decimal yeniTop = 0m;
                for (var i = 0; i < sonuc.KalemIndirimleri.Count; i++)
                {
                    var ki = sonuc.KalemIndirimleri[i];
                    var yeni = Math.Round(ki.Indirim * oran, 2, MidpointRounding.AwayFromZero);
                    if (yeni > ki.SatirToplam) yeni = ki.SatirToplam;
                    ki.Indirim = yeni;
                    yeniTop += yeni;
                }
                toplamInd = Math.Min(yeniTop, kupon.MaxIndirimTavanTry.Value);
            }

            sonuc.Basarili = true;
            sonuc.KuponId = kupon.Id;
            sonuc.Kod = kupon.Kod;
            sonuc.Ad = kupon.Ad;
            sonuc.Finansman = kupon.Finansman;
            sonuc.IndirimToplam = toplamInd;
            return sonuc;
        }

        public static void KuponKullanimKaydet(SqlConnection conn, SqlTransaction tran, int kuponId, int kullaniciId, int siparisId, decimal indirim)
        {
            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.KuponKullanim (KuponId, KullaniciId, SiparisId, IndirimTutarTry) VALUES (@k, @u, @s, @i);
UPDATE dbo.Kupon SET KullanimSayisi = KullanimSayisi + 1, GuncellemeTarihi = GETUTCDATE() WHERE Id = @k;", conn, tran))
            {
                cmd.Parameters.AddWithValue("@k", kuponId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                cmd.Parameters.AddWithValue("@s", siparisId);
                cmd.Parameters.AddWithValue("@i", indirim);
                cmd.ExecuteNonQuery();
            }
        }

        public static void SiparisKuponKaydet(SqlConnection conn, SqlTransaction tran, int siparisId, int kuponId, string kod, decimal indirim, byte finansman)
        {
            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.SiparisKupon (SiparisId, KuponId, Kod, IndirimTutarTry, Finansman)
VALUES (@s, @k, @kod, @i, @f)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@s", siparisId);
                cmd.Parameters.AddWithValue("@k", kuponId);
                cmd.Parameters.AddWithValue("@kod", kod);
                cmd.Parameters.AddWithValue("@i", indirim);
                cmd.Parameters.AddWithValue("@f", finansman);
                cmd.ExecuteNonQuery();
            }
        }

        public static List<KuponKullanimSatir> GetKullanimGecmisi(SqlConnection conn, int kuponId, int take = 200)
        {
            var list = new List<KuponKullanimSatir>();
            using (var cmd = new SqlCommand(@"
SELECT TOP (@take) ku.Id, ku.KullaniciId, k.Email, ku.SiparisId, ku.IndirimTutarTry, ku.KullanimTarihiUtc
FROM dbo.KuponKullanim ku
LEFT JOIN dbo.Kullanici k ON k.Id = ku.KullaniciId
WHERE ku.KuponId = @id
ORDER BY ku.KullanimTarihiUtc DESC", conn))
            {
                cmd.Parameters.AddWithValue("@id", kuponId);
                cmd.Parameters.AddWithValue("@take", take);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new KuponKullanimSatir
                        {
                            Id = r.GetInt32(0),
                            KullaniciId = r.GetInt32(1),
                            KullaniciEmail = r.IsDBNull(2) ? "" : r.GetString(2),
                            SiparisId = r.IsDBNull(3) ? (int?)null : r.GetInt32(3),
                            IndirimTutarTry = r.GetDecimal(4),
                            KullanimTarihiUtc = r.GetDateTime(5)
                        });
                    }
                }
            }
            return list;
        }

        // ----- Kullanici (ogrenci) panel API'leri -----

        public static List<KuponOzet> GetKullaniciKuponlari(SqlConnection conn, int kullaniciId)
        {
            var list = new List<KuponOzet>();
            if (!TabloVarMi(conn)) return list;
            using (var cmd = new SqlCommand(@"
SELECT k.Id, k.Kod, k.Ad, k.Aciklama, k.IndirimTipi, k.IndirimDeger, k.MaxIndirimTavanTry, k.MinSepetTutarTry, k.Finansman,
       k.OlusturanKurumId, k.BaslangicUtc, k.BitisUtc, k.ToplamKullanimLimit, k.KullaniciBasiLimit, k.KullanimSayisi,
       k.KullaniciAktifEdebilir, k.Gizli, k.BannerMetin, k.Aktif, k.OlusturmaTarihi
FROM dbo.KullaniciKupon uk
INNER JOIN dbo.Kupon k ON k.Id = uk.KuponId AND k.SilindiMi = 0 AND k.Aktif = 1
WHERE uk.KullaniciId = @u
ORDER BY uk.EklemeTarihiUtc DESC", conn))
            {
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(ReadKupon(r));
                }
            }
            foreach (var k in list) k.Hedefler = GetHedefler(conn, k.Id);
            return list;
        }

        public static List<KuponOzet> GetKullaniciAktifEdebilirler(SqlConnection conn, int kullaniciId)
        {
            var list = new List<KuponOzet>();
            if (!TabloVarMi(conn)) return list;
            var now = DateTime.UtcNow;
            using (var cmd = new SqlCommand(@"
SELECT k.Id, k.Kod, k.Ad, k.Aciklama, k.IndirimTipi, k.IndirimDeger, k.MaxIndirimTavanTry, k.MinSepetTutarTry, k.Finansman,
       k.OlusturanKurumId, k.BaslangicUtc, k.BitisUtc, k.ToplamKullanimLimit, k.KullaniciBasiLimit, k.KullanimSayisi,
       k.KullaniciAktifEdebilir, k.Gizli, k.BannerMetin, k.Aktif, k.OlusturmaTarihi
FROM dbo.Kupon k
WHERE k.SilindiMi = 0 AND k.Aktif = 1 AND k.KullaniciAktifEdebilir = 1 AND k.Gizli = 0
  AND (k.BaslangicUtc IS NULL OR k.BaslangicUtc <= @now)
  AND (k.BitisUtc IS NULL OR k.BitisUtc >= @now)
  AND (k.ToplamKullanimLimit IS NULL OR k.KullanimSayisi < k.ToplamKullanimLimit)
  AND NOT EXISTS (SELECT 1 FROM dbo.KullaniciKupon uk WHERE uk.KuponId = k.Id AND uk.KullaniciId = @u)
ORDER BY k.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                cmd.Parameters.AddWithValue("@now", now);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(ReadKupon(r));
                }
            }
            foreach (var k in list) k.Hedefler = GetHedefler(conn, k.Id);
            return list;
        }

        public static bool KullaniciPaneldeMi(SqlConnection conn, int kuponId, int kullaniciId)
        {
            using (var cmd = new SqlCommand("SELECT 1 FROM dbo.KullaniciKupon WHERE KuponId = @k AND KullaniciId = @u", conn))
            {
                cmd.Parameters.AddWithValue("@k", kuponId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                return cmd.ExecuteScalar() != null;
            }
        }

        public static bool KullaniciKuponEkle(SqlConnection conn, int kuponId, int kullaniciId, out string mesaj)
        {
            var k = GetById(conn, kuponId);
            if (k == null) { mesaj = "Kupon bulunamadi."; return false; }
            return EklePaneleInternal(conn, k, kullaniciId, false, out mesaj);
        }

        public static bool KullaniciKuponEkleByKod(SqlConnection conn, string kod, int kullaniciId, out string mesaj)
        {
            var k = GetByKod(conn, kod);
            if (k == null) { mesaj = "Gecersiz kupon kodu."; return false; }
            return EklePaneleInternal(conn, k, kullaniciId, true, out mesaj);
        }

        private static bool EklePaneleInternal(SqlConnection conn, KuponOzet k, int kullaniciId, bool kodIle, out string mesaj)
        {
            mesaj = null;
            var lm = TarihVeLimitMesaji(conn, k, kullaniciId);
            if (lm != null) { mesaj = lm; return false; }
            if (!kodIle && !k.KullaniciAktifEdebilir)
            {
                mesaj = "Bu kupon listede aktive edilemez.";
                return false;
            }
            if (kodIle && !k.KullaniciAktifEdebilir && !k.Gizli)
            {
                mesaj = "Bu kupon kod ile aktive edilemez.";
                return false;
            }
            if (KullaniciPaneldeMi(conn, k.Id, kullaniciId))
            {
                mesaj = "Kupon zaten panelinizde.";
                return false;
            }
            using (var cmd = new SqlCommand("INSERT INTO dbo.KullaniciKupon (KuponId, KullaniciId) VALUES (@k, @u)", conn))
            {
                cmd.Parameters.AddWithValue("@k", k.Id);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                cmd.ExecuteNonQuery();
            }
            mesaj = "Kupon panelinize eklendi.";
            return true;
        }

        public static void KullaniciKuponKaldir(SqlConnection conn, int kuponId, int kullaniciId)
        {
            using (var cmd = new SqlCommand("DELETE FROM dbo.KullaniciKupon WHERE KuponId = @k AND KullaniciId = @u", conn))
            {
                cmd.Parameters.AddWithValue("@k", kuponId);
                cmd.Parameters.AddWithValue("@u", kullaniciId);
                cmd.ExecuteNonQuery();
            }
        }

        public static KuponOzet GetIlanIcinPanelKuponu(SqlConnection conn, int kullaniciId, int ilanId)
        {
            if (ilanId <= 0 || kullaniciId <= 0) return null;
            if (!TabloVarMi(conn)) return null;
            var ilan = GetIlanKapsamFromIlanId(conn, ilanId);
            if (ilan.IlanId <= 0) return null;
            KuponOzet best = null;
            decimal bestInd = 0m;
            foreach (var k in GetKullaniciKuponlari(conn, kullaniciId))
            {
                if (TarihVeLimitMesaji(conn, k, kullaniciId) != null) continue;
                if (!IlanKapsamdaMi(k, ilan)) continue;
                var ind = HesaplaSatirIndirim(k, ilan.Fiyat > 0m ? ilan.Fiyat : 1m);
                if (ind > bestInd)
                {
                    bestInd = ind;
                    best = k;
                }
            }
            return best;
        }

        public static KuponOzet GetKursIcinPanelKuponu(SqlConnection conn, int kullaniciId, int kursId)
        {
            var iid = IlanIdFromKursId(conn, kursId);
            if (!iid.HasValue) return null;
            return GetIlanIcinPanelKuponu(conn, kullaniciId, iid.Value);
        }

        // ----- Yonetim listeleri -----

        public static List<KuponOzet> ListKuponlar(SqlConnection conn, int? kurumId = null, bool sadeceAktif = false, string ara = null)
        {
            var list = new List<KuponOzet>();
            if (!TabloVarMi(conn)) return list;
            var wh = "WHERE SilindiMi = 0";
            if (kurumId.HasValue) wh += " AND OlusturanKurumId = @kid";
            if (sadeceAktif) wh += " AND Aktif = 1";
            if (!string.IsNullOrWhiteSpace(ara)) wh += " AND (Kod LIKE @ara OR Ad LIKE @ara)";
            using (var cmd = new SqlCommand(SelectKuponSql + wh + " ORDER BY OlusturmaTarihi DESC", conn))
            {
                if (kurumId.HasValue) cmd.Parameters.AddWithValue("@kid", kurumId.Value);
                if (!string.IsNullOrWhiteSpace(ara)) cmd.Parameters.AddWithValue("@ara", "%" + ara.Trim() + "%");
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(ReadKupon(r));
                }
            }
            foreach (var k in list) k.Hedefler = GetHedefler(conn, k.Id);
            return list;
        }

        public static int InsertKupon(SqlConnection conn, SqlTransaction tran, KuponOzet k, int? olusturanKullaniciId)
        {
            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Kupon (Kod, Ad, Aciklama, IndirimTipi, IndirimDeger, MaxIndirimTavanTry, MinSepetTutarTry,
    Finansman, OlusturanKurumId, OlusturanKullaniciId, BaslangicUtc, BitisUtc, ToplamKullanimLimit, KullaniciBasiLimit,
    KullaniciAktifEdebilir, Gizli, BannerMetin, Aktif)
VALUES (@kod, @ad, @ac, @it, @id, @mt, @ms, @fin, @kid, @uid, @bas, @bit, @tlim, @ulim,
    @kae, @giz, @ban, @akt);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tran))
            {
                BindKuponParams(cmd, k);
                cmd.Parameters.AddWithValue("@uid", olusturanKullaniciId.HasValue ? (object)olusturanKullaniciId.Value : DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static void UpdateKupon(SqlConnection conn, SqlTransaction tran, KuponOzet k)
        {
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Kupon SET
    Kod = @kod, Ad = @ad, Aciklama = @ac, IndirimTipi = @it, IndirimDeger = @id,
    MaxIndirimTavanTry = @mt, MinSepetTutarTry = @ms,
    Finansman = @fin, OlusturanKurumId = @kid,
    BaslangicUtc = @bas, BitisUtc = @bit,
    ToplamKullanimLimit = @tlim, KullaniciBasiLimit = @ulim,
    KullaniciAktifEdebilir = @kae, Gizli = @giz, BannerMetin = @ban, Aktif = @akt,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @kuponId", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kuponId", k.Id);
                BindKuponParams(cmd, k);
                cmd.ExecuteNonQuery();
            }
        }

        private static void BindKuponParams(SqlCommand cmd, KuponOzet k)
        {
            cmd.Parameters.AddWithValue("@kod", NormalizeKod(k.Kod));
            cmd.Parameters.AddWithValue("@ad", (k.Ad ?? "").Trim());
            cmd.Parameters.AddWithValue("@ac", (object)(string.IsNullOrWhiteSpace(k.Aciklama) ? null : k.Aciklama.Trim()) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@it", k.IndirimTipi);
            cmd.Parameters.AddWithValue("@id", k.IndirimDeger);
            cmd.Parameters.AddWithValue("@mt", k.MaxIndirimTavanTry.HasValue ? (object)k.MaxIndirimTavanTry.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@ms", k.MinSepetTutarTry.HasValue ? (object)k.MinSepetTutarTry.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@fin", k.Finansman);
            cmd.Parameters.AddWithValue("@kid", k.OlusturanKurumId.HasValue ? (object)k.OlusturanKurumId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@bas", k.BaslangicUtc.HasValue ? (object)k.BaslangicUtc.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@bit", k.BitisUtc.HasValue ? (object)k.BitisUtc.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@tlim", k.ToplamKullanimLimit.HasValue ? (object)k.ToplamKullanimLimit.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@ulim", k.KullaniciBasiLimit.HasValue ? (object)k.KullaniciBasiLimit.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@kae", k.KullaniciAktifEdebilir);
            cmd.Parameters.AddWithValue("@giz", k.Gizli);
            cmd.Parameters.AddWithValue("@ban", (object)(string.IsNullOrWhiteSpace(k.BannerMetin) ? null : k.BannerMetin.Trim()) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@akt", k.Aktif);
        }

        public static void SoftDelete(SqlConnection conn, int id)
        {
            using (var cmd = new SqlCommand(@"
UPDATE dbo.Kupon SET SilindiMi = 1, Aktif = 0, GuncellemeTarihi = GETUTCDATE() WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static string GenerateUniqueKod(SqlConnection conn)
        {
            for (var i = 0; i < 20; i++)
            {
                var kod = "KRS" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
                if (GetByKod(conn, kod) == null) return kod;
            }
            return "KRS" + DateTime.UtcNow.Ticks.ToString().Substring(10);
        }
    }

    public class KuponKullanimSatir
    {
        public int Id { get; set; }
        public int KullaniciId { get; set; }
        public string KullaniciEmail { get; set; }
        public int? SiparisId { get; set; }
        public decimal IndirimTutarTry { get; set; }
        public DateTime KullanimTarihiUtc { get; set; }
    }
}
