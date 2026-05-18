-- Personel hiyerarşisi: Kullanici.UstKullaniciId
-- Bu dosyayı SSMS veya sqlcmd ile UYGULAMA VERİTABANINIZDA çalıştırın.
-- Hata: Invalid column name 'UstKullaniciId' => bu script henüz uygulanmamış demektir.

USE [Kursolog];
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns c
    INNER JOIN sys.tables t ON t.object_id = c.object_id
    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE s.name = N'dbo' AND t.name = N'Kullanici' AND c.name = N'UstKullaniciId'
)
BEGIN
    ALTER TABLE dbo.Kullanici ADD UstKullaniciId INT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Kullanici_UstKullanici')
BEGIN
    ALTER TABLE dbo.Kullanici
    ADD CONSTRAINT FK_Kullanici_UstKullanici FOREIGN KEY (UstKullaniciId) REFERENCES dbo.Kullanici(Id);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Kullanici_UstKullaniciId' AND object_id = OBJECT_ID(N'dbo.Kullanici'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Kullanici_UstKullaniciId ON dbo.Kullanici(UstKullaniciId);
END
GO
