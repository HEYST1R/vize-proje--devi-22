using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;
using vize_proje_ödevi_22.Servisler;

namespace vize_proje_ödevi_22.Controllers
{
    public class SepetController : Controller
    {
        private readonly VeritabaniBaglantisi _veri;

        public SepetController(VeritabaniBaglantisi veri)
        {
            _veri = veri;
        }

        private async Task<Kullanici?> AktifKullaniciyiGetir()
        {
            var eposta = User.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrEmpty(eposta))
            {
                var k = await _veri.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == eposta);
                if (k != null) return k;
            }
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(idStr, out int id))
                return await _veri.Kullanicilar.FindAsync(id);
            return null;
        }

        private async Task<bool> IlkSiparisMi(Kullanici? kullanici)
        {
            if (kullanici == null) return true; // Giriş yapmamış ziyaretçiye önizleme izni ver
            return !await _veri.Siparisler
                .Include(s => s.Durum)
                .AnyAsync(s => s.KullaniciId == kullanici.Id
                    && s.Durum!.DurumAdi != OnayKurallari.IptalEdildi
                    && s.Durum.DurumAdi != OnayKurallari.Reddedildi);
        }

        private async Task<IndirimKuponu?> KuponBul(string? kod)
        {
            if (string.IsNullOrWhiteSpace(kod)) return null;
            var temiz = kod.Trim().ToUpperInvariant();
            return await _veri.IndirimKuponlari
                .FirstOrDefaultAsync(k => !k.IsDeleted && k.AktifMi && k.Kod == temiz);
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            var araToplam = sepet.Sum(x => x.SatirToplam);

            Kullanici? kullanici = (User.Identity != null && User.Identity.IsAuthenticated)
                ? await AktifKullaniciyiGetir()
                : null;
            bool ilkSiparis = await IlkSiparisMi(kullanici);

            var kuponKodu = SepetServisi.KuponGetir(HttpContext.Session);
            var kupon = await KuponBul(kuponKodu);
            var (indirim, _, kuponAciklama) = kupon != null
                ? SepetServisi.KuponHesapla(kupon, araToplam, ilkSiparis)
                : (0m, null, null);

            ViewBag.KuponKodu = indirim > 0 ? kupon?.Kod : null;
            ViewBag.KuponAciklama = kuponAciklama;
            ViewBag.IndirimTutari = indirim;
            ViewBag.IlkSiparisMi = ilkSiparis;
            ViewBag.AktifKuponlar = await _veri.IndirimKuponlari
                .Where(k => !k.IsDeleted && k.AktifMi && (!k.BitisTarihi.HasValue || k.BitisTarihi.Value >= DateTime.Today))
                .OrderByDescending(k => k.HosGeldinHediyesiMi)
                .ThenBy(k => k.MinimumTutar)
                .ToListAsync();

            if (kullanici != null)
                ViewBag.VarsayilanAdres = kullanici.Adres ?? "";

            return View(sepet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KuponUygula(string? kuponKodu)
        {
            if (string.IsNullOrWhiteSpace(kuponKodu))
            {
                SepetServisi.KuponKaydet(HttpContext.Session, null);
                TempData["Basari"] = "Kupon kaldırıldı.";
                return RedirectToAction(nameof(Index));
            }

            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            var araToplam = sepet.Sum(x => x.SatirToplam);
            var kullanici = (User.Identity != null && User.Identity.IsAuthenticated) ? await AktifKullaniciyiGetir() : null;
            bool ilkSiparis = await IlkSiparisMi(kullanici);

            var kupon = await KuponBul(kuponKodu);
            var (indirim, hata, aciklama) = SepetServisi.KuponHesapla(kupon, araToplam, ilkSiparis);

            if (!string.IsNullOrEmpty(hata))
            {
                SepetServisi.KuponKaydet(HttpContext.Session, null);
                TempData["Hata"] = hata;
            }
            else
            {
                SepetServisi.KuponKaydet(HttpContext.Session, kupon!.Kod);
                TempData["Basari"] = $"'{kupon.Kod}' uygulandı: {aciklama} (-{indirim:N2} ₺)!";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ekle(int yemekId, int adet = 1, string[]? cikarilanlar = null, string[]? eklenenler = null, string? donusUrl = null)
        {
            var yemek = await _veri.Yemekler.Include(y => y.Kategori)
                .FirstOrDefaultAsync(y => y.Id == yemekId && !y.IsDeleted && y.Kategori != null && !y.Kategori.IsDeleted);
            if (yemek == null)
            {
                TempData["Hata"] = "Seçilen ürün bulunamadı.";
                return RedirectToAction("Index", "AnaSayfa");
            }

            adet = Math.Clamp(adet, 1, 20);

            // Çıkarılan malzemeler (yalnızca yemeğin kendi malzemelerinden)
            var mevcutMalzemeler = (yemek.Malzemeler ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var temizCikarilanlar = (cikarilanlar ?? Array.Empty<string>())
                .Where(c => mevcutMalzemeler.Contains(c))
                .Distinct()
                .ToList();

            // Eklenen ekstralar ve ürünün değerine göre sunucu taraflı fiyat hesabı
            var gecerliEkstralar = EkstraKurallari.EkstralariGetir(yemek.Kategori?.Ad, yemek.Fiyat); // [HOCA SORABİLİR]: Ekstra fiyatlar tarayıcıdan değil sunucuda oransal hesaplanır (güvenlik)
            var secilenEkstralar = gecerliEkstralar
                .Where(e => eklenenler != null && eklenenler.Contains(e.Ad))
                .ToList();

            decimal ekstraUcret = secilenEkstralar.Sum(e => e.HesaplananFiyat);
            string cikarilanMetin = string.Join(", ", temizCikarilanlar);
            string eklenenMetin = string.Join(", ", secilenEkstralar.Select(e => e.HesaplananFiyat > 0 ? $"{e.Ad} (+{e.HesaplananFiyat:N0} ₺)" : e.Ad));

            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            var ayniOge = sepet.FirstOrDefault(x =>
                x.YemekId == yemek.Id &&
                x.CikarilanMalzemeler == cikarilanMetin &&
                x.EklenenMalzemeler == eklenenMetin);

            if (ayniOge != null)
            {
                ayniOge.Adet = Math.Min(20, ayniOge.Adet + adet);
            }
            else
            {
                sepet.Add(new SepetOgesi
                {
                    YemekId = yemek.Id,
                    YemekAdi = yemek.Ad,
                    KategoriAdi = yemek.Kategori?.Ad ?? "Menü",
                    ResimYolu = string.IsNullOrWhiteSpace(yemek.ResimYolu) ? "/images/yemekler/varsayilan.svg" : yemek.ResimYolu,
                    TabanFiyat = yemek.Fiyat,
                    EkstraUcret = ekstraUcret,
                    Adet = adet,
                    CikarilanMalzemeler = cikarilanMetin,
                    EklenenMalzemeler = eklenenMetin
                });
            }

            SepetServisi.SepetiKaydet(HttpContext.Session, sepet);
            TempData["Basari"] = $"'{yemek.Ad}' ({adet} adet) sepete eklendi. Sepetinizde toplam {sepet.Sum(x => x.Adet)} ürün var.";

            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction("Index", "AnaSayfa");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AdetGuncelle(string anahtar, int degisim, string? donusUrl = null)
        {
            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            var oge = sepet.FirstOrDefault(x => x.Anahtar == anahtar);
            if (oge != null)
            {
                oge.Adet += degisim;
                if (oge.Adet <= 0)
                    sepet.Remove(oge);
                else if (oge.Adet > 20)
                    oge.Adet = 20;
                SepetServisi.SepetiKaydet(HttpContext.Session, sepet);
            }
            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Sil(string anahtar, string? donusUrl = null)
        {
            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            sepet.RemoveAll(x => x.Anahtar == anahtar);
            SepetServisi.SepetiKaydet(HttpContext.Session, sepet);
            TempData["Basari"] = "Ürün sepetten çıkarıldı.";
            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Temizle()
        {
            SepetServisi.SepetiTemizle(HttpContext.Session);
            TempData["Basari"] = "Sepetiniz temizlendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SiparisiOnayla(string? teslimatAdresi, string? odemeYontemi, string? siparisNotu) // [HOCA SORABİLİR]: Sepetteki tüm ürünleri kupon indirimiyle tek Siparis + SiparisDetaylari olarak kaydeder
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null) return RedirectToAction("GirisYap", "Hesap");

            var sepet = SepetServisi.SepetiGetir(HttpContext.Session);
            if (!sepet.Any())
            {
                TempData["Hata"] = "Sepetiniz boş. Sipariş vermek için önce ürün ekleyin.";
                return RedirectToAction(nameof(Index));
            }

            // Sepetteki ürünlerin menüde hâlâ aktif (Soft Delete edilmemiş) olduğunu doğrula
            var sepetYemekIdleri = sepet.Select(x => x.YemekId).Distinct().ToList();
            var aktifYemekIdleri = await _veri.Yemekler
                .Include(y => y.Kategori)
                .Where(y => sepetYemekIdleri.Contains(y.Id) && !y.IsDeleted && y.Kategori != null && !y.Kategori.IsDeleted)
                .Select(y => y.Id)
                .ToListAsync();

            var kaldirilanlar = sepet.Where(x => !aktifYemekIdleri.Contains(x.YemekId)).ToList();
            if (kaldirilanlar.Any())
            {
                var adlar = string.Join(", ", kaldirilanlar.Select(x => x.YemekAdi).Distinct());
                sepet.RemoveAll(x => !aktifYemekIdleri.Contains(x.YemekId));
                SepetServisi.SepetiKaydet(HttpContext.Session, sepet);
                TempData["Hata"] = $"Menüden kaldırılan ürün(ler) sepetinizden çıkarıldı: {adlar}. Lütfen sepetinizi kontrol edip tekrar onaylayın.";
                return RedirectToAction(nameof(Index));
            }

            var adres = string.IsNullOrWhiteSpace(teslimatAdresi) ? kullanici.Adres : teslimatAdresi.Trim();
            if (string.IsNullOrWhiteSpace(adres))
            {
                TempData["Hata"] = "Lütfen teslimat adresini giriniz.";
                return RedirectToAction(nameof(Index));
            }

            var beklemedeDurum = await _veri.Durumlar.FirstOrDefaultAsync(d => d.DurumAdi == OnayKurallari.Beklemede)
                                 ?? await _veri.Durumlar.FirstAsync();

            var gecerliOdemeler = new[] { "Kapıda Kredi Kartı", "Kapıda Nakit", "Online / Havale (Dekontlu)" };
            var secilenOdeme = gecerliOdemeler.Contains(odemeYontemi) ? odemeYontemi! : "Kapıda Kredi Kartı";

            decimal araToplam = sepet.Sum(x => x.SatirToplam);
            var kuponKodu = SepetServisi.KuponGetir(HttpContext.Session);
            var kupon = await KuponBul(kuponKodu);
            bool ilkSiparis = await IlkSiparisMi(kullanici);
            var (indirim, _, _) = kupon != null
                ? SepetServisi.KuponHesapla(kupon, araToplam, ilkSiparis)
                : (0m, null, null);
            decimal genelToplam = Math.Max(0m, araToplam - indirim);

            var yeniSiparis = new Siparis
            {
                KullaniciId = kullanici.Id,
                SiparisTarihi = DateTime.Now,
                TeslimatAdresi = adres,
                DurumId = beklemedeDurum.Id,
                OdemeYontemi = secilenOdeme,
                SiparisNotu = string.IsNullOrWhiteSpace(siparisNotu) ? null : siparisNotu.Trim(),
                KuponKodu = indirim > 0 ? kupon?.Kod : null,
                IndirimTutari = indirim,
                ToplamTutar = genelToplam,
                SiparisDetaylari = sepet.Select(x => new SiparisDetay
                {
                    YemekId = x.YemekId,
                    Adet = x.Adet,
                    BirimFiyat = x.BirimToplam,
                    EkstraUcret = x.EkstraUcret,
                    CikarilanMalzemeler = x.CikarilanMalzemeler,
                    EklenenMalzemeler = x.EklenenMalzemeler
                }).ToList()
            };

            _veri.Siparisler.Add(yeniSiparis);
            await _veri.SaveChangesAsync();

            SepetServisi.SepetiTemizle(HttpContext.Session);
            TempData["Basari"] = $"#{yeniSiparis.Id} numaralı siparişiniz ({yeniSiparis.SiparisDetaylari.Count} çeşit ürün, {yeniSiparis.ToplamTutar:N2} ₺) başarıyla oluşturuldu!";
            return RedirectToAction("GecmisSiparislerim", "Siparis");
        }
    }
}
