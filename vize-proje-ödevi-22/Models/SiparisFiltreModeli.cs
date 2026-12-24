namespace vize_proje_ödevi_22.Models
{
    public class SiparisFiltreModeli
    {
        public string? Arama { get; set; }
        public int? DurumId { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public string? Siralama { get; set; }

        public bool FiltreVarMi =>
            !string.IsNullOrWhiteSpace(Arama) || (DurumId ?? 0) > 0 ||
            BaslangicTarihi.HasValue || BitisTarihi.HasValue;

        public IQueryable<Siparis> Uygula(IQueryable<Siparis> sorgu)
        {
            if (!string.IsNullOrWhiteSpace(Arama))
            {
                var aranan = Arama.Trim();
                sorgu = sorgu.Where(s => s.Kullanici!.AdSoyad.Contains(aranan) ||
                                         (s.TeslimatAdresi != null && s.TeslimatAdresi.Contains(aranan)));
            }

            if (DurumId.HasValue && DurumId.Value > 0)
                sorgu = sorgu.Where(s => s.DurumId == DurumId.Value);

            if (BaslangicTarihi.HasValue)
                sorgu = sorgu.Where(s => s.SiparisTarihi >= BaslangicTarihi.Value.Date);

            if (BitisTarihi.HasValue)
            {
                var bitis = BitisTarihi.Value.Date.AddDays(1);
                sorgu = sorgu.Where(s => s.SiparisTarihi < bitis);
            }

            return Siralama switch
            {
                "tarih_artan" => sorgu.OrderBy(s => s.SiparisTarihi),
                "tutar_azalan" => sorgu.OrderByDescending(s => s.ToplamTutar),
                "tutar_artan" => sorgu.OrderBy(s => s.ToplamTutar),
                "ad" => sorgu.OrderBy(s => s.Kullanici!.AdSoyad),
                _ => sorgu.OrderByDescending(s => s.SiparisTarihi)
            };
        }

        public string Aciklama(string? durumAdi)
        {
            var parcalar = new List<string>();
            if (!string.IsNullOrWhiteSpace(Arama)) parcalar.Add($"Arama: \"{Arama.Trim()}\"");
            if (!string.IsNullOrEmpty(durumAdi)) parcalar.Add($"Durum: {durumAdi}");
            if (BaslangicTarihi.HasValue) parcalar.Add($"Başlangıç: {BaslangicTarihi:dd.MM.yyyy}");
            if (BitisTarihi.HasValue) parcalar.Add($"Bitiş: {BitisTarihi:dd.MM.yyyy}");
            return parcalar.Count == 0 ? "Filtre yok (tüm kayıtlar)" : string.Join(" | ", parcalar);
        }
    }
}