# Security and Secrets (Production)

Bu dokuman production ortami icin zorunlu guvenlik notlarini icerir.

## 1) Secrets yonetimi

- Veritabani baglantisi dosyada tutulmamalidir.
- Uygulama `KURSOLOG_DB_CONN` environment variable degerini once okumayi destekler.
- IIS App Pool veya server-level environment variable olarak tanimlayin.

Ornek:

`KURSOLOG_DB_CONN=Server=...;Database=Kursolog;User Id=...;Password=...;Encrypt=True;TrustServerCertificate=False;`

## 2) Web.config canli ayarlari

- `debug=false`
- `customErrors=RemoteOnly` (release transform ile `On`)
- `httpOnlyCookies=true`
- `sameSite=Lax` (ihtiyaca gore Strict)

## 3) CSP ve script politikasi

- Inline script kullanimi azaltildi.
- Ortak header dropdown script'i harici dosyaya tasindi: `Scripts/header-user-dropdown.js`.
- CSP'de `unsafe-eval` kullanilmamali.

## 4) Upload guvenligi

- Uzanti kontrolu: jpg/jpeg/png/gif
- MIME kontrolu
- Boyut limiti: 5MB
- Dosya adlari GUID ile uretilir

## 5) Release checklist

1. `Web.Release.config` icinde placeholder connection string degerlerini guncelle
2. SSL sertifikasi ve `requireSSL=true` dogrula
3. Uygulama pool identity'nin upload klasoru yazma iznini dogrula
4. Production smoke testlerini tamamla

