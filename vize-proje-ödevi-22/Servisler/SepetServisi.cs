using System.Text.Json;
using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Servisler
{
    public static class SepetServisi
    {
        private const string OturumAnahtari = "KullaniciSepeti";
        private const string KuponAnahtari = "KullaniciKuponu";

        public static List<SepetOgesi> SepetiGetir(ISession oturum)
        {
            var veri = oturum.GetString(OturumAnahtari);
            if (string.IsNullOrEmpty(veri)) return new List<SepetOgesi>();
            return JsonSerializer.Deserialize<List<SepetOgesi>>(veri) ?? new List<SepetOgesi>();
        }

        public static void SepetiKaydet(ISession oturum, List<SepetOgesi> ogeler)
        {
            oturum.SetString(OturumAnahtari, JsonSerializer.Serialize(ogeler));
        }

        public static void SepetiTemizle(ISession oturum)
        {
            oturum.Remove(OturumAnahtari);
            oturum.Remove(KuponAnahtari);
        }

        public static int ToplamAdet(ISession oturum)
            => SepetiGetir(oturum).Sum(x => x.Adet);

        public static string? KuponGetir(ISession oturum)
            => oturum.GetString(KuponAnahtari);

        public static void KuponKaydet(ISession oturum, string? kod)
        {
            if (string.IsNullOrWhiteSpace(kod))
                oturum.Remove(KuponAnahtari);
            else
                oturum.SetString(KuponAnahtari, kod.Trim().ToUpperInvariant());
        }

        /// <summary>Veritabanındaki IndirimKuponu kaydına göre indirim tutarını ve doğrulamayı hesaplar.</summary>
        public static (decimal Indirim, string? Hata, string? Aciklama) KuponHesapla(IndirimKuponu? kupon, decimal araToplam, bool ilkSiparisMi)
        {
            if (kupon == null || kupon.IsDeleted || !kupon.AktifMi)
                return (0m, "Geçersiz veya aktif olmayan indirim kodu.", null);

            if (kupon.BitisTarihi.HasValue && kupon.BitisTarihi.Value.Date < DateTime.Today)
                return (0m, $"'{kupon.Kod}' kuponunun süresi dolmuştur.", null);

            if (kupon.HosGeldinHediyesiMi && !ilkSiparisMi)
                return (0m, $"'{kupon.Kod}' bir Hoş Geldin Hediyesi kuponudur ve yalnızca ilk siparişlerde geçerlidir.", null);

            if (araToplam < kupon.MinimumTutar)
                return (0m, $"'{kupon.Kod}' kuponu {kupon.MinimumTutar:N2} ₺ ve üzeri siparişlerde geçerlidir.", null);

            decimal indirim = kupon.IndirimTuru == "Yuzde"
                ? Math.Round(araToplam * (kupon.IndirimDegeri / 100m), 2)
                : Math.Min(kupon.IndirimDegeri, araToplam);

            string aciklama = string.IsNullOrWhiteSpace(kupon.Aciklama)
                ? (kupon.IndirimTuru == "Yuzde" ? $"%{kupon.IndirimDegeri:N0} İndirim" : $"{kupon.IndirimDegeri:N2} ₺ İndirim")
                : kupon.Aciklama;

            return (Math.Max(0m, indirim), null, aciklama);
        }
    }
}
