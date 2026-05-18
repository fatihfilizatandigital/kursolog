-- ============================================================
-- Kursolog Veritabanı - Sıfırdan Tablo Yapısı
-- Veritabanı: Kursolog (Test)
-- Sunucu: mssql02.trwww.com
-- ============================================================
-- Çalıştırmadan önce: USE Kursolog; ile doğru veritabanını seçin.
-- SSMS'te bu script'i Kursolog veritabanında çalıştırın.
-- ============================================================

USE [Kursolog];
GO

-- ============================================================
-- ADIM 1: Mevcut tabloları temizle (FK sırasına göre child -> parent)
-- ============================================================

IF OBJECT_ID(N'dbo.SepetKalem', N'U') IS NOT NULL DROP TABLE dbo.SepetKalem;
IF OBJECT_ID(N'dbo.Sepet', N'U') IS NOT NULL DROP TABLE dbo.Sepet;
IF OBJECT_ID(N'dbo.SiparisKalem', N'U') IS NOT NULL DROP TABLE dbo.SiparisKalem;
IF OBJECT_ID(N'dbo.OgrenciKurs', N'U') IS NOT NULL DROP TABLE dbo.OgrenciKurs;
IF OBJECT_ID(N'dbo.Sertifika', N'U') IS NOT NULL DROP TABLE dbo.Sertifika;
IF OBJECT_ID(N'dbo.KursDegerlendirme', N'U') IS NOT NULL DROP TABLE dbo.KursDegerlendirme;
IF OBJECT_ID(N'dbo.KursMufredat', N'U') IS NOT NULL DROP TABLE dbo.KursMufredat;
IF OBJECT_ID(N'dbo.KursGorsel', N'U') IS NOT NULL DROP TABLE dbo.KursGorsel;
IF OBJECT_ID(N'dbo.KursKategori', N'U') IS NOT NULL DROP TABLE dbo.KursKategori;
IF OBJECT_ID(N'dbo.Siparis', N'U') IS NOT NULL DROP TABLE dbo.Siparis;
IF OBJECT_ID(N'dbo.Kurs', N'U') IS NOT NULL DROP TABLE dbo.Kurs;
IF OBJECT_ID(N'dbo.PersonelYetki', N'U') IS NOT NULL DROP TABLE dbo.PersonelYetki;
IF OBJECT_ID(N'dbo.Kullanici', N'U') IS NOT NULL DROP TABLE dbo.Kullanici;
IF OBJECT_ID(N'dbo.Kategori', N'U') IS NOT NULL DROP TABLE dbo.Kategori;
IF OBJECT_ID(N'dbo.Kurum', N'U') IS NOT NULL DROP TABLE dbo.Kurum;
GO

-- ============================================================
-- ADIM 2: Tabloları oluştur
-- ============================================================

-- Kurum (Kurum Başvurusu, Yönetim Paneli onaylama; başvuruda şifre alınır)
CREATE TABLE dbo.Kurum (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Ad              NVARCHAR(200) NOT NULL,
    VergiNo         NVARCHAR(20) NULL,
    Email           NVARCHAR(256) NOT NULL,
    Telefon         NVARCHAR(30) NULL,
    Adres           NVARCHAR(500) NULL,
    Aciklama        NVARCHAR(MAX) NULL,
    OnayDurumu      TINYINT NOT NULL DEFAULT 0,  -- 0=Beklemede, 1=Onaylandı, 2=Reddedildi
    BasvuruTarihi   DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    GuncellemeTarihi DATETIME2 NULL,
    SifreHash       NVARCHAR(256) NULL
);
GO

-- Kategori (Sidebar - hiyerarşik: üst kategori / alt kategori)
CREATE TABLE dbo.Kategori (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Ad              NVARCHAR(100) NOT NULL,
    UstKategoriId   INT NULL,
    Sira            INT NOT NULL DEFAULT 0,
    CONSTRAINT FK_Kategori_Ust FOREIGN KEY (UstKategoriId) REFERENCES dbo.Kategori(Id)
);
GO

-- Kullanıcı (Öğrenci, Kurum, Personel, Admin)
CREATE TABLE dbo.Kullanici (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Email           NVARCHAR(256) NOT NULL UNIQUE,
    SifreHash       NVARCHAR(256) NOT NULL,
    Ad              NVARCHAR(100) NOT NULL,
    Soyad           NVARCHAR(100) NOT NULL,
    Telefon         NVARCHAR(30) NULL,
    Rol             TINYINT NOT NULL DEFAULT 0,  -- 0=Öğrenci, 1=Kurum, 2=Personel, 3=Admin
    KurumId         INT NULL,
    UstKullaniciId  INT NULL,
    Aktif           BIT NOT NULL DEFAULT 1,
    KayitTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    SonGirisTarihi  DATETIME2 NULL,
    CONSTRAINT FK_Kullanici_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
    CONSTRAINT FK_Kullanici_UstKullanici FOREIGN KEY (UstKullaniciId) REFERENCES dbo.Kullanici(Id)
);
GO

CREATE INDEX IX_Kullanici_Email ON dbo.Kullanici(Email);
CREATE INDEX IX_Kullanici_KurumId ON dbo.Kullanici(KurumId);
CREATE INDEX IX_Kullanici_Rol ON dbo.Kullanici(Rol);
CREATE INDEX IX_Kullanici_UstKullaniciId ON dbo.Kullanici(UstKullaniciId);
GO

-- Kurs (Kurs Keşif, Detay, Popüler/Önerilen)
CREATE TABLE dbo.Kurs (
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Ad                  NVARCHAR(300) NOT NULL,
    KisaAciklama        NVARCHAR(500) NULL,
    Aciklama            NVARCHAR(MAX) NULL,
    Fiyat               DECIMAL(18,2) NOT NULL,
    IndirimliFiyat      DECIMAL(18,2) NULL,
    KategoriId          INT NOT NULL,
    KurumId             INT NOT NULL,
    OlusturanKullaniciId INT NULL,
    Online              BIT NOT NULL DEFAULT 1,
    OrtalamaPuan        DECIMAL(3,2) NULL,
    DegerlendirmeSayisi INT NOT NULL DEFAULT 0,
    Goruntulenme        INT NOT NULL DEFAULT 0,
    Aktif               BIT NOT NULL DEFAULT 1,
    OlusturmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    GuncellemeTarihi    DATETIME2 NULL,
    KapakGorsel         NVARCHAR(500) NULL,
    CONSTRAINT FK_Kurs_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id),
    CONSTRAINT FK_Kurs_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id),
    CONSTRAINT FK_Kurs_Olusturan FOREIGN KEY (OlusturanKullaniciId) REFERENCES dbo.Kullanici(Id)
);
GO

CREATE INDEX IX_Kurs_KategoriId ON dbo.Kurs(KategoriId);
CREATE INDEX IX_Kurs_KurumId ON dbo.Kurs(KurumId);
CREATE INDEX IX_Kurs_Online ON dbo.Kurs(Online);
CREATE INDEX IX_Kurs_OrtalamaPuan ON dbo.Kurs(OrtalamaPuan);
CREATE INDEX IX_Kurs_OlusturmaTarihi ON dbo.Kurs(OlusturmaTarihi);
GO

-- Kurs-Kategori çoklu ilişki (bir kursa birden fazla kategori)
CREATE TABLE dbo.KursKategori (
    KursId     INT NOT NULL,
    KategoriId INT NOT NULL,
    PRIMARY KEY (KursId, KategoriId),
    CONSTRAINT FK_KursKategori_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_KursKategori_Kategori FOREIGN KEY (KategoriId) REFERENCES dbo.Kategori(Id)
);
GO
CREATE INDEX IX_KursKategori_KategoriId ON dbo.KursKategori(KategoriId);
GO

-- Kurs galeri görselleri (detay sayfası, en fazla 5 adet)
CREATE TABLE dbo.KursGorsel (
    Id        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KursId    INT NOT NULL,
    GorselUrl NVARCHAR(500) NOT NULL,
    Sira      INT NOT NULL DEFAULT 0,
    CONSTRAINT FK_KursGorsel_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE
);
GO
CREATE INDEX IX_KursGorsel_KursId ON dbo.KursGorsel(KursId);
GO

-- Kurs Müfredat (Kurs Detay - İçerik & Müfredat)
CREATE TABLE dbo.KursMufredat (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KursId          INT NOT NULL,
    Baslik          NVARCHAR(300) NOT NULL,
    Aciklama        NVARCHAR(MAX) NULL,
    Sira            INT NOT NULL DEFAULT 0,
    SureDakika      INT NULL,
    CONSTRAINT FK_KursMufredat_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE
);
GO

CREATE INDEX IX_KursMufredat_KursId ON dbo.KursMufredat(KursId);
GO

-- Kurs Değerlendirme (Puan & Yorumlar)
CREATE TABLE dbo.KursDegerlendirme (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KursId          INT NOT NULL,
    KullaniciId     INT NOT NULL,
    Puan            TINYINT NOT NULL,  -- 1-5
    Yorum           NVARCHAR(MAX) NULL,
    Tarih           DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_KursDegerlendirme_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
    CONSTRAINT FK_KursDegerlendirme_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
    CONSTRAINT CK_KursDegerlendirme_Puan CHECK (Puan >= 1 AND Puan <= 5)
);
GO

CREATE INDEX IX_KursDegerlendirme_KursId ON dbo.KursDegerlendirme(KursId);
CREATE UNIQUE INDEX IX_KursDegerlendirme_KursKullanici ON dbo.KursDegerlendirme(KursId, KullaniciId);
GO

-- Sepet (Sepetim Sayfası)
CREATE TABLE dbo.Sepet (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KullaniciId     INT NOT NULL,
    OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    GuncellemeTarihi DATETIME2 NULL,
    CONSTRAINT FK_Sepet_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id)
);
GO

CREATE INDEX IX_Sepet_KullaniciId ON dbo.Sepet(KullaniciId);
GO

-- Sepet Kalem
CREATE TABLE dbo.SepetKalem (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SepetId         INT NOT NULL,
    KursId          INT NOT NULL,
    Adet            INT NOT NULL DEFAULT 1,
    FiyatSnapshot   DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_SepetKalem_Sepet FOREIGN KEY (SepetId) REFERENCES dbo.Sepet(Id) ON DELETE CASCADE,
    CONSTRAINT FK_SepetKalem_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id),
    CONSTRAINT UQ_SepetKalem_SepetKurs UNIQUE (SepetId, KursId)
);
GO

CREATE INDEX IX_SepetKalem_SepetId ON dbo.SepetKalem(SepetId);
GO

-- Sipariş (Satın Alım Akışı - Ödeme, Onay)
CREATE TABLE dbo.Siparis (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KullaniciId     INT NOT NULL,
    ToplamTutar     DECIMAL(18,2) NOT NULL,
    Durum           TINYINT NOT NULL DEFAULT 0,  -- 0=Beklemede, 1=Ödendi, 2=İptal, 3=İade
    OdemeTarihi     DATETIME2 NULL,
    OdemeYontemi    NVARCHAR(50) NULL,
    OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_Siparis_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id)
);
GO

CREATE INDEX IX_Siparis_KullaniciId ON dbo.Siparis(KullaniciId);
CREATE INDEX IX_Siparis_Durum ON dbo.Siparis(Durum);
CREATE INDEX IX_Siparis_OlusturmaTarihi ON dbo.Siparis(OlusturmaTarihi);
GO

-- Sipariş Kalem
CREATE TABLE dbo.SiparisKalem (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    SiparisId       INT NOT NULL,
    KursId          INT NOT NULL,
    Adet            INT NOT NULL DEFAULT 1,
    Fiyat           DECIMAL(18,2) NOT NULL,
    CONSTRAINT FK_SiparisKalem_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id) ON DELETE CASCADE,
    CONSTRAINT FK_SiparisKalem_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id)
);
GO

CREATE INDEX IX_SiparisKalem_SiparisId ON dbo.SiparisKalem(SiparisId);
GO

-- Öğrenci Kurs (Kurslarım - satın alınan kurslar)
CREATE TABLE dbo.OgrenciKurs (
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KullaniciId         INT NOT NULL,
    KursId              INT NOT NULL,
    SiparisId           INT NOT NULL,
    SatinAlmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_OgrenciKurs_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
    CONSTRAINT FK_OgrenciKurs_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id),
    CONSTRAINT FK_OgrenciKurs_Siparis FOREIGN KEY (SiparisId) REFERENCES dbo.Siparis(Id),
    CONSTRAINT UQ_OgrenciKurs_KullaniciKurs UNIQUE (KullaniciId, KursId)
);
GO

CREATE INDEX IX_OgrenciKurs_KullaniciId ON dbo.OgrenciKurs(KullaniciId);
CREATE INDEX IX_OgrenciKurs_KursId ON dbo.OgrenciKurs(KursId);
GO

-- Sertifika (Sertifikalarım - tamamlanan eğitimler)
CREATE TABLE dbo.Sertifika (
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KullaniciId         INT NOT NULL,
    KursId              INT NOT NULL,
    OgrenciKursId       INT NOT NULL,
    TamamlanmaTarihi    DATETIME2 NOT NULL,
    SertifikaKodu       NVARCHAR(50) NOT NULL UNIQUE,
    OlusturmaTarihi     DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_Sertifika_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
    CONSTRAINT FK_Sertifika_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id),
    CONSTRAINT FK_Sertifika_OgrenciKurs FOREIGN KEY (OgrenciKursId) REFERENCES dbo.OgrenciKurs(Id)
);
GO

CREATE INDEX IX_Sertifika_KullaniciId ON dbo.Sertifika(KullaniciId);
CREATE INDEX IX_Sertifika_SertifikaKodu ON dbo.Sertifika(SertifikaKodu);
GO

-- Personel Yetki (Yönetim Paneli - yetkilendirme)
CREATE TABLE dbo.PersonelYetki (
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    KullaniciId     INT NOT NULL,
    YetkiKodu       NVARCHAR(50) NOT NULL,  -- Dashboard, OgrenciYonetimi, KurumYonetimi, PersonelYetki, Planlama
    VerenKullaniciId INT NULL,
    VerilmeTarihi   DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    CONSTRAINT FK_PersonelYetki_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id),
    CONSTRAINT FK_PersonelYetki_Veren FOREIGN KEY (VerenKullaniciId) REFERENCES dbo.Kullanici(Id),
    CONSTRAINT UQ_PersonelYetki_KullaniciYetki UNIQUE (KullaniciId, YetkiKodu)
);
GO

CREATE INDEX IX_PersonelYetki_KullaniciId ON dbo.PersonelYetki(KullaniciId);
GO

-- ============================================================
-- ADIM 3: Örnek veri (isteğe bağlı - sidebar kategorileri)
-- ============================================================

-- Üst kategoriler
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES
(N'Bilişim ve Teknoloji', NULL, 1),
(N'Dini Eğitimler', NULL, 2),
(N'Ehliyet', NULL, 3),
(N'Hobi ve El Sanatları', NULL, 4),
(N'Kişisel Gelişim', NULL, 5),
(N'Yabancı Dil', NULL, 6),
(N'Eğitim ve Sınav', NULL, 7);
GO

-- Alt kategoriler (üst kategorilerin Id'leri 1-7)
INSERT INTO dbo.Kategori (Ad, UstKategoriId, Sira) VALUES
(N'Mobil Uygulama', 1, 1),
(N'Oyun Geliştirme', 1, 2),
(N'Web Geliştirme', 1, 3),
(N'Veri Bilimi', 1, 4),
(N'Kur''an', 2, 1),
(N'İlmihal', 2, 2),
(N'Resim', 4, 1),
(N'El Sanatları', 4, 2),
(N'Liderlik', 5, 1),
(N'İletişim', 5, 2),
(N'Zaman Yönetimi', 5, 3);
GO

-- En az bir kurum gerekli (Kurs.KurumId NOT NULL). Test/placeholder:
INSERT INTO dbo.Kurum (Ad, Email, OnayDurumu) VALUES
(N'Örnek Eğitim Kurumu', N'info@ornekkurum.com', 1);
GO

PRINT N'Kursolog tabloları başarıyla oluşturuldu. Örnek kategoriler ve 1 kurum eklendi.';
PRINT N'Admin/Öğrenci kullanıcıları uygulama üzerinden (Kayıt/Giriş) oluşturabilirsiniz.';
GO
