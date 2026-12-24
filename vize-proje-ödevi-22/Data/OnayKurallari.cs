namespace vize_proje_ödevi_22.Data
{
    public static class OnayKurallari
    {
        public const string Beklemede = "Beklemede";
        public const string Onaylandi = "Onaylandı";
        public const string Reddedildi = "Reddedildi";
        public const string IptalEdildi = "İptal Edildi";

        private static readonly string[] OnayliAsamalar = { "Onaylandı", "Hazırlanıyor", "Yola Çıktı", "Teslim Edildi" };
        private static readonly string[] MusteriDuzenleyebilirAsamalar = { "Beklemede", "Onaylandı" };

        public static bool BelgeYuklenebilirMi(string? durumAdi)
            => durumAdi != null && OnayliAsamalar.Contains(durumAdi);

        public static bool MusteriIptalVeyaGuncellemeYapabilirMi(string? durumAdi)
            => durumAdi != null && MusteriDuzenleyebilirAsamalar.Contains(durumAdi);

        public static readonly string[] IzinliUzantilar = { ".pdf", ".docx", ".xlsx", ".jpg", ".png" };
        public const long AzamiDosyaBoyutu = 5 * 1024 * 1024; // 5 MB
        public const string YuklemeKlasoru = "Yuklemeler/Belgeler";
    }
}