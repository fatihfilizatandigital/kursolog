using System;
using System.Web.Mvc;

namespace kursolog.Helpers
{
    /// <summary>
    /// Veritabanında farklı biçimlerde saklanan uygulama içi yolları <see cref="UrlHelper.Content"/> ile uyumlu hale getirir.
    /// </summary>
    public static class AppPathHelper
    {
        public static string ResolveUrl(UrlHelper url, string raw)
        {
            if (url == null || string.IsNullOrWhiteSpace(raw)) return null;
            var p = raw.Trim();
            if (p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return p;
            if (p.StartsWith("~/", StringComparison.Ordinal)) return url.Content(p);
            if (p.StartsWith("~")) return url.Content("~/" + p.Substring(1).TrimStart('/'));
            if (p.StartsWith("/")) return url.Content("~" + p);
            return url.Content("~/" + p.TrimStart('/'));
        }
    }
}
