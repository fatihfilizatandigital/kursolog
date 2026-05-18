using System;

namespace kursolog.Helpers
{
    /// <summary>İlan yayınında isteğe bağlı vitrin / marketplace fiyatları (placeholder; sonra güncellenir).</summary>
    public static class IlanYayinEkstraHelper
    {
        /// <summary>Tek seferlik marketplace paketi sabit ücreti (TRY).</summary>
        public const decimal MarketplaceSabitTry = 89m;

        /// <summary>İlan görünürlük günü başına marketplace eki (TRY).</summary>
        public const decimal MarketplaceGunlukTry = 12m;

        public const int VarsayilanIlanGun = 14;
        public const int MinIlanGunFiyat = 1;
        public const int MaxIlanGunFiyat = 90;

        /// <summary>İlan başlangıç/bitişten fiyatlandırma günü. Süresiz ilanda (tarih yok) 0 döner.</summary>
        public static int IlanFiyatlandirmaGunSayisi(DateTime? basUtc, DateTime? bitUtc)
        {
            if (!basUtc.HasValue && !bitUtc.HasValue)
                return 0;
            if (!basUtc.HasValue || !bitUtc.HasValue || bitUtc.Value <= basUtc.Value)
                return VarsayilanIlanGun;
            var d = (int)Math.Ceiling((bitUtc.Value - basUtc.Value).TotalDays);
            if (d < MinIlanGunFiyat) d = MinIlanGunFiyat;
            if (d > MaxIlanGunFiyat) d = MaxIlanGunFiyat;
            return d;
        }

        public static int IlanFiyatlandirmaGunSayisi(int? gunSayisi, DateTime? basUtc, DateTime? bitUtc)
        {
            if (gunSayisi.HasValue && gunSayisi.Value > 0)
            {
                var g = gunSayisi.Value;
                if (g < MinIlanGunFiyat) g = MinIlanGunFiyat;
                if (g > MaxIlanGunFiyat) g = MaxIlanGunFiyat;
                return g;
            }
            return IlanFiyatlandirmaGunSayisi(basUtc, bitUtc);
        }

        /// <summary>Slider ücreti için kullanılan gün (3–30, ilan süresine göre).</summary>
        public static int SliderFaturalandirmaGunSayisi(int ilanGun)
        {
            if (ilanGun < 3) return 3;
            if (ilanGun > 30) return 30;
            return ilanGun;
        }

        public static decimal MarketplaceTutarTry(bool marketplaceAcik, int ilanGun)
        {
            if (!marketplaceAcik) return 0m;
            if (ilanGun <= 0) return MarketplaceSabitTry;
            return MarketplaceSabitTry + MarketplaceGunlukTry * ilanGun;
        }

        public static decimal SliderTutarTry(bool sliderSecili, int ilanGun, decimal gunlukTry)
        {
            if (!sliderSecili) return 0m;
            var g = ilanGun <= 0 ? 3 : SliderFaturalandirmaGunSayisi(ilanGun);
            return gunlukTry * g;
        }

        /// <summary>Acik artirma ilanlari icin sabit listeleme ucreti (TRY).</summary>
        public const decimal AcikArtirmaListelemeUcretiTry = 199m;

        public static decimal AcikArtirmaTutarTry(bool isAuction)
        {
            return isAuction ? AcikArtirmaListelemeUcretiTry : 0m;
        }

        public static decimal ToplamTry(bool marketplaceAcik, bool sliderSecili, int ilanGun, decimal sliderGunlukTry)
        {
            return MarketplaceTutarTry(marketplaceAcik, ilanGun)
                   + SliderTutarTry(sliderSecili, ilanGun, sliderGunlukTry);
        }

        public static decimal ToplamTry(bool marketplaceAcik, bool sliderSecili, int ilanGun, decimal sliderGunlukTry, bool isAuction)
        {
            return ToplamTry(marketplaceAcik, sliderSecili, ilanGun, sliderGunlukTry)
                   + AcikArtirmaTutarTry(isAuction);
        }
    }
}
