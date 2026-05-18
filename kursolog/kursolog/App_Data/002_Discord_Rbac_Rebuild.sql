USE [Kursolog];
GO

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.PanelModul', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PanelModul (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Kod NVARCHAR(64) NOT NULL UNIQUE,
        Ad NVARCHAR(120) NOT NULL,
        Aciklama NVARCHAR(500) NULL,
        Sira INT NOT NULL DEFAULT 0,
        Aktif BIT NOT NULL DEFAULT 1,
        OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END
GO

IF OBJECT_ID(N'dbo.YetkiKodu', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.YetkiKodu (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ModulId INT NOT NULL,
        Kod NVARCHAR(120) NOT NULL UNIQUE,
        Ad NVARCHAR(160) NOT NULL,
        Aciklama NVARCHAR(500) NULL,
        OzelAksiyon BIT NOT NULL DEFAULT 0,
        Aktif BIT NOT NULL DEFAULT 1,
        OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_YetkiKodu_Modul FOREIGN KEY (ModulId) REFERENCES dbo.PanelModul(Id)
    );

    CREATE INDEX IX_YetkiKodu_ModulId ON dbo.YetkiKodu(ModulId);
END
GO

IF COL_LENGTH(N'dbo.Rol', N'Renk') IS NULL
BEGIN
    ALTER TABLE dbo.Rol ADD Renk NVARCHAR(20) NULL;
END
GO

DECLARE @ModulSeed TABLE
(
    Kod NVARCHAR(64) NOT NULL,
    Ad NVARCHAR(120) NOT NULL,
    Aciklama NVARCHAR(500) NULL,
    Sira INT NOT NULL
);

INSERT INTO @ModulSeed (Kod, Ad, Aciklama, Sira)
VALUES
(N'dashboard', N'Dashboard', N'Operasyon özet ekranı', 10),
(N'kurumlar', N'Kurumlar', N'Kurum listesi, detayları ve başvuru moderasyonu', 20),
(N'kursOnay', N'Kurs Onayları', N'Kurs yayın kuyruğu ve moderasyon aksiyonları', 30),
(N'kurslar', N'Kurslar', N'Kurs listeleme ve yayın durumu görünürlüğü', 40),
(N'personeller', N'Personeller', N'Personel hesapları ve atama akışları', 50),
(N'roller', N'Roller', N'Rol ve izin matrisi yönetim merkezi', 60),
(N'ogrenciler', N'Öğrenciler', N'Öğrenci kayıtları ve kurs geçmişleri', 70),
(N'odemeler', N'Ödemeler', N'Sipariş ve ödeme kayıtları', 80),
(N'destek', N'Destek', N'Destek talep merkezi', 90);

MERGE dbo.PanelModul AS target
USING @ModulSeed AS source
ON target.Kod = source.Kod
WHEN MATCHED THEN
    UPDATE SET
        target.Ad = source.Ad,
        target.Aciklama = source.Aciklama,
        target.Sira = source.Sira,
        target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (Kod, Ad, Aciklama, Sira, Aktif)
    VALUES (source.Kod, source.Ad, source.Aciklama, source.Sira, 1);
GO

DECLARE @YetkiSeed TABLE
(
    ModulKod NVARCHAR(64) NOT NULL,
    Kod NVARCHAR(120) NOT NULL,
    Ad NVARCHAR(160) NOT NULL,
    Aciklama NVARCHAR(500) NULL,
    OzelAksiyon BIT NOT NULL
);

INSERT INTO @YetkiSeed (ModulKod, Kod, Ad, Aciklama, OzelAksiyon)
VALUES
(N'dashboard', N'dashboard.goruntule', N'Dashboard görüntüle', N'Operasyon özet ekranına erişebilir', 0),

(N'kurumlar', N'kurumlar.goruntule', N'Kurumlar görüntüle', N'Kurum listesi ve detaylarını görebilir', 0),
(N'kurumlar', N'kurumlar.yaz', N'Kurumlar yaz', N'Kurum bilgisi, notlar ve erişim durumunda değişiklik yapabilir', 0),
(N'kurumlar', N'kurumlar.yonet', N'Kurumlar yönet', N'Kurum modülündeki tüm yönetim aksiyonlarını kullanabilir', 0),
(N'kurumlar', N'kurumlar.basvuru.onayla', N'Kurum başvuru onayla', N'Kurum başvurularını onaylayıp reddedebilir', 1),

(N'kursOnay', N'kursOnay.goruntule', N'Kurs onayları görüntüle', N'Kurs yayın kuyruğunu görebilir', 0),
(N'kursOnay', N'kursOnay.onayla', N'Kurs yayını onayla', N'Bekleyen kurs yayın taleplerini onaylayabilir', 1),
(N'kursOnay', N'kursOnay.red', N'Kurs yayını reddet', N'Bekleyen kurs yayın taleplerini reddedebilir', 1),

(N'kurslar', N'kurslar.goruntule', N'Kurslar görüntüle', N'Kurs listesini ve yayın durumlarını görebilir', 0),
(N'kurslar', N'kurslar.yaz', N'Kurslar yaz', N'Kurs içeriğinde işlem yapabilir', 0),
(N'kurslar', N'kurslar.yonet', N'Kurslar yönet', N'Kurs modülündeki tüm aksiyonları kullanabilir', 0),

(N'personeller', N'personeller.goruntule', N'Personeller görüntüle', N'Personel listesi ve detaylarını görebilir', 0),
(N'personeller', N'personeller.yaz', N'Personeller yaz', N'Personel hesabı oluşturup güncelleyebilir', 0),
(N'personeller', N'personeller.yonet', N'Personeller yönet', N'Personel modülündeki tüm hesap aksiyonlarını kullanabilir', 0),
(N'personeller', N'personeller.rol.yonet', N'Personel rol yönet', N'Personellere rol atayıp kaldırabilir', 1),

(N'roller', N'roller.goruntule', N'Rolleri görüntüle', N'Rol merkezi ve rol detaylarını görebilir', 0),
(N'roller', N'roller.yonet', N'Rolleri yönet', N'Rol oluşturma, güncelleme ve izin matrisi düzenleme işlemlerini yapabilir', 1),

(N'ogrenciler', N'ogrenciler.goruntule', N'Öğrenciler görüntüle', N'Öğrenci listesi ve detaylarını görebilir', 0),
(N'ogrenciler', N'ogrenciler.yaz', N'Öğrenciler yaz', N'Öğrenci tarafında düzenleme işlemleri yapabilir', 0),

(N'odemeler', N'odemeler.goruntule', N'Ödemeler görüntüle', N'Sipariş ve ödeme kayıtlarını görebilir', 0),
(N'odemeler', N'odemeler.yaz', N'Ödemeler yaz', N'Finans ekranlarında işlem yapabilir', 0),

(N'destek', N'destek.goruntule', N'Destek görüntüle', N'Destek merkezine erişebilir', 0),
(N'destek', N'destek.yaz', N'Destek yaz', N'Destek talebi açıp cevaplayabilir', 0),
(N'destek', N'destek.yonet', N'Destek yönet', N'Destek kayıtlarını atayıp kapatabilir', 0);

MERGE dbo.YetkiKodu AS target
USING
(
    SELECT
        pm.Id AS ModulId,
        ys.Kod,
        ys.Ad,
        ys.Aciklama,
        ys.OzelAksiyon
    FROM @YetkiSeed ys
    INNER JOIN dbo.PanelModul pm ON pm.Kod = ys.ModulKod
) AS source
ON target.Kod = source.Kod
WHEN MATCHED THEN
    UPDATE SET
        target.ModulId = source.ModulId,
        target.Ad = source.Ad,
        target.Aciklama = source.Aciklama,
        target.OzelAksiyon = source.OzelAksiyon,
        target.Aktif = 1
WHEN NOT MATCHED THEN
    INSERT (ModulId, Kod, Ad, Aciklama, OzelAksiyon, Aktif)
    VALUES (source.ModulId, source.Kod, source.Ad, source.Aciklama, source.OzelAksiyon, 1);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'admin')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'admin', N'Admin', N'Tüm modüller ve tüm aksiyonlar', 1, 1, N'#8b5cf6');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'kurum_moderatoru')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'kurum_moderatoru', N'Kurum Moderatörü', N'Kurum başvuruları ve kurum denetim notlarını yönetir', 1, 1, N'#2563eb');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'kurs_moderatoru')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'kurs_moderatoru', N'Kurs Moderatörü', N'Kurs yayın kuyruğunu yönetir', 1, 1, N'#10b981');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'personel_yoneticisi')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'personel_yoneticisi', N'Personel Yöneticisi', N'Personel hesaplarını yönetir', 1, 1, N'#f59e0b');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'rol_yoneticisi')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'rol_yoneticisi', N'Rol Yöneticisi', N'Rolleri ve izin matrisini yönetir', 1, 1, N'#ef4444');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'finans_izleme')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'finans_izleme', N'Finans İzleme', N'Ödeme kayıtlarını görüntüler', 1, 1, N'#14b8a6');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'destek_temsilcisi')
    INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu, Aktif, Renk) VALUES (N'destek_temsilcisi', N'Destek Temsilcisi', N'Destek taleplerini yönetir', 1, 1, N'#ec4899');
GO

DECLARE @AdminRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
DECLARE @KurumModRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurum_moderatoru');
DECLARE @KursModRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurs_moderatoru');
DECLARE @PersonelYonRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'personel_yoneticisi');
DECLARE @RolYonRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'rol_yoneticisi');
DECLARE @FinansRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'finans_izleme');
DECLARE @DestekRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'destek_temsilcisi');

DELETE ry
FROM dbo.RolYetki ry
INNER JOIN dbo.Rol r ON r.Id = ry.RolId
WHERE r.Kod IN (N'admin', N'kurum_moderatoru', N'kurs_moderatoru', N'personel_yoneticisi', N'rol_yoneticisi', N'finans_izleme', N'destek_temsilcisi');

INSERT INTO dbo.RolYetki (RolId, YetkiKodu)
SELECT @AdminRoleId, y.Kod
FROM dbo.YetkiKodu y
WHERE y.Aktif = 1;

INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES
(@KurumModRoleId, N'dashboard.goruntule'),
(@KurumModRoleId, N'kurumlar.goruntule'),
(@KurumModRoleId, N'kurumlar.yaz'),
(@KurumModRoleId, N'kurumlar.basvuru.onayla'),

(@KursModRoleId, N'dashboard.goruntule'),
(@KursModRoleId, N'kursOnay.goruntule'),
(@KursModRoleId, N'kursOnay.onayla'),
(@KursModRoleId, N'kursOnay.red'),
(@KursModRoleId, N'kurslar.goruntule'),

(@PersonelYonRoleId, N'dashboard.goruntule'),
(@PersonelYonRoleId, N'personeller.goruntule'),
(@PersonelYonRoleId, N'personeller.yaz'),
(@PersonelYonRoleId, N'personeller.yonet'),
(@PersonelYonRoleId, N'personeller.rol.yonet'),

(@RolYonRoleId, N'dashboard.goruntule'),
(@RolYonRoleId, N'roller.goruntule'),
(@RolYonRoleId, N'roller.yonet'),

(@FinansRoleId, N'dashboard.goruntule'),
(@FinansRoleId, N'odemeler.goruntule'),

(@DestekRoleId, N'dashboard.goruntule'),
(@DestekRoleId, N'destek.goruntule'),
(@DestekRoleId, N'destek.yaz'),
(@DestekRoleId, N'destek.yonet');
GO

DECLARE @AdminRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
DECLARE @KurumModRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurum_moderatoru');
DECLARE @DestekRoleId INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'destek_temsilcisi');
DECLARE @AdminUserId INT = (SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol = 3 ORDER BY Id);
DECLARE @PersonelUserId INT = (SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol = 2 ORDER BY Id);

IF @AdminUserId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId = @AdminUserId AND RolId = @AdminRoleId)
        INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@AdminUserId, @AdminRoleId, 1, @AdminUserId);
END

IF @PersonelUserId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId = @PersonelUserId AND RolId = @KurumModRoleId)
        INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@PersonelUserId, @KurumModRoleId, 1, @AdminUserId);

    IF NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId = @PersonelUserId AND RolId = @DestekRoleId)
        INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@PersonelUserId, @DestekRoleId, 1, @AdminUserId);
END
GO

PRINT N'Discord benzeri RBAC şeması ve seed verileri hazırlandı.';
GO
