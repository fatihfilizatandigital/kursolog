# Faz-1 Kabul Testleri (Personel/Admin)

## 1) Admin tam yetki testi
- `admin@kursolog.com` ile `Personel/Giris` yapılır.
- Menüde tüm modüller görünür: Başvurular, Kurumlar, Kurslar, Kurs Onayları, Personeller, Öğrenciler, Ödemeler, Destek.
- Her modülde en az bir kayıt açılabilir/güncellenebilir.

## 2) Personel rol kombinasyon testi
- En az 3 farklı personel rol kombinasyonu denenir:
  1. Sadece `kurum_onay`
  2. `kurs_onay + kurum_yonetim`
  3. `odeme_yonetim + destek_temsilci`
- Her kullanıcıda sadece yetkili menülerin görünmesi beklenir.

## 3) Yetkisiz erişim testi
- Yetkisi olmayan kullanıcı ilgili URL’ye doğrudan gider.
- Sonuç: 403 veya girişe yönlendirme.
- Kritik action’lar (onay, rol atama, ödeme ekranı) sunucu tarafında da engellenir.

## 4) Kurs yayın onayı testi
- Kurum panelinden yeni kurs eklenir.
- `Kurs.Aktif = 0` olmalı.
- `KursYayinOnayi` tablosunda bekleyen kayıt oluşmalı.
- Personel onayı sonrası `Kurs.Aktif = 1` olmalı.

## 5) Kurum notları testi
- Kurum detayında not eklenir.
- `KurumDenetimNotu` tablosunda kayıt oluşur ve listede görünür.

## 6) Öğrenci/Ödeme görünürlük testi
- Öğrenci detayında kurs kayıtları listelenir.
- Ödeme ekranında sipariş + kalem detayları görüntülenir.
