# Personel Yetki Matrisi (Faz-1)

## Rol -> Yetki -> Erişim

| Rol Kodu | Yetki Kodları | Erişebildiği Modüller |
|---|---|---|
| `admin` | Tümü | Tüm personel ekranları ve işlemleri |
| `kurum_onay` | `DashboardGoruntule`, `KurumBasvuruOnay` | Başvurular ekranı, kurum başvuru onay/red |
| `kurs_onay` | `DashboardGoruntule`, `KursYayinOnay` | Kurslar, Kurs Onayları |
| `personel_yonetim` | `DashboardGoruntule`, `PersonelYonetimi` | Personeller, Personel Detay, rol atama/kaldırma |
| `kurum_yonetim` | `DashboardGoruntule`, `KurumYonetimi` | Kurumlar, Kurum Detay, kurum notu |
| `ogrenci_yonetim` | `DashboardGoruntule`, `OgrenciYonetimi` | Öğrenciler, Öğrenci Detay |
| `odeme_yonetim` | `DashboardGoruntule`, `OdemeYonetimi` | Ödemeler, Ödeme Detay |
| `destek_temsilci` | `DashboardGoruntule`, `DestekYonetimi` | Destek talepleri |

## Notlar

- Admin kullanıcı (`Rol=3`) uygulama seviyesinde tüm yetkilere sahiptir.
- Personel (`Rol=2`) için yetkiler `KullaniciRol -> RolYetki` (ve uyumluluk için `PersonelYetki`) birleşimi ile hesaplanır.
- Menü görünürlüğü ve action erişimi yetki bazlıdır.
