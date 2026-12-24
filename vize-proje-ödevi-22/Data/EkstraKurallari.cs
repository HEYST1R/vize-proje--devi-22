namespace vize_proje_ödevi_22.Data
{
    public record EkstraSecenegi(string Ad, decimal Oran, decimal HesaplananFiyat);

    /// <summary>
    /// Her yemek kategorisi için eklenebilecek ekstraları tanımlar.
    /// Fiyatlar ürünün kendi değerine (fiyatına) göre oransal hesaplanır.
    /// </summary>
    public static class EkstraKurallari
    {
        public static List<EkstraSecenegi> EkstralariGetir(string? kategoriAdi, decimal yemekFiyati)
        {
            var ad = (kategoriAdi ?? "").ToLowerInvariant();
            (string Ad, decimal Oran)[] sablon;

            if (ad.Contains("çorba") || ad.Contains("corba"))
            {
                sablon = new[]
                {
                    ("Ekstra Tereyağı & Baharat Sos", 0.12m),
                    ("Ekstra Kruton & Limon", 0.10m),
                    ("Büyük Kase (+%25)", 0.25m)
                };
            }
            else if (ad.Contains("aperatif"))
            {
                sablon = new[]
                {
                    ("Ekstra Özel Dip Sos", 0.12m),
                    ("Ekstra Cheddar Peynir Sosu", 0.18m),
                    ("Büyük Boy (+%30)", 0.30m)
                };
            }
            else if (ad.Contains("tatlı") || ad.Contains("tatli"))
            {
                sablon = new[]
                {
                    ("Ekstra Antep Fıstığı", 0.20m),
                    ("Ekstra Kaymak", 0.20m),
                    ("Ekstra Vanilyalı Dondurma Topu", 0.25m)
                };
            }
            else if (ad.Contains("içecek") || ad.Contains("icecek"))
            {
                sablon = new[]
                {
                    ("Buz & Limon Dilimi", 0.00m),
                    ("Büyük Boy (+%30)", 0.30m)
                };
            }
            else
            {
                // Ana Yemek, Kebap, Burger, Pide, Makarna
                sablon = new[]
                {
                    ("Ekstra Et / Tavuk (+%30)", 0.30m),
                    ("Ekstra Kaşar / Cheddar Peyniri (+%15)", 0.15m),
                    ("Ekstra Tereyağı / Özel Sos (+%10)", 0.10m),
                    ("Ekstra Köz Biber / Turşu (+%8)", 0.08m),
                    ("Büyük Porsiyon (+%25)", 0.25m)
                };
            }

            return sablon
                .Select(s => new EkstraSecenegi(s.Ad, s.Oran, OrandanFiyatHesapla(yemekFiyati, s.Oran)))
                .ToList();
        }

        public static decimal OrandanFiyatHesapla(decimal yemekFiyati, decimal oran)
        {
            if (oran <= 0) return 0m;
            // Ürünün fiyatına göre oransal hesapla ve en yakın tam TL'ye yuvarla (en az 5 TL)
            return Math.Max(5m, Math.Round(yemekFiyati * oran, 0, MidpointRounding.AwayFromZero));
        }
    }
}
