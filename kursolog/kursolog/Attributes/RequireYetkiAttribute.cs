using System.Web.Mvc;
using kursolog.Helpers;

namespace kursolog.Attributes
{
    public class RequireYetkiAttribute : AuthorizeAttribute
    {
        private readonly string _yetki;

        public RequireYetkiAttribute(string yetki)
        {
            _yetki = yetki;
        }

        protected override bool AuthorizeCore(System.Web.HttpContextBase httpContext)
        {
            return PersonelRbacService.HasYetki(httpContext.Session, _yetki);
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            if (filterContext.HttpContext?.Session?["UserId"] == null)
            {
                filterContext.Result = new RedirectResult("~/Personel/Giris");
                return;
            }

            var returnUrl = filterContext.HttpContext.Request.RawUrl ?? "~/Personel/Index";
            filterContext.Result = new RedirectResult("~/Personel/Yetkisiz?returnUrl=" + System.Web.HttpUtility.UrlEncode(returnUrl));
        }
    }
}
