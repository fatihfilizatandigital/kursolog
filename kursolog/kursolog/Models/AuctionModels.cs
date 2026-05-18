using System;
using System.Collections.Generic;
using kursolog.Controllers;

namespace kursolog.Models
{
    public static class AuctionDurumlari
    {
        public const byte Taslak = 0;
        public const byte Zamanlandi = 1;
        public const byte Canli = 2;
        public const byte AciklanmaBekliyor = 3;
        public const byte Sonuclandi = 4;
        public const byte Iptal = 5;
    }

    public static class AuctionKatilimDurumlari
    {
        public const byte OdemeBekliyor = 0;
        public const byte Aktif = 1;
        public const byte Kazandi = 2;
        public const byte Kaybetti = 3;
        public const byte Iptal = 4;
    }

    public static class AuctionIadeDurumlari
    {
        public const byte Yok = 0;
        public const byte Bekliyor = 1;
        public const byte IadeEdildi = 2;
        public const byte MahsupEdildi = 3;
    }

    public sealed class AuctionEditSnapshot
    {
        public int? AuctionId { get; set; }
        public string Slug { get; set; }
        public byte Durum { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public DateTime? AciklanmaTarihi { get; set; }
        public decimal BaslangicTeklifTutari { get; set; }
        public decimal MinimumArtisTutari { get; set; }
        public decimal DepozitoTutari { get; set; }
        public int KazananSayisi { get; set; }
        public int SonDakikaPenceresiDakika { get; set; }
        public int UzatmaDakika { get; set; }
        public int MaksimumUzatmaSayisi { get; set; }
        public int UygulananUzatmaSayisi { get; set; }
        public decimal? GuncelTeklifTutari { get; set; }
        public DateTime? SonTeklifTarihi { get; set; }
        public int TeklifSayisi { get; set; }
    }

    public sealed class AuctionCardViewModel
    {
        public int AuctionId { get; set; }
        public int KursId { get; set; }
        public string Slug { get; set; }
        public string KursSlug { get; set; }
        public string Baslik { get; set; }
        public string KisaAciklama { get; set; }
        public string KapakGorsel { get; set; }
        public string KurumAd { get; set; }
        public string KurumSlug { get; set; }
        public bool Online { get; set; }
        public byte Durum { get; set; }
        public string DurumText { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public DateTime? AciklanmaTarihi { get; set; }
        public decimal BaslangicTeklifTutari { get; set; }
        public decimal MinimumArtisTutari { get; set; }
        public decimal DepozitoTutari { get; set; }
        public decimal? GuncelTeklifTutari { get; set; }
        public decimal SonrakiMinimumTeklif { get; set; }
        public decimal? KazananEsikTeklifTutari { get; set; }
        public int KazananSayisi { get; set; }
        /// <summary>Veritabanindaki kazanan sayisi; kontenjan/hemen al sonrasi KazananSayisi guncellenebilir.</summary>
        public int YapilandirilanKazananSayisi { get; set; }
        public int TeklifSayisi { get; set; }
        public int KatilimciSayisi { get; set; }
        public int TeklifVerenSayisi { get; set; }
        public int SonDakikaPenceresiDakika { get; set; }
        public int UzatmaDakika { get; set; }
        public int MaksimumUzatmaSayisi { get; set; }
        public int UygulananUzatmaSayisi { get; set; }
        public bool SonDakikaUzatmaAktif { get; set; }
    }

    public sealed class AuctionBidRowViewModel
    {
        public int KullaniciId { get; set; }
        public string KullaniciAdSoyad { get; set; }
        public decimal Tutar { get; set; }
        public DateTime Tarih { get; set; }
        public bool BanaAit { get; set; }
        public bool LiderMi { get; set; }
    }

    public sealed class AuctionWinnerRowViewModel
    {
        public int KullaniciId { get; set; }
        public string KullaniciAdSoyad { get; set; }
        public decimal TeklifTutari { get; set; }
        public int SiraNo { get; set; }
        public byte Durum { get; set; }
        public bool DepozitoMahsupEdildi { get; set; }
        public decimal EkOdemeTutari { get; set; }
    }

    public sealed class AuctionStateViewModel
    {
        public int AuctionId { get; set; }
        public byte Durum { get; set; }
        public string DurumText { get; set; }
        public DateTime SunucuZamaniUtc { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public DateTime? AciklanmaTarihi { get; set; }
        public decimal BaslangicTeklifTutari { get; set; }
        public decimal MinimumArtisTutari { get; set; }
        public decimal? GuncelTeklifTutari { get; set; }
        public decimal SonrakiMinimumTeklif { get; set; }
        public decimal? KazananEsikTeklifTutari { get; set; }
        public int TeklifSayisi { get; set; }
        public int KatilimciSayisi { get; set; }
        public int TeklifVerenSayisi { get; set; }
        public int KazananSayisi { get; set; }
        public int UygulananUzatmaSayisi { get; set; }
        public int MaksimumUzatmaSayisi { get; set; }
        public List<AuctionBidRowViewModel> SonTeklifler { get; set; } = new List<AuctionBidRowViewModel>();
        public List<AuctionWinnerRowViewModel> Kazananlar { get; set; } = new List<AuctionWinnerRowViewModel>();
    }

    public sealed class AuctionDetailViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public AuctionStateViewModel State { get; set; } = new AuctionStateViewModel();
        public string Aciklama { get; set; }
        public string KonumOzet { get; set; }
        public string KurumLogoUrl { get; set; }
        public bool IsAuthenticatedStudent { get; set; }
        public bool IsParticipant { get; set; }
        public bool CanBid { get; set; }
        public byte? KatilimDurumu { get; set; }
        public byte? IadeDurumu { get; set; }
        public decimal? BenimEnYuksekTeklifim { get; set; }
        public bool SonuclarAciklandi { get; set; }
        public string BilgiMesaji { get; set; }
        public List<AuctionBidRowViewModel> LiderlikTablosu { get; set; } = new List<AuctionBidRowViewModel>();
        public List<AuctionWinnerRowViewModel> Kazananlar { get; set; } = new List<AuctionWinnerRowViewModel>();
        /// <summary>Kurs soru/yorum sekmeleri icin paylasilan detay modeli.</summary>
        public KursDetayViewModel KursSosyal { get; set; }
        /// <summary>Ilan uzerinden tanimlanan hemen al fiyati (varsa).</summary>
        public decimal? HemenAlFiyat { get; set; }
        /// <summary>Kontenjan doluluktan sonra kalan yer (hemen al + teklif toplami icin).</summary>
        public int? KalanKontenjanYeri { get; set; }
        /// <summary>Ogrenci zaten OgrenciKurs ile bu kursa kayitliyse hemen al gosterilmez.</summary>
        public bool KursaKayitliMi { get; set; }
    }

    public sealed class AuctionInstitutionListItemViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public int AktifKatilimciSayisi { get; set; }
        public int BekleyenIadeSayisi { get; set; }
        public decimal? EnYuksekTeklif { get; set; }
    }

    public sealed class AuctionInstitutionDetailViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public AuctionStateViewModel State { get; set; } = new AuctionStateViewModel();
        public List<AuctionBidRowViewModel> SonTeklifler { get; set; } = new List<AuctionBidRowViewModel>();
        public List<AuctionWinnerRowViewModel> Kazananlar { get; set; } = new List<AuctionWinnerRowViewModel>();
    }

    public sealed class AuctionStudentListItemViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public byte KatilimDurumu { get; set; }
        public byte IadeDurumu { get; set; }
        public bool DepozitoOdendiMi { get; set; }
        public decimal? BenimEnYuksekTeklifim { get; set; }
        public DateTime? DepozitoOdemeTarihi { get; set; }
    }

    public sealed class AuctionAdminListItemViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public int BekleyenIadeSayisi { get; set; }
        public int KazananSayisi { get; set; }
        public int KatilimciSayisi { get; set; }
    }

    public sealed class AuctionAdminDetailViewModel
    {
        public AuctionCardViewModel Auction { get; set; } = new AuctionCardViewModel();
        public AuctionStateViewModel State { get; set; } = new AuctionStateViewModel();
        public List<AuctionStudentListItemViewModel> Katilimcilar { get; set; } = new List<AuctionStudentListItemViewModel>();
        public List<AuctionWinnerRowViewModel> Kazananlar { get; set; } = new List<AuctionWinnerRowViewModel>();
    }
}
