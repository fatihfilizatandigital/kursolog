using System.Collections.Generic;
using System.Linq;

namespace kursolog.Helpers
{
    public static class PersonelIzinKatalogu
    {
        public static readonly IReadOnlyList<PanelModulTanim> Moduller = new[]
        {
            new PanelModulTanim("dashboard", "Dashboard", "Operasyon özet ekranı", 10),
            new PanelModulTanim("kurumlar", "Kurumlar", "Kurum listesi, detayları ve denetim notları", 20),
            new PanelModulTanim("kursOnay", "Kurs Onayları", "Kurs yayın kuyruğu ve moderasyon işlemleri", 30),
            new PanelModulTanim("kurslar", "Kurslar", "Kurs listesi ve yayın görünürlüğü", 40),
            new PanelModulTanim("urunler", "Urun Katalogu", "Merkezi urun tanimi ve kuruma urun izni yonetimi", 45),
            new PanelModulTanim("kategoriler", "Kategoriler", "Kategori hiyerarsisi yonetimi", 46),
            new PanelModulTanim("personeller", "Personeller", "Personel hesapları ve rol atamaları", 50),
            new PanelModulTanim("roller", "Roller", "Discord benzeri rol ve izin düzenleme merkezi", 60),
            new PanelModulTanim("ogrenciler", "Öğrenciler", "Öğrenci kayıtları ve kurs geçmişi", 70),
            new PanelModulTanim("odemeler", "Ödemeler", "Siparişler, ödeme kayıtları ve finans görünürlüğü", 80),
            new PanelModulTanim("kuponlar", "Kuponlar", "İndirim kuponları oluşturma ve yönetimi", 82),
            new PanelModulTanim("ilanOnay", "İlan onayları", "Kurum ilan moderasyonu (kritik alan değişikliklerinde onay kuyruğu)", 84),
            new PanelModulTanim("sliderYonetim", "Slider yönetimi", "Vitrin slider'ları, hedef konum kapsamı, personel yönlendirme slider'ları", 86),
            new PanelModulTanim("acikArtirmalar", "Açık Artırmalar", "Canlı teklif, kazanan ve iade yönetimi", 85),
            new PanelModulTanim("destek", "Destek", "Destek talepleri ve cevap yönetimi", 90),
            new PanelModulTanim("geriBildirim", "Geri Bildirimler", "Bug, istek, öneri ve şikayet kayıtları", 95)
        };

        public static readonly IReadOnlyList<YetkiTanim> Yetkiler = new[]
        {
            new YetkiTanim(YetkiKodlari.Dashboard, "dashboard", "Dashboard görüntüle", "Dashboard ekranını açabilir", false),

            new YetkiTanim(YetkiKodlari.KurumYonetimi, "kurumlar", "Kurumlar görüntüle", "Kurum listesi ve kurum detayını görebilir", false),
            new YetkiTanim(YetkiKodlari.KurumYonetimiYaz, "kurumlar", "Kurumlar yaz", "Kurum bilgisi, notu ve erişim durumunu güncelleyebilir", false),
            new YetkiTanim(YetkiKodlari.KurumYonetimiYonet, "kurumlar", "Kurumlar yönet", "Kurum modülünde tüm yönetim aksiyonlarını kullanabilir", false),
            new YetkiTanim(YetkiKodlari.KurumBasvuruOnay, "kurumlar", "Kurum başvuru onayla", "Kurum başvurularını onaylayıp reddedebilir", true),

            new YetkiTanim(YetkiKodlari.KursOnaylariGoruntule, "kursOnay", "Kurs onayları görüntüle", "Kurs yayın kuyruğunu görebilir", false),
            new YetkiTanim(YetkiKodlari.KursYayinOnay, "kursOnay", "Kurs yayını onayla", "Bekleyen kurs yayın taleplerini onaylayabilir", true),
            new YetkiTanim(YetkiKodlari.KursYayinRed, "kursOnay", "Kurs yayını reddet", "Bekleyen kurs yayın taleplerini reddedebilir", true),

            new YetkiTanim(YetkiKodlari.KurslarGoruntule, "kurslar", "Kurslar görüntüle", "Kurs listesi ve yayın durumlarını görebilir", false),
            new YetkiTanim(YetkiKodlari.KurslarYaz, "kurslar", "Kurslar yaz", "Kurs içeriği üzerinde işlem yapabilir", false),
            new YetkiTanim(YetkiKodlari.KurslarYonet, "kurslar", "Kurslar yönet", "Kurs modülündeki tüm yönetim aksiyonlarını kullanabilir", false),
            new YetkiTanim(YetkiKodlari.UrunYonetimi, "urunler", "Urunleri goruntule", "Merkezi urun kataloğunu görüntüleyebilir", false),
            new YetkiTanim(YetkiKodlari.UrunYonetimiYaz, "urunler", "Urunleri yaz", "Urun ekleme ve duzenleme islemleri yapabilir", false),
            new YetkiTanim(YetkiKodlari.UrunYonetimiYonet, "urunler", "Urunleri yonet", "Urun ve kurum-urun izinlerini tam yonetebilir", true),
            new YetkiTanim(YetkiKodlari.KategoriYonetimi, "kategoriler", "Kategorileri goruntule", "Kategori listesini görüntüleyebilir", false),
            new YetkiTanim(YetkiKodlari.KategoriYonetimiYaz, "kategoriler", "Kategorileri yaz", "Kategori ekleme ve güncelleme yapabilir", true),
            new YetkiTanim(YetkiKodlari.KurumUrunYetkilendirme, "urunler", "Kurum urun yetkileri goruntule", "Kurum bazli urun izinlerini görüntüleyebilir", false),
            new YetkiTanim(YetkiKodlari.KurumUrunYetkilendirmeYaz, "urunler", "Kurum urun yetkileri yaz", "Kurum bazli urun izinlerini düzenleyebilir", true),

            new YetkiTanim(YetkiKodlari.PersonellerGoruntule, "personeller", "Personeller görüntüle", "Personel listesi ve detaylarını görebilir", false),
            new YetkiTanim(YetkiKodlari.PersonellerYaz, "personeller", "Personeller yaz", "Personel hesabı ekleyip güncelleyebilir", false),
            new YetkiTanim(YetkiKodlari.PersonellerYonet, "personeller", "Personeller yönet", "Personel modülünde tüm hesap aksiyonlarını kullanabilir", false),
            new YetkiTanim(YetkiKodlari.PersonelRolYonet, "personeller", "Personel rol yönet", "Personellere rol atayıp kaldırabilir", true),
            new YetkiTanim(YetkiKodlari.PersonelSifreYonet, "personeller", "Personel sifre yonet", "Alt personelin sifresini sifirlayabilir (ilk giris veya admin sifirlama sonrasi degisiklik zorunlu)", true),

            new YetkiTanim(YetkiKodlari.RollerGoruntule, "roller", "Rolleri görüntüle", "Rol merkezi ve rol detaylarını görebilir", false),
            new YetkiTanim(YetkiKodlari.RollerYonet, "roller", "Rolleri yönet", "Rol oluşturma, güncelleme ve izin düzenleme işlemlerini yapabilir", true),

            new YetkiTanim(YetkiKodlari.OgrenciYonetimi, "ogrenciler", "Öğrenciler görüntüle", "Öğrenci listesi ve detaylarını görebilir", false),
            new YetkiTanim(YetkiKodlari.OgrenciYonetimiYaz, "ogrenciler", "Öğrenciler yaz", "Öğrenci ile ilgili düzenleme aksiyonlarını yapabilir", false),

            new YetkiTanim(YetkiKodlari.OdemeYonetimi, "odemeler", "Ödemeler görüntüle", "Sipariş ve ödeme kayıtlarını görebilir", false),
            new YetkiTanim(YetkiKodlari.OdemeYonetimiYaz, "odemeler", "Ödemeler yaz", "Ödeme kayıtlarında işlem yapabilir", false),

            new YetkiTanim(YetkiKodlari.KuponlarGoruntule, "kuponlar", "Kuponlar görüntüle", "İndirim kuponlarını listeleyebilir", false),
            new YetkiTanim(YetkiKodlari.KuponlarYaz, "kuponlar", "Kuponlar yaz", "Kupon oluşturup düzenleyebilir", false),
            new YetkiTanim(YetkiKodlari.KuponlarYonet, "kuponlar", "Kuponlar yönet", "Kupon silebilir ve tam yönetim yapabilir", true),

            new YetkiTanim(YetkiKodlari.IlanOnayGoruntule, "ilanOnay", "İlan onayları görüntüle", "Bekleyen ilan onaylarını listeleyebilir", false),
            new YetkiTanim(YetkiKodlari.IlanOnayOnayla, "ilanOnay", "İlan onayla", "Bekleyen ilanları onaylayabilir", true),
            new YetkiTanim(YetkiKodlari.IlanOnayRed, "ilanOnay", "İlan reddet", "Bekleyen ilanları reddedebilir", true),

            new YetkiTanim(YetkiKodlari.SliderYonetimGoruntule, "sliderYonetim", "Slider görüntüle", "Tüm slider kampanyalarını listeleyebilir", false),
            new YetkiTanim(YetkiKodlari.SliderYonetimYaz, "sliderYonetim", "Slider oluştur", "Personel olarak yeni slider ekleyebilir/düzenleyebilir/silebilir", true),
            new YetkiTanim(YetkiKodlari.SliderYonetimOnayla, "sliderYonetim", "Slider onayla", "Kurum slider taleplerini onaylayıp reddedebilir", true),

            new YetkiTanim(YetkiKodlari.AcikArtirmalarGoruntule, "acikArtirmalar", "Açık artırmaları görüntüle", "Açık artırma listesi ve detayını görebilir", false),
            new YetkiTanim(YetkiKodlari.AcikArtirmalarYonet, "acikArtirmalar", "Açık artırmaları yönet", "Kazanan ve iade işlemlerini yönetebilir", true),

            new YetkiTanim(YetkiKodlari.DestekYonetimi, "destek", "Destek görüntüle", "Destek merkezini görebilir", false),
            new YetkiTanim(YetkiKodlari.DestekYonetimiYaz, "destek", "Destek yaz", "Destek talebi açıp cevaplayabilir", false),
            new YetkiTanim(YetkiKodlari.DestekYonetimiYonet, "destek", "Destek yönet", "Destek kayıtlarını atayıp kapatabilir", false),

            new YetkiTanim(YetkiKodlari.GeriBildirimGoruntule, "geriBildirim", "Geri bildirim görüntüle", "Kullanıcı geri bildirim listesini ve detayını görebilir", false),
            new YetkiTanim(YetkiKodlari.GeriBildirimYaz, "geriBildirim", "Geri bildirim yaz", "Geri bildirim notu ve cevap ekleyebilir", false),
            new YetkiTanim(YetkiKodlari.GeriBildirimYonet, "geriBildirim", "Geri bildirim yönet", "Atama, durum ve öncelik yönetimi yapabilir", true)
        };

        public static readonly IReadOnlyList<string> TumYetkiKodlari = Yetkiler.Select(x => x.Kod).ToList();

        public static IReadOnlyList<YetkiTanim> GetYetkilerByModul(string modulKod)
        {
            return Yetkiler.Where(x => x.ModulKod == modulKod).ToList();
        }

        public sealed class PanelModulTanim
        {
            public PanelModulTanim(string kod, string ad, string aciklama, int sira)
            {
                Kod = kod;
                Ad = ad;
                Aciklama = aciklama;
                Sira = sira;
            }

            public string Kod { get; private set; }
            public string Ad { get; private set; }
            public string Aciklama { get; private set; }
            public int Sira { get; private set; }
        }

        public sealed class YetkiTanim
        {
            public YetkiTanim(string kod, string modulKod, string ad, string aciklama, bool ozelAksiyon)
            {
                Kod = kod;
                ModulKod = modulKod;
                Ad = ad;
                Aciklama = aciklama;
                OzelAksiyon = ozelAksiyon;
            }

            public string Kod { get; private set; }
            public string ModulKod { get; private set; }
            public string Ad { get; private set; }
            public string Aciklama { get; private set; }
            public bool OzelAksiyon { get; private set; }
        }
    }
}
