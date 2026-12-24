using System.Security.Cryptography;
using System.Text;

namespace vize_proje_ödevi_22.Data
{
    public static class SifreYardimcisi
    {
        public static string OzetOlustur(string sifre)
        {
            using var sha256 = SHA256.Create();
            var baytlar = sha256.ComputeHash(Encoding.UTF8.GetBytes(sifre));
            return Convert.ToBase64String(baytlar);
        }
    }
}