using System;
using System.Text;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;

namespace kursolog
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            var response = HttpContext.Current?.Response;
            if (response != null)
            {
                response.ContentEncoding = Encoding.UTF8;
                response.Charset = "utf-8";
            }
        }

        protected void Application_EndRequest(object sender, EventArgs e)
        {
            var response = HttpContext.Current?.Response;
            if (response == null) return;
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.Headers["X-Frame-Options"] = "SAMEORIGIN";
            response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        }

        protected void Application_Error(object sender, EventArgs e)
        {
        }
    }
}
