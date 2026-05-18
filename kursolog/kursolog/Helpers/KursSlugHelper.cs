using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Mvc;

namespace kursolog.Helpers
{
    public static class KursSlugHelper
    {
        public const int MinSlugLength = 3;
        public const int MaxSlugLength = 120;

        private static readonly HashSet<string> ReservedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "account",
            "admin",
            "api",
            "contact",
            "home",
            "index",
            "kategori",
            "kurs",
            "kurum",
            "login",
            "odeme",
            "personel",
            "register",
            "search",
            "signin",
            "signup"
        };

        public static string NormalizeSlug(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var normalized = value.Trim().ToLowerInvariant();
            normalized = normalized
                .Replace("ç", "c")
                .Replace("ğ", "g")
                .Replace("ı", "i")
                .Replace("i̇", "i")
                .Replace("ö", "o")
                .Replace("ş", "s")
                .Replace("ü", "u");

            var sb = new StringBuilder(normalized.Length);
            var lastWasDash = false;
            foreach (var ch in normalized)
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    sb.Append(ch);
                    lastWasDash = false;
                    continue;
                }

                if (ch == '-' || char.IsWhiteSpace(ch) || ch == '_' || ch == '.' || ch == '/')
                {
                    if (sb.Length > 0 && !lastWasDash)
                    {
                        sb.Append('-');
                        lastWasDash = true;
                    }
                }
            }

            var result = sb.ToString().Trim('-');
            if (result.Length > MaxSlugLength)
                result = result.Substring(0, MaxSlugLength).Trim('-');

            return string.IsNullOrWhiteSpace(result) ? null : result;
        }

        public static bool IsReserved(string slug)
        {
            return !string.IsNullOrWhiteSpace(slug) && ReservedSlugs.Contains(slug.Trim());
        }

        public static bool IsValid(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return false;

            if (!string.Equals(slug, slug.Trim(), StringComparison.Ordinal))
                return false;

            if (slug.Length < MinSlugLength || slug.Length > MaxSlugLength)
                return false;

            if (slug.StartsWith("-", StringComparison.Ordinal) || slug.EndsWith("-", StringComparison.Ordinal))
                return false;

            foreach (var ch in slug)
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-')
                    continue;
                return false;
            }

            return !IsReserved(slug);
        }

        public static string EnsureWithinLength(string baseSlug, int suffixNumber)
        {
            var suffix = "-" + suffixNumber;
            var safeBase = string.IsNullOrWhiteSpace(baseSlug) ? "kurs" : baseSlug.Trim('-');
            if (safeBase.Length + suffix.Length <= MaxSlugLength)
                return safeBase + suffix;

            var allowedBaseLength = Math.Max(MinSlugLength, MaxSlugLength - suffix.Length);
            if (safeBase.Length > allowedBaseLength)
                safeBase = safeBase.Substring(0, allowedBaseLength).Trim('-');
            if (string.IsNullOrWhiteSpace(safeBase))
                safeBase = "kurs";
            return safeBase + suffix;
        }

        public static string GetPublicUrl(UrlHelper url, string slug, int? fallbackId = null)
        {
            if (url == null)
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(slug) && fallbackId.HasValue)
                return url.RouteUrl("KursSlug", new { slug = slug.Trim(), id = fallbackId.Value });

            return fallbackId.HasValue
                ? url.Action("KursDetay", "Home", new { id = fallbackId.Value })
                : "#";
        }

        public static string GetPublicPath(string slug, int? fallbackId = null)
        {
            if (!string.IsNullOrWhiteSpace(slug) && fallbackId.HasValue)
                return "/kurs/" + slug.Trim() + "-" + fallbackId.Value;
            return fallbackId.HasValue ? "/Home/KursDetay/" + fallbackId.Value : "#";
        }
    }
}
