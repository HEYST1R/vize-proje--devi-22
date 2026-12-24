namespace vize_proje_ödevi_22.Models
{
    public class AnaSayfaGorunumModeli
    {
        public int ToplamYemekSayisi { get; set; }
        public int ToplamKategoriSayisi { get; set; }
        public int ToplamSiparisSayisi { get; set; }
        public int AktifSiparisSayisi { get; set; }

        public List<Kategori> Kategoriler { get; set; } = new();
        public string? AramaMetni { get; set; }
        public int? SeciliKategoriId { get; set; }
        public decimal? MinFiyat { get; set; }
        public decimal? MaxFiyat { get; set; }
        public string? Siralama { get; set; }

        public List<Yemek> Yemekler { get; set; } = new();
        public List<Yemek> SonEklenenYemekler { get; set; } = new();
    }
}