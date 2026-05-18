using System;
using System.Security.Cryptography;
using System.Text;

namespace kursolog.Helpers
{
    /// <summary>
    /// Şifre hash ve doğrulama (SHA256). İsteğe bağlı ileride tuz veya PBKDF2 eklenebilir.
    /// </summary>
    public static class SifreHelper
    {
        public static string Hashle(string sifre)
        {
            if (string.IsNullOrEmpty(sifre)) return null;
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(sifre);
                var hash = sha.ComputeHash(bytes);
                return Convert.ToBase64String(hash);
            }
        }

        public static bool Dogrula(string girilenSifre, string saklananHash)
        {
            if (string.IsNullOrEmpty(girilenSifre) || string.IsNullOrEmpty(saklananHash)) return false;
            var hash = Hashle(girilenSifre);
            return hash != null && hash == saklananHash;
        }
    }
}
