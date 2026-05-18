using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace kursolog
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            routes.MapRoute(
                name: "KategoriKurslar",
                url: "kategori/{id}",
                defaults: new { controller = "Home", action = "KategoriKurslar" },
                constraints: new { id = @"\d+" }
            );

            routes.MapRoute(
                name: "AcikArtirmaDetay",
                url: "acik-artirma/{slug}-{id}",
                defaults: new { controller = "Auction", action = "Detay" },
                constraints: new { slug = @"[a-z0-9\-]+", id = @"\d+" }
            );

            routes.MapRoute(
                name: "KursSlug",
                url: "kurs/{slug}-{id}",
                defaults: new { controller = "Home", action = "Kurs" },
                constraints: new { slug = @"[a-z0-9\-]+", id = @"\d+" }
            );

            routes.MapRoute(
                name: "KurumSlug",
                url: "kurum/{slug}",
                defaults: new { controller = "Home", action = "Kurum" },
                constraints: new { slug = @"[a-z0-9\-]+" }
            );

            routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional }
            );
        }
    }
}
