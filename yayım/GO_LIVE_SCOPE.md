# Kursolog Go-Live Scope (Commerce v1)

Bu dokuman ilk canli surum kapsamini ve cikis kriterlerini dondurur.

## Kapsama Dahil (v1)

- Ogrenci ve kurum giris/kayit akislarinin calismasi
- Kurs listeleme ve kurs detay sayfasi
- Kurum panelinde kurs ekleme (kapak + galeri + kategori secimi)
- Sepet yonetimi (ekle/cikar/listele)
- Odeme tamamlama (v1: test odemesi/simulasyon)
- Siparis olusturma ve siparis kalem kaydi
- Satin alinmis kursun OgrenciKurs tablosuna aktarilmasi
- Ogrencinin "Kurslarim" ekraninda satin aldigi kurslari gormesi
- Personel panelinde kurum basvuru onay/red ve kurs listeleme

## Kapsam Disi (v1 Sonrasi)

- Gercek payment gateway entegrasyonu (3D secure, webhook)
- Sertifika olusturma/indirme
- Gelismis arama/filtreleme ve tavsiye motoru
- Kurum tarafinda kurs duzenleme/silme
- Gelismis raporlama ve yonetim dashboardu

## Go-Live Kabul Kriterleri

- Kritik hata (P1) yok
- Tum zorunlu akislar smoke testten geciyor:
  - Kayit/Giris
  - Kurs detay + sepete ekleme
  - Sepet -> odeme -> siparis
  - Ogrenci Kurslarim erisimi
  - Personel onay/red
- Upload guvenligi kontrolu aktif (uzanti/mime/limit)
- Uygulama debug kapali ve custom error canliya uygun
- DB yedegi alinmis ve rollback adimlari hazir
- Production health-check endpointleri/URL'leri dogrulandi

## Surum Notu Kurali

Canliya alinacak her deploy icin:

1. Dahil edilen ozellikler
2. Bilinen sinirlar
3. Rollback notu
4. Veri tabani migration listesi

