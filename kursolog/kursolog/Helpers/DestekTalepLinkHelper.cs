using kursolog.Controllers;

namespace kursolog.Helpers
{
    public sealed class DestekAcanDetayNav
    {
        public static readonly DestekAcanDetayNav Yok = new DestekAcanDetayNav();

        private DestekAcanDetayNav() { }

        public DestekAcanDetayNav(string action, int id)
        {
            Action = action;
            Id = id;
        }

        public bool Ok => !string.IsNullOrEmpty(Action) && Id > 0;
        public string Action { get; private set; }
        public int Id { get; private set; }
    }

    public static class DestekTalepLinkHelper
    {
        public static DestekAcanDetayNav ResolveAcanDetay(DestekTalepModel talep)
        {
            if (talep == null) return DestekAcanDetayNav.Yok;

            switch (talep.GonderenRol)
            {
                case 0:
                    return talep.AcanKullaniciId > 0
                        ? new DestekAcanDetayNav("OgrenciDetay", talep.AcanKullaniciId)
                        : DestekAcanDetayNav.Yok;
                case 1:
                    return talep.AcanKurumId > 0
                        ? new DestekAcanDetayNav("KurumDetay", talep.AcanKurumId)
                        : DestekAcanDetayNav.Yok;
                case 2:
                case 3:
                    return talep.AcanKullaniciId > 0
                        ? new DestekAcanDetayNav("PersonelDetay", talep.AcanKullaniciId)
                        : DestekAcanDetayNav.Yok;
                default:
                    return DestekAcanDetayNav.Yok;
            }
        }
    }
}
