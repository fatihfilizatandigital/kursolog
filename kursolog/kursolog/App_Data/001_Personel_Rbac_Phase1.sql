USE [Kursolog];
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.Rol', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rol (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Kod NVARCHAR(64) NOT NULL UNIQUE,
        Ad NVARCHAR(120) NOT NULL,
        Aciklama NVARCHAR(500) NULL,
        SistemSablonu BIT NOT NULL DEFAULT 0,
        Aktif BIT NOT NULL DEFAULT 1,
        OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END
GO

IF OBJECT_ID(N'dbo.RolYetki', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolYetki (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        RolId INT NOT NULL,
        YetkiKodu NVARCHAR(64) NOT NULL,
        CONSTRAINT FK_RolYetki_Rol FOREIGN KEY (RolId) REFERENCES dbo.Rol(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_RolYetki UNIQUE (RolId, YetkiKodu)
    );
END
GO

IF OBJECT_ID(N'dbo.KullaniciRol', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KullaniciRol (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KullaniciId INT NOT NULL,
        RolId INT NOT NULL,
        Aktif BIT NOT NULL DEFAULT 1,
        AtayanKullaniciId INT NULL,
        AtamaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KullaniciRol_Kullanici FOREIGN KEY (KullaniciId) REFERENCES dbo.Kullanici(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KullaniciRol_Rol FOREIGN KEY (RolId) REFERENCES dbo.Rol(Id),
        CONSTRAINT FK_KullaniciRol_Atayan FOREIGN KEY (AtayanKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT UQ_KullaniciRol UNIQUE (KullaniciId, RolId)
    );
END
GO

IF OBJECT_ID(N'dbo.KurumDenetimNotu', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KurumDenetimNotu (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KurumId INT NOT NULL,
        YazanKullaniciId INT NOT NULL,
        NotMetni NVARCHAR(MAX) NOT NULL,
        OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_KurumDenetimNotu_Kurum FOREIGN KEY (KurumId) REFERENCES dbo.Kurum(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KurumDenetimNotu_Kullanici FOREIGN KEY (YazanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

IF OBJECT_ID(N'dbo.KursYayinOnayi', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.KursYayinOnayi (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        KursId INT NOT NULL,
        Durum TINYINT NOT NULL DEFAULT 0, --0=Beklemede,1=Onaylandi,2=Reddedildi
        Aciklama NVARCHAR(500) NULL,
        TalepTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        IslemTarihi DATETIME2 NULL,
        IslemYapanKullaniciId INT NULL,
        CONSTRAINT FK_KursYayinOnayi_Kurs FOREIGN KEY (KursId) REFERENCES dbo.Kurs(Id) ON DELETE CASCADE,
        CONSTRAINT FK_KursYayinOnayi_Kullanici FOREIGN KEY (IslemYapanKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
    CREATE INDEX IX_KursYayinOnayi_Durum ON dbo.KursYayinOnayi(Durum);
    CREATE INDEX IX_KursYayinOnayi_KursId ON dbo.KursYayinOnayi(KursId);
END
GO

IF OBJECT_ID(N'dbo.DestekTalep', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DestekTalep (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Baslik NVARCHAR(200) NOT NULL,
        Icerik NVARCHAR(MAX) NOT NULL,
        AcanKullaniciId INT NULL,
        AtananKullaniciId INT NULL,
        Durum TINYINT NOT NULL DEFAULT 0, --0=Acik,1=Islemde,2=Kapali
        OlusturmaTarihi DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        GuncellemeTarihi DATETIME2 NULL,
        Cevap NVARCHAR(MAX) NULL,
        CONSTRAINT FK_DestekTalep_Acan FOREIGN KEY (AcanKullaniciId) REFERENCES dbo.Kullanici(Id),
        CONSTRAINT FK_DestekTalep_Atanan FOREIGN KEY (AtananKullaniciId) REFERENCES dbo.Kullanici(Id)
    );
END
GO

-- Rol şablon seed
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'admin')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'admin', N'Admin', N'Tüm yetkiler', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'kurum_onay')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'kurum_onay', N'Kurum Onay', N'Kurum başvurularını yönetir', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'kurs_onay')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'kurs_onay', N'Kurs Onay', N'Kurs yayın taleplerini yönetir', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'personel_yonetim')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'personel_yonetim', N'Personel Yönetimi', N'Personel ve rol ataması yönetimi', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'kurum_yonetim')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'kurum_yonetim', N'Kurum Yönetimi', N'Kurum detay ve not yönetimi', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'ogrenci_yonetim')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'ogrenci_yonetim', N'Öğrenci Yönetimi', N'Öğrenci kayıt ve kurs erişim yönetimi', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'odeme_yonetim')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'odeme_yonetim', N'Ödeme Yönetimi', N'Sipariş ve ödeme kayıtlarını yönetir', 1);
IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Kod = N'destek_temsilci')
INSERT INTO dbo.Rol (Kod, Ad, Aciklama, SistemSablonu) VALUES (N'destek_temsilci', N'Destek Temsilcisi', N'Destek taleplerini yönetir', 1);
GO

DECLARE @admin INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
DECLARE @kurumOnay INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurum_onay');
DECLARE @kursOnay INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurs_onay');
DECLARE @personelYonetim INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'personel_yonetim');
DECLARE @kurumYonetim INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurum_yonetim');
DECLARE @ogrenciYonetim INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'ogrenci_yonetim');
DECLARE @odemeYonetim INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'odeme_yonetim');
DECLARE @destekTemsilci INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'destek_temsilci');

-- RolYetki seed
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@admin AND YetkiKodu=N'DashboardGoruntule')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES
(@admin, N'DashboardGoruntule'),
(@admin, N'KurumBasvuruOnay'),
(@admin, N'KursYayinOnay'),
(@admin, N'PersonelYonetimi'),
(@admin, N'KurumYonetimi'),
(@admin, N'OgrenciYonetimi'),
(@admin, N'OdemeYonetimi'),
(@admin, N'DestekYonetimi');

IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@kurumOnay AND YetkiKodu=N'KurumBasvuruOnay')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@kurumOnay, N'DashboardGoruntule'), (@kurumOnay, N'KurumBasvuruOnay');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@kursOnay AND YetkiKodu=N'KursYayinOnay')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@kursOnay, N'DashboardGoruntule'), (@kursOnay, N'KursYayinOnay');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@personelYonetim AND YetkiKodu=N'PersonelYonetimi')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@personelYonetim, N'DashboardGoruntule'), (@personelYonetim, N'PersonelYonetimi');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@kurumYonetim AND YetkiKodu=N'KurumYonetimi')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@kurumYonetim, N'DashboardGoruntule'), (@kurumYonetim, N'KurumYonetimi');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@ogrenciYonetim AND YetkiKodu=N'OgrenciYonetimi')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@ogrenciYonetim, N'DashboardGoruntule'), (@ogrenciYonetim, N'OgrenciYonetimi');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@odemeYonetim AND YetkiKodu=N'OdemeYonetimi')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@odemeYonetim, N'DashboardGoruntule'), (@odemeYonetim, N'OdemeYonetimi');
IF NOT EXISTS (SELECT 1 FROM dbo.RolYetki WHERE RolId=@destekTemsilci AND YetkiKodu=N'DestekYonetimi')
INSERT INTO dbo.RolYetki (RolId, YetkiKodu) VALUES (@destekTemsilci, N'DashboardGoruntule'), (@destekTemsilci, N'DestekYonetimi');
GO

-- Mevcut admin/personel kullanıcılara başlangıç rolü ata
DECLARE @admin INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'admin');
DECLARE @kurumOnay INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'kurum_onay');
DECLARE @destekTemsilci INT = (SELECT Id FROM dbo.Rol WHERE Kod = N'destek_temsilci');
DECLARE @adminUserId INT = (SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol = 3 ORDER BY Id);
DECLARE @personelUserId INT = (SELECT TOP 1 Id FROM dbo.Kullanici WHERE Rol = 2 ORDER BY Id);

IF @adminUserId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId=@adminUserId AND RolId=@admin)
INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@adminUserId, @admin, 1, @adminUserId);

IF @personelUserId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId=@personelUserId AND RolId=@kurumOnay)
    INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@personelUserId, @kurumOnay, 1, @adminUserId);
    IF NOT EXISTS (SELECT 1 FROM dbo.KullaniciRol WHERE KullaniciId=@personelUserId AND RolId=@destekTemsilci)
    INSERT INTO dbo.KullaniciRol (KullaniciId, RolId, Aktif, AtayanKullaniciId) VALUES (@personelUserId, @destekTemsilci, 1, @adminUserId);
END
GO

PRINT N'RBAC Phase-1 schema ve seed tamamlandı.';
GO
