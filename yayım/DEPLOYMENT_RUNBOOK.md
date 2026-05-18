# Kursolog Deployment Runbook (Staging -> Production)

Bu dokuman canliya gecis sirasini, rollback ve smoke test adimlarini tanimlar.

## 1) Staging Hazirlik

1. Production ile ayni IIS surumu ve app pool ayarlari kullanilir.
2. Ayrı staging veritabani olusturulur.
3. Son migration scriptleri staging DB'ye uygulanir.
4. Publish (Release) staging'e alinir.
5. Smoke testler tamamlanir (`Deploy/smoke-test.ps1`).

## 2) Production Cutover Oncesi

1. Bakim penceresi aciklanir.
2. Production DB tam yedek alinir (`Deploy/backup-db.sql`).
3. Uygulama read-only moda alinabilir (opsiyonel).
4. Gerekli migration scriptleri sirali sekilde uygulanir.
5. Release publish production ortama aktarilir.

## 3) Production Sonrasi Dogrulama

1. Ana sayfa aciliyor mu
2. Login/Kayit akisi
3. Kurum kurs ekleme
4. Sepete ekleme
5. Odeme tamamla
6. Ogrenci Kurslarim
7. Personel giris ve basvuru onay

## 4) Rollback Plani

- Kritik hata durumunda:
  1. Uygulama onceki build'e geri don
  2. Gerekirse DB restore islemi uygula (`Deploy/rollback-db.sql`)
  3. Health-check + smoke test tekrar calistir

## 5) Operasyon Notlari (Ilk 72 Saat)

- IIS loglari ve SQL hata kayitlari saatlik kontrol edilir.
- Odeme/siparis tablolarinda hata oranlari takip edilir.
- Kritik hata durumunda rollback kriteri:
  - Odeme akisi bozulduysa hemen rollback
  - Kimlik dogrulama bozulduysa hemen rollback

