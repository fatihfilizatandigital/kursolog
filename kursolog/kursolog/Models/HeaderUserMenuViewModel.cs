using System;

namespace kursolog.Models
{
    public class HeaderUserMenuViewModel
    {
        public bool IsLoggedIn { get; set; }
        public int? UserId { get; set; }
        public int Rol { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string ProfilFotoUrl { get; set; }
        public string TamAd { get; set; }
        public string KisaAd { get; set; }
        public string BasHarfler { get; set; }
        public int SepetUrunSayisi { get; set; }
        public int FavoriSayisi { get; set; }
        public int OkunmamisMesajSayisi { get; set; }
    }

    public class OgrenciFavoriViewModel
    {
        public int KursId { get; set; }
        public string KursAd { get; set; }
        public string KursSlug { get; set; }
        public string KisaAciklama { get; set; }
        public string KapakGorsel { get; set; }
        public string KurumAd { get; set; }
        public int KurumId { get; set; }
        public string KurumSlug { get; set; }
        public decimal Fiyat { get; set; }
        public bool Online { get; set; }
        public decimal? OrtalamaPuan { get; set; }
        public int DegerlendirmeSayisi { get; set; }
        public int FavoriSayisi { get; set; }
        public DateTime FavoriTarihi { get; set; }
        public bool KursaKayitli { get; set; }
    }

    public class OgrenciMesajOzetViewModel
    {
        public int KurumId { get; set; }
        public string KurumAd { get; set; }
        public string KurumSlug { get; set; }
        public string KapakGorsel { get; set; }
        public DateTime? SonMesajTarihi { get; set; }
        public string SonMesajOzet { get; set; }
        public int? SonKaynakKursId { get; set; }
        public string SonKaynakKursAd { get; set; }
        public int OkunmamisMesajSayisi { get; set; }
        public bool MesajlasmaHazir { get; set; }
    }
}
