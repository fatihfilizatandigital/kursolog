using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web.Mvc;
using kursolog.Models;

namespace kursolog.Helpers
{
    public static class AuctionHelper
    {
        public const byte SatisTipiNormal = 0;
        public const byte SatisTipiAcikArtirma = 1;

        public static string BuildSlug(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "acik-artirma";

            var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var ch in normalized)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (category == UnicodeCategory.NonSpacingMark) continue;

                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    sb.Append(ch);
                }
                else if (char.IsWhiteSpace(ch) || ch == '-' || ch == '_' || ch == '/' || ch == '.')
                {
                    if (sb.Length == 0 || sb[sb.Length - 1] == '-') continue;
                    sb.Append('-');
                }
            }

            var slug = sb.ToString().Trim('-');
            return string.IsNullOrWhiteSpace(slug) ? "acik-artirma" : slug;
        }

        public static string GetPublicPath(string slug, int id)
        {
            return "/acik-artirma/" + (string.IsNullOrWhiteSpace(slug) ? "acik-artirma" : slug) + "-" + id;
        }

        public static string GetPublicUrl(UrlHelper url, string slug, int id)
        {
            if (url == null) return GetPublicPath(slug, id);
            return url.Content(GetPublicPath(slug, id));
        }

        public static string GetDurumText(byte durum)
        {
            switch (durum)
            {
                case AuctionDurumlari.Taslak: return "Taslak";
                case AuctionDurumlari.Zamanlandi: return "Zamanlandi";
                case AuctionDurumlari.Canli: return "Canli";
                case AuctionDurumlari.AciklanmaBekliyor: return "Aciklanma bekliyor";
                case AuctionDurumlari.Sonuclandi: return "Sonuclandi";
                case AuctionDurumlari.Iptal: return "Iptal";
                default: return "Bilinmiyor";
            }
        }

        public static string GetKatilimDurumText(byte durum)
        {
            switch (durum)
            {
                case AuctionKatilimDurumlari.OdemeBekliyor: return "Odeme bekliyor";
                case AuctionKatilimDurumlari.Aktif: return "Aktif katilim";
                case AuctionKatilimDurumlari.Kazandi: return "Kazandi";
                case AuctionKatilimDurumlari.Kaybetti: return "Kaybetti";
                case AuctionKatilimDurumlari.Iptal: return "Iptal";
                default: return "Bilinmiyor";
            }
        }

        public static string GetIadeDurumText(byte durum)
        {
            switch (durum)
            {
                case AuctionIadeDurumlari.Yok: return "Iade yok";
                case AuctionIadeDurumlari.Bekliyor: return "Iade bekliyor";
                case AuctionIadeDurumlari.IadeEdildi: return "Iade edildi";
                case AuctionIadeDurumlari.MahsupEdildi: return "Depozito mahsup edildi";
                default: return "Bilinmiyor";
            }
        }

        public static bool IsAuctionSaleType(byte satisTipi)
        {
            return satisTipi == SatisTipiAcikArtirma;
        }

        public static decimal ComputeNextMinimum(decimal openingBid, decimal minimumIncrement, int winnerCount, int teklifVerenSayisi, decimal? kazananEsikTeklifTutari)
        {
            if (winnerCount <= 0)
                return openingBid + minimumIncrement;

            if (winnerCount <= 1)
            {
                var floor = kazananEsikTeklifTutari.HasValue && kazananEsikTeklifTutari.Value > 0
                    ? kazananEsikTeklifTutari.Value
                    : openingBid;
                return floor + minimumIncrement;
            }

            if (teklifVerenSayisi < winnerCount)
                return openingBid;

            var threshold = kazananEsikTeklifTutari.HasValue && kazananEsikTeklifTutari.Value > 0
                ? kazananEsikTeklifTutari.Value
                : openingBid;
            return threshold + minimumIncrement;
        }

        public static string MaskName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Katilimci";
            var parts = fullName.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "Katilimci";

            return string.Join(" ", parts.Select(MaskWord));
        }

        private static string MaskWord(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            if (value.Length == 1) return value;
            if (value.Length == 2) return value.Substring(0, 1) + "*";
            return value.Substring(0, 1) + new string('*', value.Length - 2) + value.Substring(value.Length - 1, 1);
        }
    }
}
