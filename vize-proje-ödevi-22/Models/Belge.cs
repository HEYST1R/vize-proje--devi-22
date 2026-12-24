using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Models
{
    public class Belge
    {
        public int Id { get; set; }
        public string OrijinalDosyaAdi { get; set; } = string.Empty;
        public string DosyaYolu { get; set; } = string.Empty;
        public string BelgeTuru { get; set; } = "Dekont"; // "Dekont" veya "Fatura"
        public DateTime YuklenmeTarihi { get; set; } = DateTime.Now;

        public int SiparisId { get; set; }
        public Siparis? Siparis { get; set; }

        public int YukleyenKullaniciId { get; set; }
        public Kullanici? YukleyenKullanici { get; set; }
    }
}