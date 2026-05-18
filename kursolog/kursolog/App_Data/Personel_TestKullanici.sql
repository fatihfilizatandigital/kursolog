-- ============================================================
-- Personel test kullanıcısı (Kursolog personel girişi için)
-- Şifre: Personel1
-- ============================================================
-- USE Kursolog;
-- GO

-- E-posta zaten varsa ekleme (tekrar çalıştırmada hata vermemek için)
IF NOT EXISTS (SELECT 1 FROM dbo.Kullanici WHERE Email = N'personel@kursolog.org')
BEGIN
    INSERT INTO dbo.Kullanici (Ad, Soyad, Email, Telefon, SifreHash, Rol, Aktif)
    VALUES (N'Personel', N'Test', N'personel@kursolog.org', NULL, N'PwW0scGjbbBT0ldy8XaMCVMy9b+XzOoOWXmiTXRuj7Q=', 2, 1);
    PRINT N'Personel test kullanıcısı eklendi. E-posta: personel@kursolog.org, Şifre: Personel1';
END
ELSE
    PRINT N'personel@kursolog.org zaten mevcut.';
GO
