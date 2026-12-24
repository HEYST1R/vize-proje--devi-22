using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Models
{
    public class Siparis
    {
        public int Id { get; set; }
        public DateTime SiparisTarihi { get; set; } = DateTime.Now;
        public decimal ToplamTutar { get; set; }
        public string? TeslimatAdresi { get; set; }

        public int DurumId { get; set; } = 1;
        public DurumReferans? Durum { get; set; }

        public int KullaniciId { get; set; }
        public Kullanici? Kullanici { get; set; }

        // Müşteri iptal sebebi ve yönetici reddetme sebebi
        public string? IptalSebebi { get; set; }
        public string? RedSebebi { get; set; }

        // Ödeme yöntemi, kurye/sipariş notu ve kupon indirimi
        public string OdemeYontemi { get; set; } = "Kapıda Kredi Kartı";
        public string? SiparisNotu { get; set; }
        public string? KuponKodu { get; set; }
        public decimal IndirimTutari { get; set; }

        public ICollection<SiparisDetay>? SiparisDetaylari { get; set; }
        public ICollection<Belge>? Belgeler { get; set; }
    }
}