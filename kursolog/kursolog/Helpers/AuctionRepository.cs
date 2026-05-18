using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using kursolog.Models;

namespace kursolog.Helpers
{
    public static class AuctionRepository
    {
        public static bool AcikArtirmaTablolariHazir(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.AcikArtirma', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                cmd.Transaction = tran;
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        public static bool KursSatisTipiKolonuVarMi(SqlConnection conn, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Kurs', N'SatisTipi')", conn))
            {
                cmd.Transaction = tran;
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        public static bool SiparisTipKolonlariHazir(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN COL_LENGTH(N'dbo.Siparis', N'SiparisTuru') IS NOT NULL AND COL_LENGTH(N'dbo.SiparisKalem', N'KalemTipi') IS NOT NULL THEN 1 ELSE 0 END", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static bool IlanTablosuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID(N'dbo.Ilan', N'U') IS NOT NULL THEN 1 ELSE 0 END", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        private static bool IlanHemenAlFiyatKolonuVarMi(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'HemenAlFiyat')", conn))
            {
                var o = cmd.ExecuteScalar();
                return o != null && !(o is DBNull) && Convert.ToInt32(o) > 0;
            }
        }

        /// <summary>Acik artirmaya bagli ilanda tanimli hemen al fiyati.</summary>
        public static decimal? GetIlanHemenAlFiyat(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            if (!IlanTablosuVarMi(conn) || !IlanHemenAlFiyatKolonuVarMi(conn)) return null;

            var sil = "";
            using (var chk = new SqlCommand("SELECT COL_LENGTH(N'dbo.Ilan', N'SilindiMi')", conn, tran))
            {
                var o = chk.ExecuteScalar();
                if (o != null && !(o is DBNull) && Convert.ToInt32(o) > 0)
                    sil = " AND ISNULL(i.SilindiMi,0)=0";
            }

            using (var cmd = new SqlCommand("SELECT TOP 1 i.HemenAlFiyat FROM dbo.Ilan i WHERE i.KursId = @kid" + sil + " ORDER BY i.Id DESC", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                var v = cmd.ExecuteScalar();
                if (v == null || v is DBNull) return null;
                var d = Convert.ToDecimal(v);
                return d > 0 ? (decimal?)d : null;
            }
        }

        /// <summary>
        /// Acik artirma kursu icin hemen al sepet fiyati: ilanda fiyat var, kurs satis tipi acik artirma ve muzayedesi zamanlandi/canli olmalidir.
        /// </summary>
        public static bool TryGetAuctionBuyNowPrice(SqlConnection conn, int kursId, out decimal price)
        {
            price = 0m;
            if (!AcikArtirmaTablolariHazir(conn) || !KursSatisTipiKolonuVarMi(conn)) return false;

            SyncStatuses(conn);
            if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, kursId)) return false;

            using (var cmd = new SqlCommand(@"SELECT ISNULL(SatisTipi, 0) FROM dbo.Kurs WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull || Convert.ToByte(o) != AuctionHelper.SatisTipiAcikArtirma) return false;
            }

            var ha = GetIlanHemenAlFiyat(conn, kursId);
            if (!ha.HasValue) return false;

            using (var cmd = new SqlCommand(@"
SELECT TOP 1 Durum FROM dbo.AcikArtirma WHERE KursId = @kid AND Aktif = 1 ORDER BY Id DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                var o = cmd.ExecuteScalar();
                if (o == null || o is DBNull) return false;
                var d = Convert.ToByte(o);
                if (d != AuctionDurumlari.Zamanlandi && d != AuctionDurumlari.Canli) return false;
            }

            price = ha.Value;
            return true;
        }

        public static void TryReadKursKontenjanVeKayit(SqlConnection conn, int kursId, SqlTransaction tran, out int? kontenjan, out int kayitSayisi)
        {
            kontenjan = null;
            kayitSayisi = 0;
            using (var cmd = new SqlCommand(@"
SELECT CASE WHEN COL_LENGTH(N'dbo.Kurs', N'Kontenjan') IS NULL THEN NULL ELSE k.Kontenjan END,
       (SELECT COUNT(1) FROM dbo.OgrenciKurs ok WHERE ok.KursId = k.Id)
FROM dbo.Kurs k WHERE k.Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    kontenjan = r.IsDBNull(0) ? (int?)null : Convert.ToInt32(r.GetValue(0));
                    kayitSayisi = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                }
            }
        }

        /// <summary>Kontenjan tanimliysa: min(yapilandirilan kazanan, bos yer). Degilse yapilandirilan kazanan.</summary>
        public static int GetEffectiveAuctionWinnerSlots(SqlConnection conn, int kursId, int configuredWinners, SqlTransaction tran = null)
        {
            TryReadKursKontenjanVeKayit(conn, kursId, tran, out var kontenjan, out var kayitli);
            if (!kontenjan.HasValue || kontenjan.Value <= 0)
                return Math.Max(0, configuredWinners);

            var bos = kontenjan.Value - kayitli;
            if (bos <= 0) return 0;
            return Math.Max(0, Math.Min(configuredWinners, bos));
        }

        /// <summary>Hemen al veya diger kayitlar kontenjani doldurursa acik artirmayi sonlandirir.</summary>
        public static void RefreshAuctionCapacityForKurs(SqlConnection conn, int kursId)
        {
            if (!AcikArtirmaTablolariHazir(conn)) return;

            SyncStatuses(conn);

            int? auctionId = null;
            using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.AcikArtirma WHERE KursId = @kid AND Aktif = 1 ORDER BY Id DESC", conn))
            {
                cmd.Parameters.AddWithValue("@kid", kursId);
                var o = cmd.ExecuteScalar();
                if (o != null && !(o is DBNull)) auctionId = Convert.ToInt32(o);
            }
            if (!auctionId.HasValue) return;

            TryReadKursKontenjanVeKayit(conn, kursId, null, out var kontenjan, out var kayitli);
            if (!kontenjan.HasValue || kontenjan.Value <= 0) return;
            if (kayitli < kontenjan.Value) return;

            byte? durum = null;
            DateTime? aciklanma = null;
            using (var cmd = new SqlCommand("SELECT Durum, AciklanmaTarihi FROM dbo.AcikArtirma WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId.Value);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    durum = r.GetByte(0);
                    aciklanma = r.IsDBNull(1) ? (DateTime?)null : r.GetDateTime(1);
                }
            }

            if (!durum.HasValue || (durum.Value != AuctionDurumlari.Zamanlandi && durum.Value != AuctionDurumlari.Canli))
                return;

            var yeniDurum = aciklanma.HasValue && aciklanma.Value > DateTime.UtcNow
                ? AuctionDurumlari.AciklanmaBekliyor
                : AuctionDurumlari.Sonuclandi;

            using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirma
SET Durum = @durum,
    BitisTarihi = CASE WHEN BitisTarihi > GETUTCDATE() THEN GETUTCDATE() ELSE BitisTarihi END,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id AND Aktif = 1 AND Durum IN (@zamanlandi, @canli)", conn))
            {
                cmd.Parameters.AddWithValue("@durum", yeniDurum);
                cmd.Parameters.AddWithValue("@id", auctionId.Value);
                cmd.Parameters.AddWithValue("@zamanlandi", AuctionDurumlari.Zamanlandi);
                cmd.Parameters.AddWithValue("@canli", AuctionDurumlari.Canli);
                cmd.ExecuteNonQuery();
            }

            InsertLog(conn, auctionId.Value, null, "kontenjan_dolu", "Kontenjan doldu; acik artirma otomatik sonlandirildi.", null);
            EnsureWinners(conn, auctionId.Value);
        }

        public static void SyncStatuses(SqlConnection conn)
        {
            if (!AcikArtirmaTablolariHazir(conn)) return;

            using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirma
SET Durum = CASE
        WHEN Aktif = 0 THEN 5
        WHEN Durum = 0 AND BaslangicTarihi > GETUTCDATE() THEN 1
        WHEN Durum IN (0,1) AND BaslangicTarihi <= GETUTCDATE() AND BitisTarihi > GETUTCDATE() THEN 2
        WHEN Durum IN (1,2) AND BitisTarihi <= GETUTCDATE() THEN CASE WHEN AciklanmaTarihi IS NOT NULL AND AciklanmaTarihi > GETUTCDATE() THEN 3 ELSE 4 END
        WHEN Durum = 3 AND (AciklanmaTarihi IS NULL OR AciklanmaTarihi <= GETUTCDATE()) THEN 4
        ELSE Durum
    END,
    GuncellemeTarihi = GETUTCDATE()
WHERE Aktif = 1", conn))
            {
                cmd.ExecuteNonQuery();
            }

            var kapananlar = new List<int>();
            using (var cmd = new SqlCommand(@"SELECT Id FROM dbo.AcikArtirma WHERE Aktif = 1 AND Durum IN (3,4)", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) kapananlar.Add(r.GetInt32(0));
            }

            foreach (var id in kapananlar)
            {
                EnsureWinners(conn, id);
            }
        }

        public static string BuildUniqueAuctionSlug(SqlConnection conn, string title, int? excludeAuctionId = null, SqlTransaction tran = null)
        {
            var baseSlug = AuctionHelper.BuildSlug(title);
            var slug = baseSlug;
            var suffix = 2;
            while (AuctionSlugExists(conn, slug, excludeAuctionId, tran))
            {
                slug = baseSlug + "-" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            return slug;
        }

        private static bool AuctionSlugExists(SqlConnection conn, string slug, int? excludeAuctionId, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.AcikArtirma WHERE Slug = @slug AND (@id IS NULL OR Id <> @id)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@slug", slug);
                cmd.Parameters.AddWithValue("@id", excludeAuctionId.HasValue ? (object)excludeAuctionId.Value : DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        public static AuctionEditSnapshot GetEditSnapshot(SqlConnection conn, int kursId, SqlTransaction tran = null)
        {
            if (!AcikArtirmaTablolariHazir(conn, tran)) return null;

            using (var cmd = new SqlCommand(@"
SELECT TOP 1 Id, Slug, Durum, BaslangicTarihi, BitisTarihi, AciklanmaTarihi,
       BaslangicTeklifTutari, MinimumArtisTutari, DepozitoTutari, KazananSayisi,
       SonDakikaPenceresiDakika, UzatmaDakika, MaksimumUzatmaSayisi, UygulananUzatmaSayisi,
       SonGecerliTeklifTutari, SonTeklifTarihi,
       (SELECT COUNT(1) FROM dbo.AcikArtirmaTeklif t WHERE t.AcikArtirmaId = a.Id AND t.Durum = 1) AS TeklifSayisi
FROM dbo.AcikArtirma a
WHERE a.KursId = @kursId", conn))
            {
                cmd.Transaction = tran;
                cmd.Parameters.AddWithValue("@kursId", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new AuctionEditSnapshot
                    {
                        AuctionId = r.GetInt32(0),
                        Slug = r.IsDBNull(1) ? null : r.GetString(1),
                        Durum = r.GetByte(2),
                        BaslangicTarihi = r.GetDateTime(3),
                        BitisTarihi = r.GetDateTime(4),
                        AciklanmaTarihi = r.IsDBNull(5) ? (DateTime?)null : r.GetDateTime(5),
                        BaslangicTeklifTutari = r.GetDecimal(6),
                        MinimumArtisTutari = r.GetDecimal(7),
                        DepozitoTutari = r.GetDecimal(8),
                        KazananSayisi = r.GetInt32(9),
                        SonDakikaPenceresiDakika = r.GetInt32(10),
                        UzatmaDakika = r.GetInt32(11),
                        MaksimumUzatmaSayisi = r.GetInt32(12),
                        UygulananUzatmaSayisi = r.GetInt32(13),
                        GuncelTeklifTutari = r.IsDBNull(14) ? (decimal?)null : r.GetDecimal(14),
                        SonTeklifTarihi = r.IsDBNull(15) ? (DateTime?)null : r.GetDateTime(15),
                        TeklifSayisi = r.IsDBNull(16) ? 0 : Convert.ToInt32(r.GetValue(16))
                    };
                }
            }
        }

        public static int? SaveOrUpdateAuction(SqlConnection conn, int kursId, string kursAd, AuctionEditSnapshot snapshot, int? kullaniciId, SqlTransaction tran = null)
        {
            if (!AcikArtirmaTablolariHazir(conn, tran) || snapshot == null) return null;

            if (!snapshot.BaslangicTarihi.HasValue || !snapshot.BitisTarihi.HasValue)
                throw new InvalidOperationException("Acik artirma icin baslangic ve bitis tarihi zorunludur.");

            if (snapshot.BitisTarihi.Value <= snapshot.BaslangicTarihi.Value)
                throw new InvalidOperationException("Acik artirma bitis tarihi, baslangic tarihinden sonra olmalidir.");

            if (snapshot.AciklanmaTarihi.HasValue && snapshot.AciklanmaTarihi.Value < snapshot.BitisTarihi.Value)
                throw new InvalidOperationException("Aciklanma zamani, acik artirma bitis zamanindan once veya esit olamaz.");

            var slug = BuildUniqueAuctionSlug(conn, string.IsNullOrWhiteSpace(snapshot.Slug) ? kursAd : snapshot.Slug, snapshot.AuctionId, tran);
            var durum = snapshot.BaslangicTarihi.Value > DateTime.UtcNow ? AuctionDurumlari.Zamanlandi : AuctionDurumlari.Canli;

            if (snapshot.AuctionId.HasValue)
            {
                using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirma
SET Slug = @slug,
    Durum = CASE WHEN Durum IN (4,5) THEN Durum ELSE @durum END,
    BaslangicTarihi = @baslangic,
    BitisTarihi = @bitis,
    AciklanmaTarihi = @aciklanma,
    BaslangicTeklifTutari = @baslangicTeklif,
    MinimumArtisTutari = @minimumArtis,
    DepozitoTutari = @depozito,
    KazananSayisi = @kazanan,
    SonDakikaPenceresiDakika = @sonDakika,
    UzatmaDakika = @uzatmaDakika,
    MaksimumUzatmaSayisi = @maxUzatma,
    Aktif = 1,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @id", conn, tran))
                {
                    cmd.Parameters.AddWithValue("@slug", slug);
                    cmd.Parameters.AddWithValue("@durum", durum);
                    cmd.Parameters.AddWithValue("@baslangic", snapshot.BaslangicTarihi.Value);
                    cmd.Parameters.AddWithValue("@bitis", snapshot.BitisTarihi.Value);
                    cmd.Parameters.AddWithValue("@aciklanma", snapshot.AciklanmaTarihi.HasValue ? (object)snapshot.AciklanmaTarihi.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@baslangicTeklif", snapshot.BaslangicTeklifTutari);
                    cmd.Parameters.AddWithValue("@minimumArtis", snapshot.MinimumArtisTutari);
                    cmd.Parameters.AddWithValue("@depozito", snapshot.DepozitoTutari);
                    cmd.Parameters.AddWithValue("@kazanan", snapshot.KazananSayisi);
                    cmd.Parameters.AddWithValue("@sonDakika", snapshot.SonDakikaPenceresiDakika);
                    cmd.Parameters.AddWithValue("@uzatmaDakika", snapshot.UzatmaDakika);
                    cmd.Parameters.AddWithValue("@maxUzatma", snapshot.MaksimumUzatmaSayisi);
                    cmd.Parameters.AddWithValue("@id", snapshot.AuctionId.Value);
                    cmd.ExecuteNonQuery();
                }

                InsertLog(conn, snapshot.AuctionId.Value, kullaniciId, "duzenlendi", "Acik artirma kaydi guncellendi.", tran);
                return snapshot.AuctionId.Value;
            }

            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.AcikArtirma
(KursId, Slug, Durum, BaslangicTarihi, BitisTarihi, AciklanmaTarihi, BaslangicTeklifTutari, MinimumArtisTutari, DepozitoTutari, KazananSayisi, SonDakikaPenceresiDakika, UzatmaDakika, MaksimumUzatmaSayisi, Aktif, OlusturmaTarihi)
VALUES
(@kursId, @slug, @durum, @baslangic, @bitis, @aciklanma, @baslangicTeklif, @minimumArtis, @depozito, @kazanan, @sonDakika, @uzatmaDakika, @maxUzatma, 1, GETUTCDATE());
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kursId", kursId);
                cmd.Parameters.AddWithValue("@slug", slug);
                cmd.Parameters.AddWithValue("@durum", durum);
                cmd.Parameters.AddWithValue("@baslangic", snapshot.BaslangicTarihi.Value);
                cmd.Parameters.AddWithValue("@bitis", snapshot.BitisTarihi.Value);
                cmd.Parameters.AddWithValue("@aciklanma", snapshot.AciklanmaTarihi.HasValue ? (object)snapshot.AciklanmaTarihi.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@baslangicTeklif", snapshot.BaslangicTeklifTutari);
                cmd.Parameters.AddWithValue("@minimumArtis", snapshot.MinimumArtisTutari);
                cmd.Parameters.AddWithValue("@depozito", snapshot.DepozitoTutari);
                cmd.Parameters.AddWithValue("@kazanan", snapshot.KazananSayisi);
                cmd.Parameters.AddWithValue("@sonDakika", snapshot.SonDakikaPenceresiDakika);
                cmd.Parameters.AddWithValue("@uzatmaDakika", snapshot.UzatmaDakika);
                cmd.Parameters.AddWithValue("@maxUzatma", snapshot.MaksimumUzatmaSayisi);
                var id = (int)cmd.ExecuteScalar();
                InsertLog(conn, id, kullaniciId, "olusturuldu", "Acik artirma kaydi olusturuldu.", tran);
                return id;
            }
        }

        public static void DisableAuctionForCourse(SqlConnection conn, int kursId, int? kullaniciId, SqlTransaction tran = null)
        {
            if (!AcikArtirmaTablolariHazir(conn, tran)) return;
            int? auctionId = null;
            using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.AcikArtirma WHERE KursId = @kursId", conn, tran))
            {
                cmd.Parameters.AddWithValue("@kursId", kursId);
                var o = cmd.ExecuteScalar();
                if (o != null && !(o is DBNull)) auctionId = Convert.ToInt32(o);
            }

            if (!auctionId.HasValue) return;

            using (var cmd = new SqlCommand("UPDATE dbo.AcikArtirma SET Aktif = 0, Durum = 5, GuncellemeTarihi = GETUTCDATE() WHERE Id = @id", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", auctionId.Value);
                cmd.ExecuteNonQuery();
            }

            InsertLog(conn, auctionId.Value, kullaniciId, "devre_disi", "Acik artirma kaydi devre disi birakildi.", tran);
        }

        private sealed class AuctionBidCompetitionStats
        {
            public int TeklifVerenSayisi { get; set; }
            public decimal? GuncelTeklifTutari { get; set; }
            public decimal? KazananEsikTeklifTutari { get; set; }
        }

        private sealed class AuctionRankedBidRow
        {
            public int TeklifId { get; set; }
            public int KullaniciId { get; set; }
            public decimal Tutar { get; set; }
            public DateTime Tarih { get; set; }
        }

        private static AuctionBidCompetitionStats GetBidCompetitionStats(SqlConnection conn, int auctionId, int winnerCount, SqlTransaction tran = null)
        {
            var stats = new AuctionBidCompetitionStats();
            if (winnerCount <= 0)
                return stats;

            using (var cmd = new SqlCommand(@"
;WITH UserBest AS (
    SELECT
        t.KullaniciId,
        MAX(t.Tutar) AS EnYuksekTeklif,
        MIN(t.OlusturmaTarihi) AS IlkTeklifTarihi
    FROM dbo.AcikArtirmaTeklif t
    INNER JOIN dbo.AcikArtirmaKatilim p
        ON p.AcikArtirmaId = t.AcikArtirmaId
       AND p.KullaniciId = t.KullaniciId
       AND p.Durum IN (1,2,3)
       AND p.DepozitoOdendiMi = 1
    WHERE t.AcikArtirmaId = @id
      AND t.Durum = 1
    GROUP BY t.KullaniciId
)
SELECT
    (SELECT COUNT(1) FROM UserBest),
    (SELECT MAX(EnYuksekTeklif) FROM UserBest),
    (SELECT MIN(EnYuksekTeklif)
     FROM (
        SELECT TOP (@winnerCount) EnYuksekTeklif, IlkTeklifTarihi, KullaniciId
        FROM UserBest
        ORDER BY EnYuksekTeklif DESC, IlkTeklifTarihi ASC, KullaniciId ASC
     ) ranked)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                cmd.Parameters.AddWithValue("@winnerCount", Math.Max(1, winnerCount));
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        stats.TeklifVerenSayisi = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
                        stats.GuncelTeklifTutari = r.IsDBNull(1) ? (decimal?)null : r.GetDecimal(1);
                        stats.KazananEsikTeklifTutari = r.IsDBNull(2) ? (decimal?)null : r.GetDecimal(2);
                    }
                }
            }
            return stats;
        }

        private static decimal? GetUserMaxBid(SqlConnection conn, int auctionId, int kullaniciId, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(@"
SELECT MAX(t.Tutar)
FROM dbo.AcikArtirmaTeklif t
WHERE t.AcikArtirmaId = @id
  AND t.KullaniciId = @uid
  AND t.Durum = 1", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                cmd.Parameters.AddWithValue("@uid", kullaniciId);
                var value = cmd.ExecuteScalar();
                return value == null || value is DBNull ? (decimal?)null : Convert.ToDecimal(value);
            }
        }

        private static List<AuctionRankedBidRow> GetRankedBidRows(SqlConnection conn, int auctionId, int take, SqlTransaction tran = null)
        {
            var rows = new List<AuctionRankedBidRow>();
            if (take <= 0) return rows;

            using (var cmd = new SqlCommand(@"
;WITH UserBest AS (
    SELECT
        t.KullaniciId,
        MAX(t.Tutar) AS EnYuksekTeklif,
        MIN(t.OlusturmaTarihi) AS IlkTeklifTarihi
    FROM dbo.AcikArtirmaTeklif t
    INNER JOIN dbo.AcikArtirmaKatilim p
        ON p.AcikArtirmaId = t.AcikArtirmaId
       AND p.KullaniciId = t.KullaniciId
       AND p.Durum IN (1,2,3)
       AND p.DepozitoOdendiMi = 1
    WHERE t.AcikArtirmaId = @id
      AND t.Durum = 1
    GROUP BY t.KullaniciId
),
Ranked AS (
    SELECT
        ub.KullaniciId,
        ub.EnYuksekTeklif,
        ub.IlkTeklifTarihi,
        ROW_NUMBER() OVER (ORDER BY ub.EnYuksekTeklif DESC, ub.IlkTeklifTarihi ASC, ub.KullaniciId ASC) AS SiraNo
    FROM UserBest ub
)
SELECT TOP (@take)
    ISNULL(rep.Id, 0),
    r.KullaniciId,
    r.EnYuksekTeklif,
    r.IlkTeklifTarihi
FROM Ranked r
OUTER APPLY (
    SELECT TOP 1 t.Id
    FROM dbo.AcikArtirmaTeklif t
    WHERE t.AcikArtirmaId = @id
      AND t.Durum = 1
      AND t.KullaniciId = r.KullaniciId
      AND t.Tutar = r.EnYuksekTeklif
    ORDER BY t.OlusturmaTarihi ASC, t.Id ASC
) rep
ORDER BY r.SiraNo ASC", conn, tran))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                cmd.Parameters.AddWithValue("@take", Math.Max(1, take));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        rows.Add(new AuctionRankedBidRow
                        {
                            TeklifId = r.GetInt32(0),
                            KullaniciId = r.GetInt32(1),
                            Tutar = r.GetDecimal(2),
                            Tarih = r.GetDateTime(3)
                        });
                    }
                }
            }
            return rows;
        }

        private static void ApplyBidCompetitionStats(SqlConnection conn, AuctionCardViewModel card, SqlTransaction tran = null)
        {
            if (card == null) return;
            var eff = GetEffectiveAuctionWinnerSlots(conn, card.KursId, card.YapilandirilanKazananSayisi > 0 ? card.YapilandirilanKazananSayisi : card.KazananSayisi, tran);
            card.KazananSayisi = eff;
            var stats = GetBidCompetitionStats(conn, card.AuctionId, eff, tran);
            card.GuncelTeklifTutari = stats.GuncelTeklifTutari;
            card.KazananEsikTeklifTutari = stats.KazananEsikTeklifTutari;
            card.TeklifVerenSayisi = stats.TeklifVerenSayisi;
            card.SonrakiMinimumTeklif = AuctionHelper.ComputeNextMinimum(
                card.BaslangicTeklifTutari,
                card.MinimumArtisTutari,
                card.KazananSayisi,
                stats.TeklifVerenSayisi,
                stats.KazananEsikTeklifTutari);
        }

        public static List<AuctionCardViewModel> GetHomepageAuctions(SqlConnection conn, int take, bool requireMarketplaceCheckout = true)
        {
            SyncStatuses(conn);
            var list = new List<AuctionCardViewModel>();
            using (var cmd = new SqlCommand(BuildCardSql(conn, @"
WHERE a.Aktif = 1 AND a.Durum IN (1,2,3)
ORDER BY CASE WHEN a.Durum = 2 THEN 0 WHEN a.Durum = 1 THEN 1 ELSE 2 END, a.BitisTarihi ASC", requireMarketplaceCheckout), conn))
            {
                cmd.Parameters.AddWithValue("@take", take);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) list.Add(MapCard(r));
                }
            }
            foreach (var item in list) ApplyBidCompetitionStats(conn, item);
            return list;
        }

        public static AuctionCardViewModel GetAuctionCardByCourseId(SqlConnection conn, int kursId)
        {
            SyncStatuses(conn);
            AuctionCardViewModel card;
            using (var cmd = new SqlCommand(BuildCardSql(conn, "WHERE a.KursId = @kursId", requireMarketplaceCheckout: true), conn))
            {
                cmd.Parameters.AddWithValue("@take", 1);
                cmd.Parameters.AddWithValue("@kursId", kursId);
                using (var r = cmd.ExecuteReader())
                {
                    card = r.Read() ? MapCard(r) : null;
                }
            }
            ApplyBidCompetitionStats(conn, card);
            return card;
        }

        public static AuctionDetailViewModel GetAuctionDetail(SqlConnection conn, int auctionId, int? kullaniciId, int? userRol, bool requireMarketplaceCheckout = true)
        {
            SyncStatuses(conn);
            var model = new AuctionDetailViewModel();
            model.Auction = GetAuctionCard(conn, auctionId, requireMarketplaceCheckout);
            if (model.Auction == null) return null;
            model.State = GetAuctionState(conn, auctionId, kullaniciId, requireMarketplaceCheckout);
            model.LiderlikTablosu = model.State.SonTeklifler.ToList();
            model.Kazananlar = model.State.Kazananlar.ToList();
            model.IsAuthenticatedStudent = kullaniciId.HasValue && userRol == 0;
            var marketplaceCheckoutIzni = MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, model.Auction.KursId);
            model.CanBid = model.IsAuthenticatedStudent && model.Auction.Durum == AuctionDurumlari.Canli && marketplaceCheckoutIzni;

            using (var cmd = new SqlCommand(@"
SELECT k.Aciklama, ku.LogoUrl,
       CASE WHEN k.Online = 1 THEN CAST(N'Online' AS NVARCHAR(200))
            ELSE LTRIM(RTRIM(ISNULL(k.KonumIlce + N', ', N'') + ISNULL(k.KonumSehir, N''))) END AS KonumOzet
FROM dbo.AcikArtirma a
INNER JOIN dbo.Kurs k ON k.Id = a.KursId
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
WHERE a.Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        model.Aciklama = r.IsDBNull(0) ? null : r.GetString(0);
                        model.KurumLogoUrl = r.IsDBNull(1) ? null : r.GetString(1);
                        model.KonumOzet = r.IsDBNull(2) ? null : r.GetString(2);
                    }
                }
            }

            if (model.IsAuthenticatedStudent)
            {
                using (var cmd = new SqlCommand(@"
SELECT TOP 1 Durum, IadeDurumu,
       (SELECT MAX(Tutar) FROM dbo.AcikArtirmaTeklif t WHERE t.AcikArtirmaId = p.AcikArtirmaId AND t.KullaniciId = p.KullaniciId AND t.Durum = 1)
FROM dbo.AcikArtirmaKatilim p
WHERE p.AcikArtirmaId = @id AND p.KullaniciId = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@id", auctionId);
                    cmd.Parameters.AddWithValue("@uid", kullaniciId.Value);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            model.IsParticipant = true;
                            model.KatilimDurumu = r.GetByte(0);
                            model.IadeDurumu = r.GetByte(1);
                            model.BenimEnYuksekTeklifim = r.IsDBNull(2) ? (decimal?)null : r.GetDecimal(2);
                            model.CanBid = model.CanBid && model.KatilimDurumu == AuctionKatilimDurumlari.Aktif;
                        }
                    }
                }
            }

            model.HemenAlFiyat = GetIlanHemenAlFiyat(conn, model.Auction.KursId);
            TryReadKursKontenjanVeKayit(conn, model.Auction.KursId, null, out var kjBuy, out var kKayit);
            if (kjBuy.HasValue && kjBuy.Value > 0)
                model.KalanKontenjanYeri = Math.Max(0, kjBuy.Value - kKayit);
            else
                model.KalanKontenjanYeri = null;

            model.KursaKayitliMi = false;
            if (model.IsAuthenticatedStudent && kullaniciId.HasValue)
            {
                using (var cmd = new SqlCommand("SELECT 1 FROM dbo.OgrenciKurs WHERE KursId=@k AND KullaniciId=@u", conn))
                {
                    cmd.Parameters.AddWithValue("@k", model.Auction.KursId);
                    cmd.Parameters.AddWithValue("@u", kullaniciId.Value);
                    model.KursaKayitliMi = cmd.ExecuteScalar() != null;
                }
            }

            model.SonuclarAciklandi = model.Auction.Durum == AuctionDurumlari.Sonuclandi;
            return model;
        }

        public static AuctionStateViewModel GetAuctionState(SqlConnection conn, int auctionId, int? currentUserId, bool requireMarketplaceCheckout = true)
        {
            SyncStatuses(conn);
            var card = GetAuctionCard(conn, auctionId, requireMarketplaceCheckout);
            if (card == null) return null;

            var state = new AuctionStateViewModel
            {
                AuctionId = auctionId,
                Durum = card.Durum,
                DurumText = card.DurumText,
                SunucuZamaniUtc = DateTime.UtcNow,
                BaslangicTarihi = card.BaslangicTarihi,
                BitisTarihi = card.BitisTarihi,
                AciklanmaTarihi = card.AciklanmaTarihi,
                BaslangicTeklifTutari = card.BaslangicTeklifTutari,
                MinimumArtisTutari = card.MinimumArtisTutari,
                GuncelTeklifTutari = card.GuncelTeklifTutari,
                SonrakiMinimumTeklif = card.SonrakiMinimumTeklif,
                KazananEsikTeklifTutari = card.KazananEsikTeklifTutari,
                TeklifSayisi = card.TeklifSayisi,
                KatilimciSayisi = card.KatilimciSayisi,
                TeklifVerenSayisi = card.TeklifVerenSayisi,
                KazananSayisi = card.KazananSayisi,
                UygulananUzatmaSayisi = card.UygulananUzatmaSayisi,
                MaksimumUzatmaSayisi = card.MaksimumUzatmaSayisi
            };

            var rankedRows = GetRankedBidRows(conn, auctionId, 12);
            foreach (var bid in rankedRows.Select((row, index) => new { Row = row, Index = index }))
            {
                string fullName = "Katilimci";
                using (var cmd = new SqlCommand("SELECT LTRIM(RTRIM(ISNULL(Ad, N'') + N' ' + ISNULL(Soyad, N''))) FROM dbo.Kullanici WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", bid.Row.KullaniciId);
                    var value = cmd.ExecuteScalar();
                    if (value != null && !(value is DBNull)) fullName = Convert.ToString(value);
                }

                state.SonTeklifler.Add(new AuctionBidRowViewModel
                {
                    KullaniciId = bid.Row.KullaniciId,
                    KullaniciAdSoyad = currentUserId.HasValue && currentUserId.Value == bid.Row.KullaniciId
                        ? "Siz"
                        : AuctionHelper.MaskName(fullName),
                    Tutar = bid.Row.Tutar,
                    Tarih = bid.Row.Tarih,
                    BanaAit = currentUserId.HasValue && currentUserId.Value == bid.Row.KullaniciId,
                    LiderMi = bid.Index < state.KazananSayisi
                });
            }

            using (var cmd = new SqlCommand(@"
SELECT w.KullaniciId, LTRIM(RTRIM(ISNULL(u.Ad, N'') + N' ' + ISNULL(u.Soyad, N''))), w.KazananTutar, w.SiraNo, w.Durum, w.DepozitoMahsupEdildi, w.EkOdemeTutari
FROM dbo.AcikArtirmaKazanan w
INNER JOIN dbo.Kullanici u ON u.Id = w.KullaniciId
WHERE w.AcikArtirmaId = @id
ORDER BY w.SiraNo ASC", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var uid = r.GetInt32(0);
                        state.Kazananlar.Add(new AuctionWinnerRowViewModel
                        {
                            KullaniciId = uid,
                            KullaniciAdSoyad = currentUserId.HasValue && currentUserId.Value == uid
                                ? "Siz"
                                : AuctionHelper.MaskName(r.IsDBNull(1) ? "Katilimci" : r.GetString(1)),
                            TeklifTutari = r.GetDecimal(2),
                            SiraNo = r.GetInt32(3),
                            Durum = r.GetByte(4),
                            DepozitoMahsupEdildi = !r.IsDBNull(5) && r.GetBoolean(5),
                            EkOdemeTutari = r.GetDecimal(6)
                        });
                    }
                }
            }

            return state;
        }

        public static List<AuctionInstitutionListItemViewModel> GetInstitutionAuctions(SqlConnection conn, int kurumId)
        {
            SyncStatuses(conn);
            var list = new List<AuctionInstitutionListItemViewModel>();
            using (var cmd = new SqlCommand(BuildCardSql(conn, @"
WHERE k.KurumId = @kurumId
ORDER BY CASE WHEN a.Durum = 2 THEN 0 WHEN a.Durum = 1 THEN 1 ELSE 2 END, a.OlusturmaTarihi DESC", requireMarketplaceCheckout: false), conn))
            {
                cmd.Parameters.AddWithValue("@take", 300);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new AuctionInstitutionListItemViewModel
                        {
                            Auction = MapCard(r),
                            AktifKatilimciSayisi = r.IsDBNull(18) ? 0 : Convert.ToInt32(r.GetValue(18)),
                            BekleyenIadeSayisi = r.IsDBNull(19) ? 0 : Convert.ToInt32(r.GetValue(19)),
                            EnYuksekTeklif = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13)
                        });
                    }
                }
            }
            return list;
        }

        public static AuctionInstitutionDetailViewModel GetInstitutionAuctionDetail(SqlConnection conn, int auctionId, int kurumId)
        {
            var card = GetAuctionCard(conn, auctionId, requireMarketplaceCheckout: false);
            if (card == null || card.KurumSlug == null) { }

            using (var cmd = new SqlCommand(@"SELECT COUNT(1) FROM dbo.AcikArtirma a INNER JOIN dbo.Kurs k ON k.Id = a.KursId WHERE a.Id = @id AND k.KurumId = @kurumId", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                cmd.Parameters.AddWithValue("@kurumId", kurumId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return null;
            }

            var state = GetAuctionState(conn, auctionId, null, requireMarketplaceCheckout: false);
            return new AuctionInstitutionDetailViewModel
            {
                Auction = card,
                State = state,
                SonTeklifler = state?.SonTeklifler?.ToList() ?? new List<AuctionBidRowViewModel>(),
                Kazananlar = state?.Kazananlar?.ToList() ?? new List<AuctionWinnerRowViewModel>()
            };
        }

        public static List<AuctionStudentListItemViewModel> GetStudentAuctions(SqlConnection conn, int kullaniciId)
        {
            SyncStatuses(conn);
            var list = new List<AuctionStudentListItemViewModel>();
            using (var cmd = new SqlCommand(@"
SELECT a.Id
FROM dbo.AcikArtirmaKatilim p
INNER JOIN dbo.AcikArtirma a ON a.Id = p.AcikArtirmaId
WHERE p.KullaniciId = @uid
ORDER BY p.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@uid", kullaniciId);
                var ids = new List<int>();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) ids.Add(r.GetInt32(0));
                }

                foreach (var id in ids.Distinct())
                {
                    var detail = GetAuctionDetail(conn, id, kullaniciId, 0, requireMarketplaceCheckout: false);
                    if (detail == null) continue;
                    list.Add(new AuctionStudentListItemViewModel
                    {
                        Auction = detail.Auction,
                        KatilimDurumu = detail.KatilimDurumu ?? AuctionKatilimDurumlari.OdemeBekliyor,
                        IadeDurumu = detail.IadeDurumu ?? AuctionIadeDurumlari.Yok,
                        DepozitoOdendiMi = detail.IsParticipant,
                        BenimEnYuksekTeklifim = detail.BenimEnYuksekTeklifim
                    });
                }
            }
            return list;
        }

        public static List<AuctionAdminListItemViewModel> GetAdminAuctions(SqlConnection conn)
        {
            SyncStatuses(conn);
            return GetHomepageAuctions(conn, 400, requireMarketplaceCheckout: false)
                .Select(x => new AuctionAdminListItemViewModel
                {
                    Auction = x,
                    BekleyenIadeSayisi = CountPendingRefunds(conn, x.AuctionId),
                    KazananSayisi = x.KazananSayisi,
                    KatilimciSayisi = x.KatilimciSayisi
                })
                .ToList();
        }

        public static AuctionAdminDetailViewModel GetAdminAuctionDetail(SqlConnection conn, int auctionId)
        {
            var detail = GetAuctionDetail(conn, auctionId, null, null, requireMarketplaceCheckout: false);
            if (detail == null) return null;

            var model = new AuctionAdminDetailViewModel
            {
                Auction = detail.Auction,
                State = detail.State,
                Kazananlar = detail.Kazananlar
            };

            using (var cmd = new SqlCommand(@"
SELECT p.KullaniciId, p.Durum, p.IadeDurumu, p.DepozitoOdendiMi, p.DepozitoOdemeTarihi
FROM dbo.AcikArtirmaKatilim p
WHERE p.AcikArtirmaId = @id
ORDER BY p.OlusturmaTarihi DESC", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        model.Katilimcilar.Add(new AuctionStudentListItemViewModel
                        {
                            Auction = detail.Auction,
                            KatilimDurumu = r.GetByte(1),
                            IadeDurumu = r.GetByte(2),
                            DepozitoOdendiMi = r.GetBoolean(3),
                            DepozitoOdemeTarihi = r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4)
                        });
                    }
                }
            }

            return model;
        }

        public static int CreateOrUpdateDepositOrder(SqlConnection conn, int kullaniciId, int auctionId)
        {
            var detail = GetAuctionDetail(conn, auctionId, kullaniciId, 0, requireMarketplaceCheckout: false);
            if (detail == null) throw new InvalidOperationException("Acik artirma bulunamadi.");
            if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, detail.Auction.KursId, null))
                throw new InvalidOperationException("Bu acik artirma icin site icinden katilim kapali.");
            if (detail.IsParticipant && detail.KatilimDurumu == AuctionKatilimDurumlari.Aktif)
                throw new InvalidOperationException("Bu acik artirmaya zaten katildiniz.");

            TryReadKursKontenjanVeKayit(conn, detail.Auction.KursId, null, out var kontenjanDep, out var kayitDep);
            if (kontenjanDep.HasValue && kontenjanDep.Value > 0 && kayitDep >= kontenjanDep.Value)
                throw new InvalidOperationException("Kurs kontenjani doldu; acik artirmaya yeni katilim yapilamaz.");

            using (var tran = conn.BeginTransaction())
            {
                try
                {
                    var siparisId = 0;
                    using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Siparis (KullaniciId, ToplamTutar, Durum, OdemeTarihi, OdemeYontemi, SiparisTuru, ReferansTipi, ReferansId)
VALUES (@uid, @tutar, 1, GETUTCDATE(), N'Kart', 1, N'acikArtirmaDepozito', @aid);
SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@tutar", detail.Auction.DepozitoTutari);
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        siparisId = (int)cmd.ExecuteScalar();
                    }

                    using (var cmd = new SqlCommand(@"
INSERT INTO dbo.SiparisKalem (SiparisId, KursId, Adet, Fiyat, KalemTipi, Aciklama)
VALUES (@siparisId, @kursId, 1, @fiyat, 1, @aciklama)", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@siparisId", siparisId);
                        cmd.Parameters.AddWithValue("@kursId", detail.Auction.KursId);
                        cmd.Parameters.AddWithValue("@fiyat", detail.Auction.DepozitoTutari);
                        cmd.Parameters.AddWithValue("@aciklama", "Acik artirma depozitosu");
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new SqlCommand(@"
MERGE dbo.AcikArtirmaKatilim AS target
USING (SELECT @aid AS AcikArtirmaId, @uid AS KullaniciId) AS source
ON target.AcikArtirmaId = source.AcikArtirmaId AND target.KullaniciId = source.KullaniciId
WHEN MATCHED THEN
    UPDATE SET SiparisId = @siparisId, Durum = 1, DepozitoOdendiMi = 1, DepozitoOdemeTarihi = GETUTCDATE(), GuncellemeTarihi = GETUTCDATE()
WHEN NOT MATCHED THEN
    INSERT (AcikArtirmaId, KullaniciId, SiparisId, Durum, DepozitoOdendiMi, DepozitoOdemeTarihi, IadeDurumu)
    VALUES (@aid, @uid, @siparisId, 1, 1, GETUTCDATE(), 0);", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@siparisId", siparisId);
                        cmd.ExecuteNonQuery();
                    }

                    InsertLog(conn, auctionId, kullaniciId, "katilim", "Depozito odemesi ile katilim aktif edildi.", tran);
                    tran.Commit();
                    return siparisId;
                }
                catch
                {
                    tran.Rollback();
                    throw;
                }
            }
        }

        public static bool TryPlaceBid(SqlConnection conn, int auctionId, int kullaniciId, decimal teklifTutar, out string mesaj, out AuctionStateViewModel state)
        {
            mesaj = null;
            state = null;
            SyncStatuses(conn);

            using (var tran = conn.BeginTransaction(IsolationLevel.Serializable))
            {
                try
                {
                    byte durum;
                    decimal opening;
                    decimal minIncrement;
                    int yapilandirilanKazanan;
                    int sonDakika;
                    int uzatmaDakika;
                    int maxUzatma;
                    int usedUzatma;
                    DateTime bitis;
                    int kursId;

                    using (var cmd = new SqlCommand(@"
SELECT Durum, BaslangicTeklifTutari, MinimumArtisTutari, SonGecerliTeklifTutari, KazananSayisi, SonDakikaPenceresiDakika, UzatmaDakika, MaksimumUzatmaSayisi, UygulananUzatmaSayisi, BitisTarihi, KursId
FROM dbo.AcikArtirma WITH (UPDLOCK, HOLDLOCK)
WHERE Id = @id", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@id", auctionId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read())
                            {
                                mesaj = "Acik artirma bulunamadi.";
                                return false;
                            }

                            durum = r.GetByte(0);
                            opening = r.GetDecimal(1);
                            minIncrement = r.GetDecimal(2);
                            yapilandirilanKazanan = r.GetInt32(4);
                            sonDakika = r.GetInt32(5);
                            uzatmaDakika = r.GetInt32(6);
                            maxUzatma = r.GetInt32(7);
                            usedUzatma = r.GetInt32(8);
                            bitis = r.GetDateTime(9);
                            kursId = r.GetInt32(10);
                        }
                    }

                    if (!MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzni(conn, kursId, tran))
                    {
                        mesaj = "Bu acik artirma icin site uzerinden teklif ve katilim kapali.";
                        return false;
                    }

                    if (durum != AuctionDurumlari.Canli)
                    {
                        mesaj = "Teklif vermek icin acik artirmanin canli olmasi gerekir.";
                        return false;
                    }

                    using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.AcikArtirmaKatilim WHERE AcikArtirmaId = @aid AND KullaniciId = @uid AND Durum = 1 AND DepozitoOdendiMi = 1", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
                        {
                            mesaj = "Teklif vermeden once depozito odemesi ile katilim aktif edilmeli.";
                            return false;
                        }
                    }

                    var kazananSayisi = GetEffectiveAuctionWinnerSlots(conn, kursId, yapilandirilanKazanan, tran);
                    if (kazananSayisi <= 0)
                    {
                        mesaj = "Kontenjan doldu; bu acik artirmaya teklif verilemez.";
                        return false;
                    }

                    var stats = GetBidCompetitionStats(conn, auctionId, kazananSayisi, tran);
                    var mevcutKullaniciTeklifi = GetUserMaxBid(conn, auctionId, kullaniciId, tran);
                    if (mevcutKullaniciTeklifi.HasValue && teklifTutar <= mevcutKullaniciTeklifi.Value)
                    {
                        mesaj = "Yeni teklifiniz mevcut en yuksek teklifinizden buyuk olmali.";
                        return false;
                    }

                    var minimumAllowed = AuctionHelper.ComputeNextMinimum(
                        opening,
                        minIncrement,
                        kazananSayisi,
                        stats.TeklifVerenSayisi,
                        stats.KazananEsikTeklifTutari);
                    if (teklifTutar < minimumAllowed)
                    {
                        mesaj = "Teklif tutari en az " + minimumAllowed.ToString("0.##", CultureInfo.InvariantCulture) + " olmali.";
                        return false;
                    }

                    int? katilimId = null;
                    using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.AcikArtirmaKatilim WHERE AcikArtirmaId = @aid AND KullaniciId = @uid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        var val = cmd.ExecuteScalar();
                        if (val != null && !(val is DBNull)) katilimId = Convert.ToInt32(val);
                    }

                    using (var cmd = new SqlCommand(@"
INSERT INTO dbo.AcikArtirmaTeklif (AcikArtirmaId, KullaniciId, KatilimId, Tutar, Durum, Aciklama)
VALUES (@aid, @uid, @katilimId, @tutar, 1, N'Gecerli teklif')", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@katilimId", katilimId.HasValue ? (object)katilimId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@tutar", teklifTutar);
                        cmd.ExecuteNonQuery();
                    }

                    var now = DateTime.UtcNow;
                    var newBitis = bitis;
                    var newUsed = usedUzatma;
                    if (bitis <= now.AddMinutes(sonDakika) && usedUzatma < maxUzatma)
                    {
                        newBitis = bitis.AddMinutes(uzatmaDakika);
                        newUsed++;
                    }

                    using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirma
SET SonGecerliTeklifTutari = @tutar,
    SonTeklifTarihi = GETUTCDATE(),
    SonTeklifKullaniciId = @uid,
    BitisTarihi = @bitis,
    UygulananUzatmaSayisi = @used,
    GuncellemeTarihi = GETUTCDATE()
WHERE Id = @aid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@tutar", teklifTutar);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@bitis", newBitis);
                        cmd.Parameters.AddWithValue("@used", newUsed);
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.ExecuteNonQuery();
                    }

                    InsertLog(conn, auctionId, kullaniciId, "teklif", "Yeni teklif: " + teklifTutar.ToString("0.##", CultureInfo.InvariantCulture), tran);
                    tran.Commit();
                }
                catch (Exception ex)
                {
                    tran.Rollback();
                    mesaj = ex.Message;
                    return false;
                }
            }

            EnsureWinners(conn, auctionId);
            state = GetAuctionState(conn, auctionId, kullaniciId);
            mesaj = "Teklif kaydedildi.";
            return true;
        }

        public static bool MarkRefundProcessed(SqlConnection conn, int auctionId, int kullaniciId, string note)
        {
            using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirmaKatilim
SET IadeDurumu = 2, IadeIslemTarihi = GETUTCDATE(), IadeNotu = @note, GuncellemeTarihi = GETUTCDATE()
WHERE AcikArtirmaId = @aid AND KullaniciId = @uid AND IadeDurumu = 1", conn))
            {
                cmd.Parameters.AddWithValue("@aid", auctionId);
                cmd.Parameters.AddWithValue("@uid", kullaniciId);
                cmd.Parameters.AddWithValue("@note", string.IsNullOrWhiteSpace(note) ? (object)DBNull.Value : note.Trim());
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        public static bool MarkWinnerSettled(SqlConnection conn, int auctionId, int kullaniciId, bool mahsup, string note)
        {
            using (var tran = conn.BeginTransaction())
            {
                try
                {
                    using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirmaKazanan
SET Durum = 1, DepozitoMahsupEdildi = @mahsup, Notlar = @note, KesinlesmeTarihi = GETUTCDATE(), GuncellemeTarihi = GETUTCDATE()
WHERE AcikArtirmaId = @aid AND KullaniciId = @uid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@mahsup", mahsup);
                        cmd.Parameters.AddWithValue("@note", string.IsNullOrWhiteSpace(note) ? (object)DBNull.Value : note.Trim());
                        if (cmd.ExecuteNonQuery() == 0)
                        {
                            tran.Rollback();
                            return false;
                        }
                    }

                    using (var cmd = new SqlCommand(@"
UPDATE dbo.AcikArtirmaKatilim
SET Durum = 2, IadeDurumu = CASE WHEN @mahsup = 1 THEN 3 ELSE IadeDurumu END, GuncellemeTarihi = GETUTCDATE()
WHERE AcikArtirmaId = @aid AND KullaniciId = @uid", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@aid", auctionId);
                        cmd.Parameters.AddWithValue("@uid", kullaniciId);
                        cmd.Parameters.AddWithValue("@mahsup", mahsup);
                        cmd.ExecuteNonQuery();
                    }

                    tran.Commit();
                    return true;
                }
                catch
                {
                    tran.Rollback();
                    throw;
                }
            }
        }

        public static int CountPendingRefunds(SqlConnection conn, int auctionId)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.AcikArtirmaKatilim WHERE AcikArtirmaId = @id AND IadeDurumu = 1", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static void EnsureWinners(SqlConnection conn, int auctionId)
        {
            if (!AcikArtirmaTablolariHazir(conn)) return;

            byte durum;
            int configuredWinners;
            decimal deposit;
            int kursId;
            using (var cmd = new SqlCommand("SELECT Durum, KazananSayisi, DepozitoTutari, KursId FROM dbo.AcikArtirma WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", auctionId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    durum = r.GetByte(0);
                    configuredWinners = r.GetInt32(1);
                    deposit = r.GetDecimal(2);
                    kursId = r.GetInt32(3);
                }
            }

            if (durum != AuctionDurumlari.Sonuclandi && durum != AuctionDurumlari.AciklanmaBekliyor) return;

            var winnerCount = GetEffectiveAuctionWinnerSlots(conn, kursId, configuredWinners, null);

            var teklifIds = GetRankedBidRows(conn, auctionId, winnerCount)
                .Select(x => Tuple.Create(x.TeklifId, x.KullaniciId, x.Tutar))
                .ToList();

            using (var tran = conn.BeginTransaction())
            {
                try
                {
                    using (var cmd = new SqlCommand("DELETE FROM dbo.AcikArtirmaKazanan WHERE AcikArtirmaId = @id", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@id", auctionId);
                        cmd.ExecuteNonQuery();
                    }

                    var winners = teklifIds.Select((x, index) => new { TeklifId = x.Item1, KullaniciId = x.Item2, Tutar = x.Item3, Sira = index + 1 }).ToList();
                    foreach (var w in winners)
                    {
                        int? katilimId = null;
                        using (var cmd = new SqlCommand("SELECT TOP 1 Id FROM dbo.AcikArtirmaKatilim WHERE AcikArtirmaId = @aid AND KullaniciId = @uid", conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@aid", auctionId);
                            cmd.Parameters.AddWithValue("@uid", w.KullaniciId);
                            var val = cmd.ExecuteScalar();
                            if (val != null && !(val is DBNull)) katilimId = Convert.ToInt32(val);
                        }

                        using (var cmd = new SqlCommand(@"
INSERT INTO dbo.AcikArtirmaKazanan (AcikArtirmaId, KullaniciId, KatilimId, TeklifId, SiraNo, KazananTutar, Durum, DepozitoMahsupEdildi, EkOdemeTutari)
VALUES (@aid, @uid, @katilimId, @teklifId, @sira, @tutar, 0, 0, CASE WHEN @tutar > @depozito THEN @tutar - @depozito ELSE 0 END)", conn, tran))
                        {
                            cmd.Parameters.AddWithValue("@aid", auctionId);
                            cmd.Parameters.AddWithValue("@uid", w.KullaniciId);
                            cmd.Parameters.AddWithValue("@katilimId", katilimId.HasValue ? (object)katilimId.Value : DBNull.Value);
                            cmd.Parameters.AddWithValue("@teklifId", w.TeklifId);
                            cmd.Parameters.AddWithValue("@sira", w.Sira);
                            cmd.Parameters.AddWithValue("@tutar", w.Tutar);
                            cmd.Parameters.AddWithValue("@depozito", deposit);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    using (var cmd = new SqlCommand(@"
UPDATE p
SET Durum = CASE WHEN EXISTS (SELECT 1 FROM dbo.AcikArtirmaKazanan w WHERE w.AcikArtirmaId = p.AcikArtirmaId AND w.KullaniciId = p.KullaniciId) THEN 2 ELSE 3 END,
    IadeDurumu = CASE WHEN EXISTS (SELECT 1 FROM dbo.AcikArtirmaKazanan w WHERE w.AcikArtirmaId = p.AcikArtirmaId AND w.KullaniciId = p.KullaniciId) THEN 0 ELSE CASE WHEN p.DepozitoOdendiMi = 1 THEN 1 ELSE p.IadeDurumu END END,
    GuncellemeTarihi = GETUTCDATE()
FROM dbo.AcikArtirmaKatilim p
WHERE p.AcikArtirmaId = @id", conn, tran))
                    {
                        cmd.Parameters.AddWithValue("@id", auctionId);
                        cmd.ExecuteNonQuery();
                    }

                    tran.Commit();
                }
                catch
                {
                    tran.Rollback();
                    throw;
                }
            }
        }

        private static AuctionCardViewModel GetAuctionCard(SqlConnection conn, int auctionId, bool requireMarketplaceCheckout = true)
        {
            AuctionCardViewModel card;
            using (var cmd = new SqlCommand(BuildCardSql(conn, "WHERE a.Id = @id", requireMarketplaceCheckout), conn))
            {
                cmd.Parameters.AddWithValue("@take", 1);
                cmd.Parameters.AddWithValue("@id", auctionId);
                using (var r = cmd.ExecuteReader())
                {
                    card = r.Read() ? MapCard(r) : null;
                }
            }
            ApplyBidCompetitionStats(conn, card);
            return card;
        }

        /// <summary>
        /// whereClause bazi cagrılarda ORDER BY icerir; marketplace filtresi WHERE ile ORDER BY arasina eklenmeli.
        /// </summary>
        private static string InsertMarketplacePredicateBeforeOrderBy(string whereAndOptionalOrder, string marketplacePredicate)
        {
            if (string.IsNullOrEmpty(marketplacePredicate))
                return whereAndOptionalOrder ?? "";
            var s = whereAndOptionalOrder ?? "";
            for (var i = 0; i <= s.Length - 8; i++)
            {
                if (string.Compare(s, i, "ORDER BY", 0, 8, StringComparison.OrdinalIgnoreCase) != 0)
                    continue;
                if (i > 0 && !char.IsWhiteSpace(s[i - 1]) && s[i - 1] != '(')
                    continue;
                var after = i + 8;
                if (after < s.Length && !char.IsWhiteSpace(s[after]))
                    continue;
                return s.Substring(0, i).TrimEnd() + marketplacePredicate + " " + s.Substring(i).TrimStart();
            }
            return s.TrimEnd() + marketplacePredicate;
        }

        private static string BuildCardSql(SqlConnection conn, string whereClause, bool requireMarketplaceCheckout)
        {
            var mp = requireMarketplaceCheckout && MarketplaceCheckoutHelper.KursMarketplaceCheckoutIzniKolonuVarMi(conn)
                ? " AND CAST(ISNULL(k.MarketplaceCheckoutIzni, 1) AS BIT) = 1"
                : "";
            var tail = InsertMarketplacePredicateBeforeOrderBy(whereClause, mp);
            return @"
SELECT TOP (@take)
    a.Id,
    a.KursId,
    a.Slug,
    ISNULL(k.Slug, N''),
    k.Ad,
    ISNULL(k.KisaAciklama, N''),
    ISNULL(k.KapakGorsel, N''),
    ISNULL(ku.Ad, N'Kurum'),
    ISNULL(ku.Slug, N''),
    k.Online,
    a.Durum,
    a.BaslangicTarihi,
    a.BitisTarihi,
    a.SonGecerliTeklifTutari,
    a.BaslangicTeklifTutari,
    a.MinimumArtisTutari,
    a.DepozitoTutari,
    a.KazananSayisi,
    (SELECT COUNT(1) FROM dbo.AcikArtirmaKatilim p WHERE p.AcikArtirmaId = a.Id AND p.Durum IN (1,2,3)) AS KatilimciSayisi,
    (SELECT COUNT(1) FROM dbo.AcikArtirmaKatilim p WHERE p.AcikArtirmaId = a.Id AND p.IadeDurumu = 1) AS BekleyenIadeSayisi,
    (SELECT COUNT(1) FROM dbo.AcikArtirmaTeklif t WHERE t.AcikArtirmaId = a.Id AND t.Durum = 1) AS TeklifSayisi,
    a.AciklanmaTarihi,
    a.SonDakikaPenceresiDakika,
    a.UzatmaDakika,
    a.MaksimumUzatmaSayisi,
    a.UygulananUzatmaSayisi
FROM dbo.AcikArtirma a
INNER JOIN dbo.Kurs k ON k.Id = a.KursId
LEFT JOIN dbo.Kurum ku ON ku.Id = k.KurumId
" + tail;
        }

        private static AuctionCardViewModel MapCard(SqlDataReader r)
        {
            return new AuctionCardViewModel
            {
                AuctionId = r.GetInt32(0),
                KursId = r.GetInt32(1),
                Slug = r.IsDBNull(2) ? null : r.GetString(2),
                KursSlug = r.IsDBNull(3) ? null : r.GetString(3),
                Baslik = r.GetString(4),
                KisaAciklama = r.IsDBNull(5) ? null : r.GetString(5),
                KapakGorsel = r.IsDBNull(6) ? null : r.GetString(6),
                KurumAd = r.IsDBNull(7) ? null : r.GetString(7),
                KurumSlug = r.IsDBNull(8) ? null : r.GetString(8),
                Online = !r.IsDBNull(9) && r.GetBoolean(9),
                Durum = r.GetByte(10),
                DurumText = AuctionHelper.GetDurumText(r.GetByte(10)),
                BaslangicTarihi = r.GetDateTime(11),
                BitisTarihi = r.GetDateTime(12),
                GuncelTeklifTutari = r.IsDBNull(13) ? (decimal?)null : r.GetDecimal(13),
                BaslangicTeklifTutari = r.GetDecimal(14),
                MinimumArtisTutari = r.GetDecimal(15),
                DepozitoTutari = r.GetDecimal(16),
                KazananSayisi = r.GetInt32(17),
                YapilandirilanKazananSayisi = r.GetInt32(17),
                KatilimciSayisi = r.IsDBNull(18) ? 0 : Convert.ToInt32(r.GetValue(18)),
                TeklifSayisi = r.IsDBNull(20) ? 0 : Convert.ToInt32(r.GetValue(20)),
                AciklanmaTarihi = r.IsDBNull(21) ? (DateTime?)null : r.GetDateTime(21),
                SonDakikaPenceresiDakika = r.GetInt32(22),
                UzatmaDakika = r.GetInt32(23),
                MaksimumUzatmaSayisi = r.GetInt32(24),
                UygulananUzatmaSayisi = r.GetInt32(25),
                SonrakiMinimumTeklif = r.GetDecimal(14),
                SonDakikaUzatmaAktif = r.GetInt32(24) > 0
            };
        }

        private static void InsertLog(SqlConnection conn, int auctionId, int? kullaniciId, string olayTipi, string aciklama, SqlTransaction tran = null)
        {
            using (var cmd = new SqlCommand(@"INSERT INTO dbo.AcikArtirmaLog (AcikArtirmaId, KullaniciId, OlayTipi, Aciklama) VALUES (@aid, @uid, @tip, @aciklama)", conn, tran))
            {
                cmd.Parameters.AddWithValue("@aid", auctionId);
                cmd.Parameters.AddWithValue("@uid", kullaniciId.HasValue ? (object)kullaniciId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@tip", olayTipi);
                cmd.Parameters.AddWithValue("@aciklama", string.IsNullOrWhiteSpace(aciklama) ? (object)DBNull.Value : aciklama);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
