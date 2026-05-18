# -*- coding: utf-8 -*-
"""Turkish UI text: ASCII -> proper Turkish letters. Protects Razor/code fragments."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

# Sorted by length descending (applied in order)
PHRASES: list[tuple[str, str]] = sorted(
    [
        ("Acik artirma paneli", "Açık artırma paneli"),
        ("Acik artirmalar", "Açık artırmalar"),
        ("Acik artirma", "Açık artırma"),
        ("Buyume merkezi", "Büyüme merkezi"),
        ("buyume merkezi", "büyüme merkezi"),
        ("Ilan yonetimi", "İlan yönetimi"),
        ("Ilk ilani ekle", "İlk ilanı ekle"),
        ("Taslaklari kontrol et", "Taslakları kontrol et"),
        ("Tum ilanlar", "Tüm ilanlar"),
        ("Tum kurslara", "Tüm kurslara"),
        ("Tum kurumlar", "Tüm kurumlar"),
        ("Tum haklari saklidir", "Tüm hakları saklıdır"),
        ("Siteye don", "Siteye dön"),
        ("Cikis yap", "Çıkış yap"),
        ("Gecmis ilanlar", "Geçmiş ilanlar"),
        ("Ilanlara git", "İlanlara git"),
        ("Muzayede paneli", "Müzayede paneli"),
        ("Konusmayi ac", "Konuşmayı aç"),
        ("Talep ac", "Talep aç"),
        ("Kurs gorseli", "Kurs görseli"),
        ("Onizleme (yeni sekme)", "Önizleme (yeni sekme)"),
        ("Ziyaretcilerin", "Ziyaretçilerin"),
        ("ziyaretcilerin", "ziyaretçilerin"),
        ("Herkese acik", "Herkese açık"),
        ("herkese acik", "herkese açık"),
        ("On odeme", "Ön ödeme"),
        ("on odeme", "ön ödeme"),
        ("Son donem", "Son dönem"),
        ("Operasyonlarinizi", "Operasyonlarınızı"),
        ("operasyonlarinizi", "operasyonlarınızı"),
        ("Kurslarinizi", "Kurslarınızı"),
        ("kurslarinizi", "kurslarınızı"),
        ("Ilanlarinizi", "İlanlarınızı"),
        ("ilanlarinizi", "ilanlarınızı"),
        ("Ilanlarinizla", "İlanlarınızla"),
        ("ilanlarinizla", "ilanlarınızla"),
        ("Ilanlariniza", "İlanlarınıza"),
        ("ilanlariniza", "ilanlarınıza"),
        ("Ilanlariniz", "İlanlarınız"),
        ("ilanlariniz", "ilanlarınız"),
        ("Ogrencilerin", "Öğrencilerin"),
        ("ogrencilerin", "öğrencilerin"),
        ("Yanitlayin", "Yanıtlayın"),
        ("yanitlayin", "yanıtlayın"),
        ("Guncellendi", "Güncellendi"),
        ("guncellendi", "güncellendi"),
        ("Guncelleme", "Güncelleme"),
        ("guncelleme", "güncelleme"),
        ("Guncelle", "Güncelle"),
        ("guncelle", "güncelle"),
        ("Gorunumu", "Görünümü"),
        ("gorunumu", "görünümü"),
        ("Baslayabilirsiniz", "Başlayabilirsiniz"),
        ("baslayabilirsiniz", "başlayabilirsiniz"),
        ("Baslayin", "Başlayın"),
        ("baslayin", "başlayın"),
        ("Basla", "Başla"),
        ("basla", "başla"),
        ("Siparis", "Sipariş"),
        ("siparis", "sipariş"),
        ("Ucretsiz", "Ücretsiz"),
        ("ucretsiz", "ücretsiz"),
        ("Ozetleyin", "Özetleyin"),
        ("ozetleyin", "özetleyin"),
        ("Ozetleri", "Özetleri"),
        ("ozetleri", "özetleri"),
        ("Veritabaninda", "Veritabanında"),
        ("veritabaninda", "veritabanında"),
        ("Veritabani", "Veritabanı"),
        ("veritabani", "veritabanı"),
        ("Calistirdiktan", "Çalıştırdıktan"),
        ("calistirdiktan", "çalıştırdıktan"),
        ("Calistir", "Çalıştır"),
        ("calistir", "çalıştır"),
        ("Kolonlari", "Kolonları"),
        ("kolonlari", "kolonları"),
        ("Bulunamadi", "Bulunamadı"),
        ("bulunamadi", "bulunamadı"),
        ("Geldikce", "Geldikçe"),
        ("geldikce", "geldikçe"),
        ("Hakkinda", "Hakkında"),
        ("hakkinda", "hakkında"),
        ("Hesabiyla", "Hesabıyla"),
        ("hesabiyla", "hesabıyla"),
        ("Hesabi", "Hesabı"),
        ("hesabi", "hesabı"),
        ("Subeleriniz", "Şubeleriniz"),
        ("subeleriniz", "şubeleriniz"),
        ("Kurum alani", "Kurum alanı"),
        ("kurum alani", "kurum alanı"),
        ("Kurum Hesabi", "Kurum Hesabı"),
        ("Performansi incele", "Performansı incele"),
        ("performansi", "performansı"),
        ("Detayli incele", "Detaylı incele"),
        ("detayli", "detaylı"),
        ("Personel tarafinda", "Personel tarafında"),
        ("personel tarafinda", "personel tarafında"),
        ("Gunluk ucret", "Günlük ücret"),
        ("gunluk ucret", "günlük ücret"),
        ("onaylandiktan", "onaylandıktan"),
        ("Onaylandiktan", "Onaylandıktan"),
        ("tamamlanir", "tamamlanır"),
        ("Tamamlanir", "Tamamlanır"),
        ("henuz acilmadi", "henüz açılmadı"),
        ("Henuz acilmadi", "Henüz açılmadı"),
        ("Yeni ilan ekle", "Yeni ılan ekle"),
        ("Yeni ilan", "Yeni ılan"),
        ("Ilk ilan", "İlk ılan"),
        ("Ogrenciler", "Öğrenciler"),
        ("ogrenciler", "öğrenciler"),
        ("Ogrenci", "Öğrenci"),
        ("ogrenci", "öğrenci"),
        ("Urun-ilan", "Ürün-ılan"),
        ("Urun", "Ürün"),
        ("urun", "ürün"),
        ("Yonetim", "Yönetim"),
        ("yonetim", "yönetim"),
        ("Yonetebilirsiniz", "Yönetebilirsiniz"),
        ("yonetebilirsiniz", "yönetebilirsiniz"),
        ("Yonetin", "Yönetin"),
        ("yonetin", "yönetin"),
        ("Giris", "Giriş"),
        ("giris", "giriş"),
        ("Cikis", "Çıkış"),
        ("cikis", "çıkış"),
        ("Icin ", "İçin "),
        (" icin ", " için "),
        ("Ic ", "İç "),
        (" ic ", " iç "),
        ("Ile ", "İle "),
        ("Ilan", "İlan"),
        ("Ilk ", "İlk "),
        ("Tum ", "Tüm "),
        (" tum ", " tüm "),
        ("Henuz ", "Henüz "),
        (" henuz ", " henüz "),
        ("Gecmis", "Geçmiş"),
        ("gecmis", "geçmiş"),
        ("Hizli", "Hızlı"),
        ("hizli", "hızlı"),
        ("Kisayollar", "Kısayollar"),
        ("kisayollar", "kısayollar"),
        ("modulleri", "modülleri"),
        ("Modulleri", "Modülleri"),
        ("Menuler", "Menüler"),
        ("menuler", "menüler"),
        ("modulde", "modülde"),
        ("Modulde", "Modülde"),
        ("modullere", "modüllere"),
        ("Modullere", "Modüllere"),
        ("modulu", "modülü"),
        ("Modulu", "Modülü"),
        ("modul", "modül"),
        ("Modul", "Modül"),
        ("Kayitli", "Kayıtlı"),
        ("kayitli", "kayıtlı"),
        ("Kayit", "Kayıt"),
        ("kayit", "kayıt"),
        ("Tanimlar", "Tanımlar"),
        ("tanimlar", "tanımlar"),
        ("Ozel", "Özel"),
        ("ozel", "özel"),
        ("Ozet", "Özet"),
        ("ozet", "özet"),
        ("Ozeti", "Özeti"),
        ("ozeti", "özeti"),
        ("muzayede", "müzayede"),
        ("Muzayede", "Müzayede"),
        ("donem", "dönem"),
        ("Donem", "Dönem"),
        ("Gorsel", "Görsel"),
        ("gorsel", "görsel"),
        ("gorseli", "görseli"),
        ("Onizleme", "Önizleme"),
        ("onizleme", "önizleme"),
        ("Ziyaretci", "Ziyaretçi"),
        ("ziyaretci", "ziyaretçi"),
        ("Ipucu", "İpucu"),
        ("Guven", "Güven"),
        ("guven", "güven"),
        ("Baglanti", "Bağlantı"),
        ("baglanti", "bağlantı"),
        ("Bagimsiz", "Bağımsız"),
        ("bagimsiz", "bağımsız"),
        ("Duzenle", "Düzenle"),
        ("duzenle", "düzenle"),
        ("Duzenli", "Düzenli"),
        ("duzenli", "düzenli"),
        ("Duzen", "Düzen"),
        ("Acik ", "Açık "),
        (" acik ", " açık "),
        ("Satis", "Satış"),
        ("satis", "satış"),
        ("Ucret", "Ücret"),
        ("ucret", "ücret"),
        ("Gunluk", "Günlük"),
        ("gunluk", "günlük"),
        ("Semayi", "Şemayı"),
        ("sema", "şema"),
        ("Sema", "Şema"),
        ("Sinirli", "Sınırlı"),
        ("sinirli", "sınırlı"),
        ("Tablolari", "Tabloları"),
        ("tablolari", "tabloları"),
        ("Betigi", "Betiği"),
        ("betigi", "betiği"),
        ("Yanit", "Yanıt"),
        ("yanit", "yanıt"),
        ("Dogrulama", "Doğrulama"),
        ("dogrulama", "doğrulama"),
        ("Dogrula", "Doğrula"),
        ("dogrula", "doğrula"),
        ("Islem", "İşlem"),
        ("islem", "işlem"),
        ("Islemler", "İşlemler"),
        ("islemler", "işlemler"),
        ("Sifre", "Şifre"),
        ("sifre", "şifre"),
        ("Sifremi", "Şifremi"),
        ("sifremi", "şifremi"),
        ("Odeme", "Ödeme"),
        ("odeme", "ödeme"),
        ("Odemeler", "Ödemeler"),
        ("odemeler", "ödemeler"),
        ("Odendi", "Ödendi"),
        ("odendi", "ödendi"),
        ("Basvuru", "Başvuru"),
        ("basvuru", "başvuru"),
        ("Basarili", "Başarılı"),
        ("basarili", "başarılı"),
        ("Basarisiz", "Başarısız"),
        ("basarisiz", "başarısız"),
        ("Iptal", "İptal"),
        ("iptal", "iptal"),
        ("Cikti", "Çıktı"),
        ("cikti", "çıktı"),
        ("Cuzdan", "Cüzdan"),
        ("cuzdan", "cüzdan"),
        ("Olusturulmus", "Oluşturulmuş"),
        ("olusturulmus", "oluşturulmuş"),
        ("Olusturulan", "Oluşturulan"),
        ("olusturulan", "oluşturulan"),
        ("Olusturuldu", "Oluşturuldu"),
        ("olusturuldu", "oluşturuldu"),
        ("Olusturma", "Oluşturma"),
        ("olusturma", "oluşturma"),
        ("Olusturunuz", "Oluşturunuz"),
        ("olusturunuz", "oluşturunuz"),
        ("Olusturun", "Oluşturun"),
        ("olusturun", "oluşturun"),
        ("Olustur", "Oluştur"),
        ("olustur", "oluştur"),
        ("Gosterilecek", "Gösterilecek"),
        ("gosterilecek", "gösterilecek"),
        ("Gosterilir", "Gösterilir"),
        ("gosterilir", "gösterilir"),
        ("Gosterim", "Gösterim"),
        ("gosterim", "gösterim"),
        ("Goster", "Göster"),
        ("goster", "göster"),
        ("Goruntuler", "Görüntüler"),
        ("goruntuler", "görüntüler"),
        ("Goruntusu", "Görüntüsü"),
        ("goruntusu", "görüntüsü"),
        ("Goruntu", "Görüntü"),
        ("goruntu", "görüntü"),
        ("Secenekleri", "Seçenekleri"),
        ("secenekleri", "seçenekleri"),
        ("Secenek", "Seçenek"),
        ("secenek", "seçenek"),
        ("Seciniz", "Seçiniz"),
        ("seciniz", "seçiniz"),
        ("Secili", "Seçili"),
        ("secili", "seçili"),
        ("Secim", "Seçim"),
        ("secim", "seçim"),
        ("Secin", "Seçin"),
        ("secin", "seçin"),
        ("Sonuclar", "Sonuçlar"),
        ("sonuclar", "sonuçlar"),
        ("Sonuc", "Sonuç"),
        ("sonuc", "sonuç"),
        ("Listesindeki", "Listesindeki"),
        ("Listesinden", "Listesinden"),
        ("Listesini", "Listesini"),
        ("Listesine", "Listesine"),
        ("Listesinde", "Listesinde"),
        ("Listesi", "Listesi"),
        ("Satirlari", "Satırları"),
        ("satirlari", "satırları"),
        ("Satir ", "Satır "),
        ("satir ", "satır "),
        ("Kaldir", "Kaldır"),
        ("kaldir", "kaldır"),
        ("Kaldi", "Kaldı"),
        ("kaldi", "kaldı"),
        ("Kalici", "Kalıcı"),
        ("kalici", "kalıcı"),
        ("Tanitim", "Tanıtım"),
        ("tanitim", "tanıtım"),
        ("Kisa ", "Kısa "),
        ("kisa ", "kısa "),
        ("Icerigi", "İçeriği"),
        ("icerigi", "içeriği"),
        ("Icerik", "İçerik"),
        ("icerik", "içerik"),
        ("Icinde", "İçinde"),
        ("icinde", "içinde"),
        ("Sayfanizi", "Sayfanızı"),
        ("sayfanizi", "sayfanızı"),
        ("Sayfaniz", "Sayfanız"),
        ("sayfaniz", "sayfanız"),
        ("Sayfasi", "Sayfası"),
        ("sayfasi", "sayfası"),
        ("Sayfayi", "Sayfayı"),
        ("sayfayi", "sayfayı"),
        ("Sayfada", "Sayfada"),
        ("sayfada", "sayfada"),
        ("Asagidaki", "Aşağıdaki"),
        ("asagidaki", "aşağıdaki"),
        ("Asagidan", "Aşağıdan"),
        ("asagidan", "aşağıdan"),
        ("Asagi", "Aşağı"),
        ("asagi", "aşağı"),
        ("Hos geldiniz", "Hoş geldiniz"),
        ("hos geldiniz", "hoş geldiniz"),
        ("Donus bekleyen", "Dönüş bekleyen"),
        ("donus", "dönüş"),
        ("Donus", "Dönüş"),
        ("Iletilerini", "İletilerini"),
        ("iletilerini", "iletilerini"),
        ("Iletisim", "İletişim"),
        ("iletisim", "iletişim"),
        ("Yayinlandi", "Yayınlandı"),
        ("yayinlandi", "yayınlandı"),
        ("Yayinlarda", "Yayınlarda"),
        ("yayinlarda", "yayınlarda"),
        ("Yayindaki", "Yayındaki"),
        ("yayindaki", "yayındaki"),
        ("Yayinda", "Yayında"),
        ("yayinda", "yayında"),
        ("Yayin", "Yayın"),
        ("yayin", "yayın"),
        ("Biraktigi", "Bıraktığı"),
        ("biraktigi", "bıraktığı"),
        ("Birak", "Bırak"),
        ("birak", "bırak"),
        ("Filtreleyip", "Filtreleyip"),
        ("filtreleyip", "filtreleyip"),
        ("Tek ekrandan", "Tek ekrandan"),
        ("tek ekrandan", "tek ekrandan"),
        ("Tek noktadan", "Tek noktadan"),
        ("tek noktadan", "tek noktadan"),
        ("Yenileyin", "Yenileyin"),
        ("yenileyin", "yenileyin"),
        ("Uyguladiginiz", "Uyguladığınız"),
        ("uyguladiginiz", "uyguladığınız"),
        ("Uyguladiktan", "Uyguladıktan"),
        ("uyguladiktan", "uyguladıktan"),
        ("Uygula", "Uygula"),
        ("Yakinda", "Yakında"),
        ("yakinda", "yakında"),
        ("acilmadi", "açılmadı"),
        ("Acilmadi", "Açılmadı"),
        ("araligi", "aralığı"),
        ("Araligi", "Aralığı"),
        ("reddedilen", "reddedilen"),
        ("Reddedilen", "Reddedilen"),
        ("onaylandi", "onaylandı"),
        ("Onaylandi", "Onaylandı"),
        ("acildi", "açıldı"),
        ("Acildi", "Açıldı"),
        ("acildiktan", "açıldıktan"),
        ("Acildiktan", "Açıldıktan"),
        ("Sunucuda", "Sunucuda"),
        ("sunucuda", "sunucuda"),
        ("Yayin ", "Yayın "),
        ("yayin ", "yayın "),
    ],
    key=lambda x: -len(x[0]),
)


def _scan_string(s: str, i: int) -> tuple[str, int]:
    """Return (content including quotes), index after closing quote. Handles "" in verbatim."""
    q = s[i]
    if q not in '"\'':
        return "", i
    if q == '"' and i + 1 < len(s) and s[i + 1] == '"':
        j = i + 2
        while j + 1 < len(s):
            if s[j : j + 2] == '""':
                j += 2
                continue
            if s[j] == '"':
                return s[i : j + 1], j + 1
            j += 1
        return s[i:], len(s)
    j = i + 1
    esc = False
    while j < len(s):
        if esc:
            esc = False
            j += 1
            continue
        if s[j] == "\\":
            esc = True
            j += 1
            continue
        if s[j] == q:
            return s[i : j + 1], j + 1
        j += 1
    return s[i:], len(s)


def protect_balanced_call(s: str, start_idx: int, open_ch: str, close_ch: str) -> tuple[str, int] | None:
    """If s[start_idx]==open_ch, return (segment, end_exclusive)."""
    if start_idx >= len(s) or s[start_idx] != open_ch:
        return None
    depth = 0
    i = start_idx
    in_str: str | None = None
    esc = False
    while i < len(s):
        c = s[i]
        if in_str:
            if in_str == '"':
                if not esc and c == '"':
                    if i + 1 < len(s) and s[i + 1] == '"':
                        i += 2
                        continue
                    in_str = None
                    i += 1
                    continue
            elif in_str == "'":
                if not esc and c == "'":
                    in_str = None
                    i += 1
                    continue
            esc = c == "\\" and in_str != '"'
            i += 1
            continue
        if c in '"\'':
            in_str = c
            if c == '"' and i + 1 < len(s) and s[i + 1] == '"':
                chunk, ni = _scan_string(s, i)
                i = ni
                continue
            i += 1
            continue
        if c == open_ch:
            depth += 1
        elif c == close_ch:
            depth -= 1
            i += 1
            if depth == 0:
                return s[start_idx:i], i
            continue
        i += 1
    return None


def protect_regions(text: str) -> tuple[str, list[str]]:
    vault: list[str] = []

    def vault_push(seg: str) -> str:
        vault.append(seg)
        return f"\x00V{len(vault)-1}\x00"

    out: list[str] = []
    i = 0
    n = len(text)
    while i < n:
        if text.startswith("ogrenci-", i):
            out.append(vault_push("ogrenci-"))
            i += len("ogrenci-")
            continue
        if i + 1 < n and text[i] == "@" and text[i + 1] == '"':
            seg, ni = _scan_string(text, i + 1)
            out.append(vault_push("@" + seg))
            i = ni
            continue
        for marker in ("Url.Action", "Url.RouteUrl", "Html.BeginForm", "Ajax.BeginForm", "RedirectToAction"):
            if text.startswith(marker, i) and i + len(marker) < n and text[i + len(marker)] == "(":
                res = protect_balanced_call(text, i + len(marker), "(", ")")
                if res is not None:
                    call, ni = res
                    full = text[i : i + len(marker)] + call
                    out.append(vault_push(full))
                    i = i + len(marker) + len(call)
                    break
        else:
            if i < n and text[i] == "@" and i + 1 < n and text[i + 1] not in "@{":
                if text[i + 1] == "(":
                    res = protect_balanced_call(text, i + 1, "(", ")")
                    if res is not None:
                        call, ni = res
                        out.append(vault_push(text[i:ni]))
                        i = ni
                        continue
                if text[i + 1] == "{":
                    res = protect_balanced_call(text, i + 1, "{", "}")
                    if res is not None:
                        call, ni = res
                        out.append(vault_push(text[i:ni]))
                        i = ni
                        continue
                j = i + 1
                while j < n and (text[j].isalnum() or text[j] == "_"):
                    j += 1
                out.append(vault_push(text[i:j]))
                i = j
                continue
            out.append(text[i])
            i += 1
            continue
        continue
    return "".join(out), vault


def restore_regions(text: str, vault: list[str]) -> str:
    for idx, seg in enumerate(vault):
        text = text.replace(f"\x00V{idx}\x00", seg)
    return text


def turkify_plain(s: str) -> str:
    for a, b in PHRASES:
        s = s.replace(a, b)
    # Latin i in standalone Turkish "ilan"
    s = re.sub(
        r"(?<![A-Za-z0-9_ğüşıöçĞÜŞİÖÇ])ilan(?![A-Za-z0-9_ğüşıöçĞÜŞİÖÇ])",
        "ılan",
        s,
    )
    s = s.replace("İİlan", "İlan")
    s = s.replace("İılan", "İlan")
    return s


def process_cshtml(path: Path) -> bool:
    raw = path.read_text(encoding="utf-8")
    prot, vault = protect_regions(raw)
    new = turkify_plain(prot)
    new = restore_regions(new, vault)
    if new != raw:
        path.write_text(new, encoding="utf-8")
        return True
    return False


CTRL_HINT = re.compile(
    r"(ViewBag\.|TempData\[|ModelState\.AddModelError|return Content\(|Json\(|new\s+SelectListItem)",
    re.I,
)


def process_cs_controller(path: Path) -> bool:
    raw = path.read_text(encoding="utf-8")
    lines = raw.splitlines(keepends=True)
    out: list[str] = []
    changed = False
    for line in lines:
        if '"' not in line or not CTRL_HINT.search(line):
            out.append(line)
            continue
        prot, vault = protect_regions(line)
        nl = turkify_plain(prot)
        nl = restore_regions(nl, vault)
        if nl != line:
            changed = True
        out.append(nl)
    if changed:
        path.write_text("".join(out), encoding="utf-8")
    return changed


def main() -> int:
    n = 0
    for p in (ROOT / "Views").rglob("*.cshtml"):
        if process_cshtml(p):
            print("OK", p.relative_to(ROOT))
            n += 1
    for p in (ROOT / "Controllers").glob("*.cs"):
        if process_cs_controller(p):
            print("OK", p.relative_to(ROOT))
            n += 1
    print("Files changed:", n)
    return 0


if __name__ == "__main__":
    sys.exit(main())
