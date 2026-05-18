using System.Web;
using System.Web.Mvc;

namespace kursolog.Attributes
{
    /// <summary>
    /// Yalnızca kurum kullanıcısı (Rol=1) ve atanmış KurumId ile erişim.
    /// </summary>
    public class AuthorizeKurumAttribute : AuthorizeAttribute
    {
        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            if (httpContext.Session == null || httpContext.Session["UserId"] == null)
                return false;
            var rol = httpContext.Session["UserRol"] as int?;
            if (!rol.HasValue || rol.Value != 1)
                return false;
            return httpContext.Session["KurumId"] != null;
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            filterContext.Result = new RedirectResult("~/Account/Login?tab=giris");
        }
    }
}
