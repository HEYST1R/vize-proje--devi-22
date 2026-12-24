using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;
using vize_proje_ödevi_22.Servisler;

namespace vize_proje_ödevi_22.Controllers
{
    public class YoneticiController : Controller
    {
        private readonly VeritabaniBaglantisi _veri;
        private readonly RaporServisi _rapor;
        private readonly IWebHostEnvironment _ortam;

        public YoneticiController(VeritabaniBaglantisi veri, RaporServisi rapor, IWebHostEnvironment ortam)
        {
            _veri = veri;
            _rapor = rapor;
            _ortam = ortam;
        }

        private async Task<Kullanici?> AktifKullaniciyiGetir()
        {
            var eposta = User.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrEmpty(eposta))
            {
                var k = await _veri.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == eposta);
                if (k != null) return k;
            }
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(claimId, out int id))
                return await _veri.Kullanicilar.FindAsync(id);
            return null;
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> Index()
        {
            ViewBag.ToplamSiparis = await _veri.Siparisler.CountAsync();
            ViewBag.BekleyenSiparis = await _veri.Siparisler.CountAsync(s => s.Durum!.DurumAdi == OnayKurallari.Beklemede);
            ViewBag.ToplamYemek = await _veri.Yemekler.CountAsync(y => !y.IsDeleted);
            ViewBag.ToplamKategori = await _veri.Kategoriler.CountAsync(k => !k.IsDeleted);
            ViewBag.ToplamKullanici = await _veri.Kullanicilar.CountAsync();
            ViewBag.ToplamBelge = await _veri.Belgeler.CountAsync();
            ViewBag.AktifKuponSayisi = await _veri.IndirimKuponlari.CountAsync(k => !k.IsDeleted && k.AktifMi);
            ViewBag.SilinenKayitSayisi = await _veri.Yemekler.CountAsync(y => y.IsDeleted)
                                       + await _veri.Kategoriler.CountAsync(k => k.IsDeleted)
                                       + await _veri.IndirimKuponlari.CountAsync(k => k.IsDeleted);
            return View();
        }

        private IQueryable<Siparis> SiparisSorgusu(SiparisFiltreModeli filtre)
        {
            var sorgu = _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.Kullanici)
                .Include(s => s.Belgeler)
                .AsQueryable();
            return filtre.Uygula(sorgu);
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> SiparisYonetimi([FromQuery] SiparisFiltreModeli filtre)
        {
            ViewBag.Durumlar = await _veri.Durumlar.ToListAsync();
            ViewBag.Filtre = filtre;
            ViewBag.BekleyenSayisi = await _veri.Siparisler.CountAsync(s => s.Durum!.DurumAdi == OnayKurallari.Beklemede);

            var siparisler = await SiparisSorgusu(filtre).ToListAsync();
            return View(siparisler);
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SiparisDurumGuncelle(int siparisId, int durumId, string? redSebebi, string? donusUrl) // [HOCA SORABİLİR]: Yönetici sipariş onay/red/aşama güncelleme (Reddedildi ise sebep zorunlu)
        {
            var siparis = await _veri.Siparisler.FindAsync(siparisId);
            var durum = await _veri.Durumlar.FindAsync(durumId);
            if (siparis != null && durum != null)
            {
                if (durum.DurumAdi == OnayKurallari.Reddedildi && string.IsNullOrWhiteSpace(redSebebi))
                {
                    TempData["Hata"] = "Siparişi reddetmek için reddetme sebebini yazmanız zorunludur.";
                    if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                        return LocalRedirect(donusUrl);
                    return RedirectToAction(nameof(SiparisYonetimi));
                }

                siparis.DurumId = durumId;
                siparis.RedSebebi = durum.DurumAdi == OnayKurallari.Reddedildi ? redSebebi!.Trim() : null;
                await _veri.SaveChangesAsync();
                TempData["Basari"] = $"#{siparis.Id} numaralı siparişin durumu '{durum.DurumAdi}' olarak güncellendi.";
            }
            else
            {
                TempData["Hata"] = "Sipariş veya durum bulunamadı.";
            }

            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction(nameof(SiparisYonetimi));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> FaturaYukle(int siparisId, IFormFile? dosya, string? donusUrl)
        {
            var siparis = await _veri.Siparisler.FindAsync(siparisId);
            if (siparis == null || dosya == null || dosya.Length == 0)
            {
                TempData["Hata"] = "Lütfen geçerli bir fatura dosyası seçiniz.";
                return !string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl) ? LocalRedirect(donusUrl) : RedirectToAction(nameof(SiparisYonetimi));
            }

            if (dosya.Length > OnayKurallari.AzamiDosyaBoyutu)
            {
                TempData["Hata"] = "Dosya boyutu maksimum 5 MB olabilir.";
                return !string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl) ? LocalRedirect(donusUrl) : RedirectToAction(nameof(SiparisYonetimi));
            }

            var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
            if (!OnayKurallari.IzinliUzantilar.Contains(uzanti))
            {
                TempData["Hata"] = "Sadece .pdf, .docx, .xlsx, .jpg ve .png formatları kabul edilmektedir.";
                return !string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl) ? LocalRedirect(donusUrl) : RedirectToAction(nameof(SiparisYonetimi));
            }

            var yonetici = await AktifKullaniciyiGetir();
            if (yonetici == null) return RedirectToAction("GirisYap", "Hesap");

            var klasor = Path.Combine(_ortam.ContentRootPath, OnayKurallari.YuklemeKlasoru);
            Directory.CreateDirectory(klasor);
            var benzersizAd = $"{Guid.NewGuid()}{uzanti}";
            await using (var akis = new FileStream(Path.Combine(klasor, benzersizAd), FileMode.Create))
                await dosya.CopyToAsync(akis);

            _veri.Belgeler.Add(new Belge
            {
                OrijinalDosyaAdi = Path.GetFileName(dosya.FileName),
                DosyaYolu = $"{OnayKurallari.YuklemeKlasoru}/{benzersizAd}",
                BelgeTuru = "Fatura",
                SiparisId = siparis.Id,
                YukleyenKullaniciId = yonetici.Id,
                YuklenmeTarihi = DateTime.Now
            });
            await _veri.SaveChangesAsync();

            TempData["Basari"] = $"#{siparis.Id} numaralı siparişe fatura belgesi yüklendi.";
            return !string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl) ? LocalRedirect(donusUrl) : RedirectToAction(nameof(SiparisYonetimi));
        }

        [Authorize(Roles = "Yonetici")] // [HOCA SORABİLİR]: Rol bazlı yetkilendirme - sadece Yonetici erişebilir
        public async Task<FileResult> ExcelIndir([FromQuery] SiparisFiltreModeli filtre) // [HOCA SORABİLİR]: Ekrandaki aktif filtrelerle aynı sorguyu çalıştırıp FileResult döner
        {
            var liste = await SiparisSorgusu(filtre).ToListAsync();
            var dosya = _rapor.SiparisListesiExcel(liste);
            return File(dosya, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Kayit_Listesi_{DateTime.Now:yyyyMMdd}.xlsx");
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<FileResult> PdfRaporIndir([FromQuery] SiparisFiltreModeli filtre)
        {
            var liste = await SiparisSorgusu(filtre).ToListAsync();
            string? durumAdi = (filtre.DurumId ?? 0) > 0
                ? (await _veri.Durumlar.FindAsync(filtre.DurumId!.Value))?.DurumAdi
                : null;

            var dosya = _rapor.SiparisListesiPdf(liste, filtre.Aciklama(durumAdi));
            return File(dosya, "application/pdf", $"Siparis_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
        }

        [Authorize(Roles = "Yonetici,Personel")]
        public async Task<IActionResult> AktifSiparisler(string? arama, int? durumId, string? gorunum)
        {
            var durumlar = await _veri.Durumlar.ToListAsync();
            ViewBag.Durumlar = durumlar;
            ViewBag.AramaMetni = arama;
            ViewBag.SeciliDurumId = durumId;
            ViewBag.Gorunum = string.IsNullOrWhiteSpace(gorunum) && !(durumId > 0) ? "aktif" : (gorunum ?? "");

            // Sekme sayaçları (Personel tüm durumları tek tıkla görebilsin)
            ViewBag.AktifSayisi = await _veri.Siparisler.CountAsync(s =>
                s.Durum!.DurumAdi != OnayKurallari.Reddedildi &&
                s.Durum.DurumAdi != OnayKurallari.IptalEdildi &&
                s.Durum.DurumAdi != "Teslim Edildi");
            ViewBag.TeslimSayisi = await _veri.Siparisler.CountAsync(s => s.Durum!.DurumAdi == "Teslim Edildi");
            ViewBag.IptalSayisi = await _veri.Siparisler.CountAsync(s => s.Durum!.DurumAdi == OnayKurallari.IptalEdildi);
            ViewBag.RedSayisi = await _veri.Siparisler.CountAsync(s => s.Durum!.DurumAdi == OnayKurallari.Reddedildi);
            ViewBag.TumuSayisi = await _veri.Siparisler.CountAsync();

            var sorgu = _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.Kullanici)
                .Include(s => s.SiparisDetaylari!)
                    .ThenInclude(sd => sd.Yemek)
                .AsQueryable();

            if (durumId.HasValue && durumId > 0)
            {
                sorgu = sorgu.Where(s => s.DurumId == durumId.Value);
            }
            else
            {
                sorgu = (gorunum ?? "aktif") switch
                {
                    "teslim" => sorgu.Where(s => s.Durum!.DurumAdi == "Teslim Edildi"),
                    "iptal" => sorgu.Where(s => s.Durum!.DurumAdi == OnayKurallari.IptalEdildi),
                    "red" => sorgu.Where(s => s.Durum!.DurumAdi == OnayKurallari.Reddedildi),
                    "tumu" => sorgu,
                    _ => sorgu.Where(s => s.Durum!.DurumAdi != OnayKurallari.Reddedildi
                                       && s.Durum.DurumAdi != OnayKurallari.IptalEdildi
                                       && s.Durum.DurumAdi != "Teslim Edildi")
                };
            }

            if (!string.IsNullOrWhiteSpace(arama))
                sorgu = sorgu.Where(s => s.Kullanici!.AdSoyad.Contains(arama) ||
                                         (s.TeslimatAdresi != null && s.TeslimatAdresi.Contains(arama)));

            var siparisler = await sorgu.OrderByDescending(s => s.SiparisTarihi).ToListAsync();
            return View(siparisler);
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici,Personel")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AktifSiparisAsamaGuncelle(int siparisId, int durumId, string? redSebebi, string? donusUrl) // [HOCA SORABİLİR]: Personel/Yönetici aşama güncelleme ve sebepli reddetme
        {
            var siparis = await _veri.Siparisler.FindAsync(siparisId);
            var durum = await _veri.Durumlar.FindAsync(durumId);
            if (siparis != null && durum != null)
            {
                if (durum.DurumAdi == OnayKurallari.Reddedildi && string.IsNullOrWhiteSpace(redSebebi))
                {
                    TempData["Hata"] = "Siparişi reddetmek için reddetme sebebini yazmanız zorunludur.";
                    if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                        return LocalRedirect(donusUrl);
                    return RedirectToAction(nameof(AktifSiparisler));
                }

                siparis.DurumId = durumId;
                siparis.RedSebebi = durum.DurumAdi == OnayKurallari.Reddedildi ? redSebebi!.Trim() : null;
                await _veri.SaveChangesAsync();
                TempData["Basari"] = $"#{siparis.Id} numaralı siparişin aşaması '{durum.DurumAdi}' olarak güncellendi.";
            }
            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction(nameof(AktifSiparisler));
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> YemekYonetimi(string? arama, int? kategoriId, decimal? minFiyat, decimal? maxFiyat)
        {
            ViewBag.Kategoriler = await _veri.Kategoriler.Where(k => !k.IsDeleted).OrderBy(k => k.Ad).ToListAsync();
            ViewBag.SilinenYemekSayisi = await _veri.Yemekler.CountAsync(y => y.IsDeleted);
            ViewBag.AramaMetni = arama;
            ViewBag.SeciliKategoriId = kategoriId;
            ViewBag.MinFiyat = minFiyat;
            ViewBag.MaxFiyat = maxFiyat;

            var sorgu = _veri.Yemekler
                .Include(y => y.Kategori)
                .Where(y => !y.IsDeleted)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(arama))
                sorgu = sorgu.Where(y => y.Ad.Contains(arama) ||
                                         (y.Aciklama != null && y.Aciklama.Contains(arama)) ||
                                         (y.Malzemeler != null && y.Malzemeler.Contains(arama)));
            if (kategoriId.HasValue && kategoriId > 0)
                sorgu = sorgu.Where(y => y.KategoriId == kategoriId.Value);
            if (minFiyat.HasValue)
                sorgu = sorgu.Where(y => y.Fiyat >= minFiyat.Value);
            if (maxFiyat.HasValue)
                sorgu = sorgu.Where(y => y.Fiyat <= maxFiyat.Value);

            return View(await sorgu.OrderBy(y => y.Kategori!.Ad).ThenBy(y => y.Ad).ToListAsync());
        }

        // Soft Delete erişim kontrolü: Silinmiş bir yemeğin detay/düzenleme sayfasına URL'den gidilirse 404 (NotFound) döner
        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> YemekDetay(int id)
        {
            var yemek = await _veri.Yemekler.Include(y => y.Kategori)
                .FirstOrDefaultAsync(y => y.Id == id && !y.IsDeleted);
            if (yemek == null) return NotFound(); // [HOCA SORABİLİR]: Soft Delete - silinen kayda URL'den gidilirse 404 döner
            ViewBag.Kategoriler = await _veri.Kategoriler.Where(k => !k.IsDeleted).OrderBy(k => k.Ad).ToListAsync();
            return View(yemek);
        }

        private static string KategoriyeGoreVarsayilanResim(string? kategoriAdi)
        {
            var ad = (kategoriAdi ?? "").ToLowerInvariant();
            if (ad.Contains("çorba") || ad.Contains("corba")) return "/images/yemekler/corba.svg";
            if (ad.Contains("ana yemek")) return "/images/yemekler/ana-yemek.svg";
            if (ad.Contains("aperatif")) return "/images/yemekler/aperatif.svg";
            if (ad.Contains("kebap") || ad.Contains("ızgara") || ad.Contains("izgara")) return "/images/yemekler/kebap.svg";
            if (ad.Contains("burger") || ad.Contains("fast")) return "/images/yemekler/burger.svg";
            if (ad.Contains("pide") || ad.Contains("lahmacun")) return "/images/yemekler/pide.svg";
            if (ad.Contains("makarna") || ad.Contains("fit") || ad.Contains("salata")) return "/images/yemekler/makarna.svg";
            if (ad.Contains("tatlı") || ad.Contains("tatli")) return "/images/yemekler/tatli.svg";
            if (ad.Contains("içecek") || ad.Contains("icecek")) return "/images/yemekler/icecek.svg";
            return "/images/yemekler/varsayilan.svg";
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> YemekEkle(string ad, string? aciklama, string? malzemeler, decimal fiyat, int kategoriId, string? resimYolu) // [HOCA SORABİLİR]: Menüye yeni yemek ekleme (Create)
        {
            var kategori = await _veri.Kategoriler.FirstOrDefaultAsync(k => k.Id == kategoriId && !k.IsDeleted);
            if (string.IsNullOrWhiteSpace(ad) || fiyat <= 0 || kategori == null)
            {
                TempData["Hata"] = "Yemek adı, 0'dan büyük bir fiyat ve geçerli bir kategori zorunludur.";
                return RedirectToAction(nameof(YemekYonetimi));
            }

            _veri.Yemekler.Add(new Yemek
            {
                Ad = ad.Trim(),
                Aciklama = aciklama,
                Malzemeler = malzemeler,
                Fiyat = fiyat,
                KategoriId = kategoriId,
                ResimYolu = string.IsNullOrWhiteSpace(resimYolu) ? KategoriyeGoreVarsayilanResim(kategori.Ad) : resimYolu.Trim()
            });
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{ad}' menüye eklendi.";
            return RedirectToAction(nameof(YemekYonetimi));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> YemekGuncelle(int id, string ad, string? aciklama, string? malzemeler, decimal fiyat, int kategoriId, string? resimYolu, string? donusUrl) // [HOCA SORABİLİR]: Yemek içeriği/fiyatı güncelleme (Update)
        {
            var yemek = await _veri.Yemekler.FirstOrDefaultAsync(y => y.Id == id && !y.IsDeleted);
            if (yemek == null) return NotFound();

            var kategori = await _veri.Kategoriler.FirstOrDefaultAsync(k => k.Id == kategoriId && !k.IsDeleted);
            if (string.IsNullOrWhiteSpace(ad) || fiyat <= 0 || kategori == null)
            {
                TempData["Hata"] = "Güncelleme yapılamadı: ad, 0'dan büyük fiyat ve geçerli bir kategori zorunludur.";
            }
            else
            {
                yemek.Ad = ad.Trim();
                yemek.Aciklama = aciklama;
                yemek.Malzemeler = malzemeler;
                yemek.Fiyat = fiyat;
                yemek.KategoriId = kategori.Id;
                if (!string.IsNullOrWhiteSpace(resimYolu))
                    yemek.ResimYolu = resimYolu.Trim();
                else if (string.IsNullOrWhiteSpace(yemek.ResimYolu))
                    yemek.ResimYolu = KategoriyeGoreVarsayilanResim(kategori.Ad);
                await _veri.SaveChangesAsync();
                TempData["Basari"] = $"{yemek.Ad} içeriği güncellendi.";
            }

            if (!string.IsNullOrEmpty(donusUrl) && Url.IsLocalUrl(donusUrl))
                return LocalRedirect(donusUrl);
            return RedirectToAction(nameof(YemekYonetimi));
        }

        // SOFT DELETE (Geçici Silme): Fiziksel Remove yerine IsDeleted = true ve DeletedAt kaydedilir
        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> YemekSil(int id)
        {
            var yemek = await _veri.Yemekler.FirstOrDefaultAsync(y => y.Id == id && !y.IsDeleted);
            if (yemek == null) return NotFound();

            yemek.IsDeleted = true; // [HOCA SORABİLİR]: Soft Delete - fiziksel Remove() yok, silindi işaretlenir
            yemek.DeletedAt = DateTime.Now; // [HOCA SORABİLİR]: Silinme zamanı kaydedilir
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{yemek.Ad}' geçici olarak silindi (Çöp Kutusu'ndan geri yüklenebilir).";
            return RedirectToAction(nameof(YemekYonetimi));
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> Kategoriler(string? arama)
        {
            ViewBag.AramaMetni = arama;
            ViewBag.SilinenKategoriSayisi = await _veri.Kategoriler.CountAsync(k => k.IsDeleted);
            var sorgu = _veri.Kategoriler
                .Include(k => k.Yemekler.Where(y => !y.IsDeleted))
                .Where(k => !k.IsDeleted)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(arama))
                sorgu = sorgu.Where(k => k.Ad.Contains(arama));
            return View(await sorgu.OrderBy(k => k.Ad).ToListAsync());
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriEkle(string ad)
        {
            if (string.IsNullOrWhiteSpace(ad))
                TempData["Hata"] = "Kategori adı boş olamaz.";
            else if (await _veri.Kategoriler.AnyAsync(k => !k.IsDeleted && k.Ad == ad.Trim()))
                TempData["Hata"] = "Bu isimde bir kategori zaten var.";
            else
            {
                _veri.Kategoriler.Add(new Kategori { Ad = ad.Trim() });
                await _veri.SaveChangesAsync();
                TempData["Basari"] = $"'{ad}' kategorisi eklendi.";
            }
            return RedirectToAction(nameof(Kategoriler));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriGuncelle(int id, string ad)
        {
            var kategori = await _veri.Kategoriler.FirstOrDefaultAsync(k => k.Id == id && !k.IsDeleted);
            if (kategori == null) return NotFound();
            var temizAd = (ad ?? "").Trim();
            if (string.IsNullOrWhiteSpace(temizAd))
            {
                TempData["Hata"] = "Kategori adı boş bırakılamaz.";
            }
            else if (await _veri.Kategoriler.AnyAsync(k => !k.IsDeleted && k.Ad == temizAd && k.Id != id))
            {
                TempData["Hata"] = $"'{temizAd}' adında başka bir kategori zaten var.";
            }
            else
            {
                kategori.Ad = temizAd;
                await _veri.SaveChangesAsync();
                TempData["Basari"] = "Kategori adı güncellendi.";
            }
            return RedirectToAction(nameof(Kategoriler));
        }

        // SOFT DELETE (Geçici Silme): Kategori fiziksel silinmez, IsDeleted = true yapılır
        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriSil(int id)
        {
            var kategori = await _veri.Kategoriler.FirstOrDefaultAsync(k => k.Id == id && !k.IsDeleted);
            if (kategori == null) return NotFound();

            kategori.IsDeleted = true;
            kategori.DeletedAt = DateTime.Now;
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{kategori.Ad}' kategorisi geçici olarak silindi (Çöp Kutusu'ndan geri yüklenebilir).";
            return RedirectToAction(nameof(Kategoriler));
        }

        // ============================================================
        //  SOFT DELETE: ÇÖP KUTUSU (SİLİNEN KAYITLAR) & GERİ YÜKLEME (RESTORE)
        // ============================================================
        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> CopKutusu()
        {
            ViewBag.SilinenKategoriler = await _veri.Kategoriler
                .Where(k => k.IsDeleted)
                .OrderByDescending(k => k.DeletedAt)
                .ToListAsync();

            ViewBag.SilinenKuponlar = await _veri.IndirimKuponlari
                .Where(k => k.IsDeleted)
                .OrderByDescending(k => k.DeletedAt)
                .ToListAsync();

            var silinenYemekler = await _veri.Yemekler
                .Include(y => y.Kategori)
                .Where(y => y.IsDeleted)
                .OrderByDescending(y => y.DeletedAt)
                .ToListAsync();

            return View(silinenYemekler);
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> YemekGeriYukle(int id) // [HOCA SORABİLİR]: Soft Delete Restore - IsDeleted=false yaparak Çöp Kutusu'ndan geri alır
        {
            var yemek = await _veri.Yemekler.Include(y => y.Kategori).FirstOrDefaultAsync(y => y.Id == id && y.IsDeleted);
            if (yemek == null) return NotFound();

            yemek.IsDeleted = false;
            yemek.DeletedAt = null;
            // Bağlı kategori de silinmişse ana listede görünmesi için onu da geri yükle
            if (yemek.Kategori != null && yemek.Kategori.IsDeleted)
            {
                yemek.Kategori.IsDeleted = false;
                yemek.Kategori.DeletedAt = null;
            }
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{yemek.Ad}' başarıyla geri yüklendi ve menüde tekrar aktif oldu.";
            return RedirectToAction(nameof(CopKutusu));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriGeriYukle(int id)
        {
            var kategori = await _veri.Kategoriler.FirstOrDefaultAsync(k => k.Id == id && k.IsDeleted);
            if (kategori == null) return NotFound();

            kategori.IsDeleted = false;
            kategori.DeletedAt = null;
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{kategori.Ad}' kategorisi başarıyla geri yüklendi.";
            return RedirectToAction(nameof(CopKutusu));
        }

        // ============================================================
        //  İNDİRİM KUPONU YÖNETİMİ (Hoş Geldin Hediyesi + Yüzde/Tutar + Alt Limit)
        // ============================================================
        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> KuponYonetimi(string? arama, string? tur, string? durum)
        {
            ViewBag.AramaMetni = arama;
            ViewBag.SeciliTur = tur;
            ViewBag.SeciliDurum = durum;
            ViewBag.SilinenKuponSayisi = await _veri.IndirimKuponlari.CountAsync(k => k.IsDeleted);

            var sorgu = _veri.IndirimKuponlari.Where(k => !k.IsDeleted).AsQueryable();

            if (!string.IsNullOrWhiteSpace(arama))
                sorgu = sorgu.Where(k => k.Kod.Contains(arama) || k.Aciklama.Contains(arama));

            if (tur == "Yuzde" || tur == "Tutar")
                sorgu = sorgu.Where(k => k.IndirimTuru == tur);
            else if (tur == "HosGeldin")
                sorgu = sorgu.Where(k => k.HosGeldinHediyesiMi);

            if (durum == "Aktif")
                sorgu = sorgu.Where(k => k.AktifMi);
            else if (durum == "Pasif")
                sorgu = sorgu.Where(k => !k.AktifMi);

            var kuponlar = await sorgu
                .OrderByDescending(k => k.HosGeldinHediyesiMi)
                .ThenByDescending(k => k.Id)
                .ToListAsync();
            return View(kuponlar);
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KuponEkle(string kod, string? aciklama, string indirimTuru, decimal indirimDegeri, decimal minimumTutar, bool hosGeldinHediyesiMi, bool aktifMi, DateTime? bitisTarihi) // [HOCA SORABİLİR]: Yeni indirim kuponu / Hoş Geldin Hediyesi oluşturma
        {
            var temizKod = (kod ?? "").Trim().ToUpperInvariant().Replace(" ", "");
            if (string.IsNullOrWhiteSpace(temizKod) || indirimDegeri <= 0 || minimumTutar < 0)
            {
                TempData["Hata"] = "Kupon kodu ve 0'dan büyük indirim değeri zorunludur.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            if (indirimTuru == "Yuzde" && indirimDegeri > 90)
            {
                TempData["Hata"] = "Yüzdelik indirim en fazla %90 olabilir.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            if (await _veri.IndirimKuponlari.AnyAsync(k => !k.IsDeleted && k.Kod == temizKod))
            {
                TempData["Hata"] = $"'{temizKod}' kodu zaten sistemde tanımlı.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            _veri.IndirimKuponlari.Add(new IndirimKuponu
            {
                Kod = temizKod,
                Aciklama = string.IsNullOrWhiteSpace(aciklama)
                    ? (hosGeldinHediyesiMi ? "Hoş Geldin Hediyesi İndirimi" : "Özel İndirim Kuponu")
                    : aciklama.Trim(),
                IndirimTuru = indirimTuru == "Tutar" ? "Tutar" : "Yuzde",
                IndirimDegeri = indirimDegeri,
                MinimumTutar = minimumTutar,
                HosGeldinHediyesiMi = hosGeldinHediyesiMi,
                AktifMi = aktifMi,
                BitisTarihi = bitisTarihi
            });
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{temizKod}' indirim kuponu oluşturuldu.";
            return RedirectToAction(nameof(KuponYonetimi));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KuponGuncelle(int id, string kod, string? aciklama, string indirimTuru, decimal indirimDegeri, decimal minimumTutar, bool hosGeldinHediyesiMi, bool aktifMi, DateTime? bitisTarihi)
        {
            var kupon = await _veri.IndirimKuponlari.FirstOrDefaultAsync(k => k.Id == id && !k.IsDeleted);
            if (kupon == null) return NotFound();

            var temizKod = (kod ?? "").Trim().ToUpperInvariant().Replace(" ", "");
            if (string.IsNullOrWhiteSpace(temizKod) || indirimDegeri <= 0 || minimumTutar < 0)
            {
                TempData["Hata"] = "Geçerli bir kupon kodu ve indirim değeri giriniz.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            if (indirimTuru == "Yuzde" && indirimDegeri > 90)
            {
                TempData["Hata"] = "Yüzdelik indirim en fazla %90 olabilir.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            if (await _veri.IndirimKuponlari.AnyAsync(k => !k.IsDeleted && k.Kod == temizKod && k.Id != id))
            {
                TempData["Hata"] = $"'{temizKod}' kodu başka bir kuponda kullanılıyor.";
                return RedirectToAction(nameof(KuponYonetimi));
            }

            kupon.Kod = temizKod;
            kupon.Aciklama = aciklama?.Trim() ?? "";
            kupon.IndirimTuru = indirimTuru == "Tutar" ? "Tutar" : "Yuzde";
            kupon.IndirimDegeri = indirimDegeri;
            kupon.MinimumTutar = minimumTutar;
            kupon.HosGeldinHediyesiMi = hosGeldinHediyesiMi;
            kupon.AktifMi = aktifMi;
            kupon.BitisTarihi = bitisTarihi;
            await _veri.SaveChangesAsync();

            TempData["Basari"] = $"'{kupon.Kod}' kuponu güncellendi.";
            return RedirectToAction(nameof(KuponYonetimi));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KuponSil(int id)
        {
            var kupon = await _veri.IndirimKuponlari.FirstOrDefaultAsync(k => k.Id == id && !k.IsDeleted);
            if (kupon == null) return NotFound();

            kupon.IsDeleted = true;
            kupon.DeletedAt = DateTime.Now;
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{kupon.Kod}' kuponu geçici olarak silindi (Çöp Kutusu'ndan geri yüklenebilir).";
            return RedirectToAction(nameof(KuponYonetimi));
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KuponGeriYukle(int id)
        {
            var kupon = await _veri.IndirimKuponlari.FirstOrDefaultAsync(k => k.Id == id && k.IsDeleted);
            if (kupon == null) return NotFound();

            kupon.IsDeleted = false;
            kupon.DeletedAt = null;
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{kupon.Kod}' kuponu geri yüklendi.";
            return RedirectToAction(nameof(CopKutusu));
        }

        [Authorize(Roles = "Yonetici")]
        public async Task<IActionResult> KullaniciRolYonetimi(string? arama, int? rolId)
        {
            var mevcutKullanici = await AktifKullaniciyiGetir();
            if (mevcutKullanici == null) return RedirectToAction("GirisYap", "Hesap");

            ViewBag.Roller = await _veri.Roller.ToListAsync();
            ViewBag.AramaMetni = arama;
            ViewBag.SeciliRolId = rolId;
            ViewBag.MevcutKullaniciId = mevcutKullanici.Id;
            ViewBag.MevcutKullaniciAnaAdminMi = mevcutKullanici.AnaAdminMi;

            var sorgu = _veri.Kullanicilar.Include(k => k.Rol).AsQueryable();
            if (!string.IsNullOrWhiteSpace(arama))
                sorgu = sorgu.Where(k => k.AdSoyad.Contains(arama) || k.Eposta.Contains(arama));
            if (rolId.HasValue && rolId > 0)
                sorgu = sorgu.Where(k => k.RolId == rolId.Value);

            return View(await sorgu.OrderByDescending(k => k.AnaAdminMi).ThenBy(k => k.AdSoyad).ToListAsync());
        }

        [HttpPost]
        [Authorize(Roles = "Yonetici")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RolAta(int kullaniciId, int rolId) // [HOCA SORABİLİR]: Kullanıcıya yetki verme/değiştirme (Ana Admin korumalı)
        {
            var mevcutYonetici = await AktifKullaniciyiGetir();
            var hedefKullanici = await _veri.Kullanicilar.Include(k => k.Rol).FirstOrDefaultAsync(k => k.Id == kullaniciId);
            var yeniRol = await _veri.Roller.FindAsync(rolId);

            if (mevcutYonetici == null || hedefKullanici == null || yeniRol == null)
                return RedirectToAction(nameof(KullaniciRolYonetimi));

            int mevcutYoneticiId = mevcutYonetici.Id;

            if (hedefKullanici.AnaAdminMi) // [HOCA SORABİLİR]: Ana Admin yetkisi koruması (kimse düşüremez)
            {
                TempData["Hata"] = "Ana Admin yetkisi güvenlik gereği değiştirilemez veya düşürülemez!";
                return RedirectToAction(nameof(KullaniciRolYonetimi));
            }

            if (hedefKullanici.Id == mevcutYoneticiId && yeniRol.RolAdi != "Yonetici")
            {
                TempData["Hata"] = "Güvenlik gereği kendi yöneticilik yetkinizi kaldıramazsınız!";
                return RedirectToAction(nameof(KullaniciRolYonetimi));
            }

            if (!mevcutYonetici.AnaAdminMi) // [HOCA SORABİLİR]: Ana Admin dışındaki yöneticiler yönetici rolüne dokunamaz
            {
                if (hedefKullanici.Rol?.RolAdi == "Yonetici")
                {
                    TempData["Hata"] = "Sadece Ana Admin başka bir yöneticinin yetkisini değiştirebilir veya düşürebilir!";
                    return RedirectToAction(nameof(KullaniciRolYonetimi));
                }

                if (yeniRol.RolAdi == "Yonetici")
                {
                    TempData["Hata"] = "Sadece Ana Admin 'Yonetici' rolü atayabilir! Siz Personel veya Kullanici yetkisi verebilirsiniz.";
                    return RedirectToAction(nameof(KullaniciRolYonetimi));
                }
            }

            hedefKullanici.RolId = rolId;
            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"{hedefKullanici.AdSoyad} kullanıcısının yetkisi '{yeniRol.RolAdi}' olarak güncellendi.";
            return RedirectToAction(nameof(KullaniciRolYonetimi));
        }
    }
}