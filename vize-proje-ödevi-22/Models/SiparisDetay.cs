namespace vize_proje_ödevi_22.Models
{
    public class SiparisDetay
    {
        public int Id { get; set; }
        public int SiparisId { get; set; }
        public int YemekId { get; set; }
        public Yemek? Yemek { get; set; }
        public int Adet { get; set; }
        public decimal BirimFiyat { get; set; }
        public string CikarilanMalzemeler { get; set; } = string.Empty; // Müşterinin çıkardığı malzemeler
        public string EklenenMalzemeler { get; set; } = string.Empty;   // Müşterinin eklediği ekstralar
        public decimal EkstraUcret { get; set; }                        // Birim başına ekstra ücret
    }
}