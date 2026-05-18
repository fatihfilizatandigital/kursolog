using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Routing;

namespace kursolog.Helpers
{
    public class PersonelBreadcrumbItem
    {
        public string Text { get; set; }
        public string Url { get; set; }
    }

    public class PersonelSayfalamaViewModel
    {
        public string ActionName { get; set; }
        public RouteValueDictionary RouteValues { get; set; }
        public int Sayfa { get; set; }
        public int SayfaBoyutu { get; set; }
        public int ToplamKayit { get; set; }

        public int ToplamSayfa
        {
            get
            {
                var sb = SayfaBoyutu <= 0 ? PersonelSayfalamaHelper.VarsayilanSayfaBoyutu : SayfaBoyutu;
                return Math.Max(1, (int)Math.Ceiling(ToplamKayit / (double)sb));
            }
        }
    }

    public static class PersonelSayfalamaHelper
    {
        public const int VarsayilanSayfaBoyutu = 25;

        public static int NormalizeSayfa(int? sayfa) => Math.Max(1, sayfa ?? 1);

        public static int NormalizeSayfaBoyutu(int? boyut)
        {
            var b = boyut ?? VarsayilanSayfaBoyutu;
            if (b < 5) return 5;
            if (b > 100) return 100;
            return b;
        }

        public static List<T> Slice<T>(IReadOnlyList<T> kaynak, int sayfa, int sayfaBoyutu)
        {
            if (kaynak == null || kaynak.Count == 0) return new List<T>();
            var s = NormalizeSayfa(sayfa);
            var sb = NormalizeSayfaBoyutu(sayfaBoyutu);
            var skip = (s - 1) * sb;
            return kaynak.Skip(skip).Take(sb).ToList();
        }

        public static PersonelSayfalamaViewModel BuildPager(HttpRequestBase request, string actionName, int sayfa, int sayfaBoyutu, int toplamKayit)
        {
            var rv = new RouteValueDictionary();
            if (request?.QueryString != null)
            {
                foreach (var key in request.QueryString.AllKeys)
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    if (string.Equals(key, "sayfa", StringComparison.OrdinalIgnoreCase)) continue;
                    var val = request.QueryString[key];
                    if (!string.IsNullOrEmpty(val))
                        rv[key] = val;
                }
            }

            return new PersonelSayfalamaViewModel
            {
                ActionName = actionName,
                RouteValues = rv,
                Sayfa = NormalizeSayfa(sayfa),
                SayfaBoyutu = NormalizeSayfaBoyutu(sayfaBoyutu),
                ToplamKayit = toplamKayit
            };
        }

        public static int SayfaForOneBasedIndex(int indexZeroBased, int sayfaBoyutu)
        {
            var sb = NormalizeSayfaBoyutu(sayfaBoyutu);
            if (indexZeroBased < 0) return 1;
            return indexZeroBased / sb + 1;
        }
    }
}
