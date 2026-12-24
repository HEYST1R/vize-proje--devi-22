namespace vize_proje_ödevi_22.Models
{
    public class SepetOgesi
    {
        public string Anahtar { get; set; } = Guid.NewGuid().ToString("N");
        public int YemekId { get; set; }
        public string YemekAdi { get; set; } = string.Empty;
        public string KategoriAdi { get; set; } = string.Empty;
        public string ResimYolu { get; set; } = "/images/yemekler/varsayilan.svg";
        public decimal TabanFiyat { get; set; }
        public decimal EkstraUcret { get; set; }
        public int Adet { get; set; } = 1;
        public string CikarilanMalzemeler { get; set; } = string.Empty;
        public string EklenenMalzemeler { get; set; } = string.Empty;

        public decimal BirimToplam => TabanFiyat + EkstraUcret;
        public decimal SatirToplam => BirimToplam * Adet;
    }
}
