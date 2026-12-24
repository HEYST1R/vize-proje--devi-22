using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;
using vize_proje_ödevi_22.Servisler;

namespace vize_proje_ödevi_22.Controllers
{
    [Authorize]
    public class SiparisController : Controller
    {
        private readonly VeritabaniBaglantisi _veri;
        private readonly IWebHostEnvironment _ortam;
        private readonly RaporServisi _rapor;

        public SiparisController(VeritabaniBaglantisi veri, IWebHostEnvironment ortam, RaporServisi rapor)
        {
            _veri = veri;
            _ortam = ortam;
            _rapor = rapor;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HizliSiparisVer(int yemekId, int adet = 1)
            => await SiparisiKaydet(yemekId, adet);

        [HttpGet]
        public IActionResult Index() => RedirectToAction(nameof(GecmisSiparislerim));

        private async Task<Kullanici?> AktifKullaniciyiGetir()
        {
            var eposta = User.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrEmpty(eposta))
            {
                var epostaIleBulunan = await _veri.Kullanicilar.FirstOrDefaultAsync(k => k.Eposta == eposta);
                if (epostaIleBulunan != null) return epostaIleBulunan;
            }

            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(claimId, out int kullaniciId))
                return await _veri.Kullanicilar.FindAsync(kullaniciId);
            return null;
        }

        private async Task<IActionResult> SiparisiKaydet(int secilenYemekId, int adet)
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null)
            {
                TempData["Hata"] = "Oturum süreniz dolmuş, lütfen tekrar giriş yapınız.";
                return RedirectToAction("GirisYap", "Hesap");
            }

            var yemek = await _veri.Yemekler.FirstOrDefaultAsync(y => y.Id == secilenYemekId && !y.IsDeleted);
            if (yemek == null)
            {
                TempData["Hata"] = "Seçilen yemek menüde bulunamadı.";
                return RedirectToAction("Index", "AnaSayfa");
            }

            var beklemedeDurum = await _veri.Durumlar.FirstOrDefaultAsync(d => d.DurumAdi == OnayKurallari.Beklemede)
                                 ?? await _veri.Durumlar.FirstAsync();

            adet = Math.Clamp(adet, 1, 20);

            var yeniSiparis = new Siparis
            {
                KullaniciId = kullanici.Id,
                SiparisTarihi = DateTime.Now,
                ToplamTutar = yemek.Fiyat * adet,
                TeslimatAdresi = string.IsNullOrWhiteSpace(kullanici.Adres) ? "Adres belirtilmedi" : kullanici.Adres,
                DurumId = beklemedeDurum.Id,
                SiparisDetaylari = new List<SiparisDetay>
                {
                    new SiparisDetay { YemekId = yemek.Id, Adet = adet, BirimFiyat = yemek.Fiyat }
                }
            };

            _veri.Siparisler.Add(yeniSiparis);
            await _veri.SaveChangesAsync();

            TempData["Basari"] = $"'{yemek.Ad}' ({adet} Adet) siparişiniz oluşturuldu! Belge yükleme, yönetici onayından sonra açılacaktır.";
            return RedirectToAction(nameof(GecmisSiparislerim));
        }

        public async Task<IActionResult> GecmisSiparislerim(int? durumId)
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null) return RedirectToAction("GirisYap", "Hesap");

            ViewBag.Durumlar = await _veri.Durumlar.ToListAsync();
            ViewBag.SeciliDurumId = durumId;

            var sorgu = _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.Belgeler)
                .Include(s => s.SiparisDetaylari!)
                    .ThenInclude(sd => sd.Yemek)
                .Where(s => s.KullaniciId == kullanici.Id);

            if (durumId.HasValue && durumId > 0)
                sorgu = sorgu.Where(s => s.DurumId == durumId.Value);

            var siparisler = await sorgu.OrderByDescending(s => s.SiparisTarihi).ToListAsync();
            return View(siparisler);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SiparisIptalEt(int siparisId, string? iptalSebebi) // [HOCA SORABİLİR]: Müşteri siparişi iptal eder (sadece Beklemede/Onaylandı iken ve sebep zorunlu)
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null) return RedirectToAction("GirisYap", "Hesap");

            if (string.IsNullOrWhiteSpace(iptalSebebi))
            {
                TempData["Hata"] = "Siparişi iptal etmek için iptal sebebini yazmanız zorunludur.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var siparis = await _veri.Siparisler
                .Include(s => s.Durum)
                .FirstOrDefaultAsync(s => s.Id == siparisId && s.KullaniciId == kullanici.Id);

            if (siparis == null || !OnayKurallari.MusteriIptalVeyaGuncellemeYapabilirMi(siparis.Durum?.DurumAdi))
            {
                TempData["Hata"] = "Bu sipariş hazırlanmaya başladığı veya tamamlandığı için artık iptal edilemez.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var iptalDurumu = await _veri.Durumlar.FirstOrDefaultAsync(d => d.DurumAdi == OnayKurallari.IptalEdildi);
            if (iptalDurumu == null)
            {
                iptalDurumu = new DurumReferans { DurumAdi = OnayKurallari.IptalEdildi, RozetRengi = "secondary" };
                _veri.Durumlar.Add(iptalDurumu);
                await _veri.SaveChangesAsync();
            }

            siparis.DurumId = iptalDurumu.Id;
            siparis.IptalSebebi = iptalSebebi.Trim();
            await _veri.SaveChangesAsync();

            TempData["Basari"] = $"#{siparis.Id} numaralı siparişiniz iptal edildi.";
            return RedirectToAction(nameof(GecmisSiparislerim));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SiparisGuncelle(int siparisId, string? teslimatAdresi, int[] detayIdler, int[] adetler) // [HOCA SORABİLİR]: Müşteri adres ve ürün adetlerini günceller, toplam tutar yeniden hesaplanır
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null) return RedirectToAction("GirisYap", "Hesap");

            var siparis = await _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.SiparisDetaylari)
                .FirstOrDefaultAsync(s => s.Id == siparisId && s.KullaniciId == kullanici.Id);

            if (siparis == null || !OnayKurallari.MusteriIptalVeyaGuncellemeYapabilirMi(siparis.Durum?.DurumAdi))
            {
                TempData["Hata"] = "Bu sipariş hazırlanmaya başladığı veya tamamlandığı için artık güncellenemez.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            if (string.IsNullOrWhiteSpace(teslimatAdresi))
            {
                TempData["Hata"] = "Teslimat adresi boş bırakılamaz.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            siparis.TeslimatAdresi = teslimatAdresi.Trim();

            if (siparis.SiparisDetaylari != null && detayIdler != null && adetler != null)
            {
                for (int i = 0; i < Math.Min(detayIdler.Length, adetler.Length); i++)
                {
                    var detay = siparis.SiparisDetaylari.FirstOrDefault(d => d.Id == detayIdler[i]);
                    if (detay != null)
                        detay.Adet = Math.Clamp(adetler[i], 1, 20);
                }
                decimal araToplam = siparis.SiparisDetaylari.Sum(d => d.BirimFiyat * d.Adet);
                decimal yeniIndirim = 0m;

                if (!string.IsNullOrWhiteSpace(siparis.KuponKodu))
                {
                    var kupon = await _veri.IndirimKuponlari.FirstOrDefaultAsync(k => k.Kod == siparis.KuponKodu);
                    if (kupon != null && araToplam >= kupon.MinimumTutar)
                    {
                        yeniIndirim = kupon.IndirimTuru == "Yuzde"
                            ? Math.Round(araToplam * (kupon.IndirimDegeri / 100m), 2)
                            : Math.Min(kupon.IndirimDegeri, araToplam);
                    }
                    else
                    {
                        siparis.KuponKodu = null;
                    }
                }

                siparis.IndirimTutari = yeniIndirim;
                siparis.ToplamTutar = Math.Max(0m, araToplam - yeniIndirim);
            }

            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"#{siparis.Id} numaralı siparişiniz güncellendi. Yeni tutar: {siparis.ToplamTutar:N2} ₺";
            return RedirectToAction(nameof(GecmisSiparislerim));
        }

        [HttpPost]
        [ValidateAntiForgeryToken] // [HOCA SORABİLİR]: CSRF saldırılarına karşı form güvenlik token'ı kontrolü
        [RequestSizeLimit(6 * 1024 * 1024)] // [HOCA SORABİLİR]: Sunucu seviyesinde dosya boyutu sınırı
        public async Task<IActionResult> BelgeYukle(int siparisId, IFormFile? dosya, string belgeTuru = "Dekont")
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null) return RedirectToAction("GirisYap", "Hesap");

            var siparis = await _veri.Siparisler
                .Include(s => s.Durum)
                .FirstOrDefaultAsync(s => s.Id == siparisId && s.KullaniciId == kullanici.Id);

            if (siparis == null || !OnayKurallari.BelgeYuklenebilirMi(siparis.Durum?.DurumAdi)) // [HOCA SORABİLİR]: Arayüz dışında sunucuda da onay durumu tekrar doğrulanır
            {
                TempData["Hata"] = "Belge yükleyebilmek için siparişinizin yönetici tarafından onaylanmış olması gerekir.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            if (dosya == null || dosya.Length == 0)
            {
                TempData["Hata"] = "Lütfen yüklenecek bir dosya seçiniz.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            if (dosya.Length > OnayKurallari.AzamiDosyaBoyutu) // [HOCA SORABİLİR]: Maksimum 5 MB dosya boyutu kuralı
            {
                TempData["Hata"] = "Dosya boyutu maksimum 5 MB olabilir.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
            if (!OnayKurallari.IzinliUzantilar.Contains(uzanti)) // [HOCA SORABİLİR]: Sadece .pdf, .docx, .xlsx, .jpg, .png kabul edilir
            {
                TempData["Hata"] = "Sadece .pdf, .docx, .xlsx, .jpg ve .png formatları kabul edilmektedir.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var klasor = Path.Combine(_ortam.ContentRootPath, OnayKurallari.YuklemeKlasoru); // [HOCA SORABİLİR]: wwwroot DIŞINDA saklanır, URL ile doğrudan erişilemez
            Directory.CreateDirectory(klasor);

            var benzersizAd = $"{Guid.NewGuid()}{uzanti}"; // [HOCA SORABİLİR]: Aynı adlı dosyalar çakışmasın diye Guid tabanlı isimlendirme
            await using (var akis = new FileStream(Path.Combine(klasor, benzersizAd), FileMode.Create))
            {
                await dosya.CopyToAsync(akis);
            }

            var tur = belgeTuru == "Fatura" ? "Fatura" : "Dekont";
            _veri.Belgeler.Add(new Belge
            {
                OrijinalDosyaAdi = Path.GetFileName(dosya.FileName),
                DosyaYolu = $"{OnayKurallari.YuklemeKlasoru}/{benzersizAd}",
                BelgeTuru = tur,
                SiparisId = siparis.Id,
                YukleyenKullaniciId = kullanici.Id,
                YuklenmeTarihi = DateTime.Now
            });

            await _veri.SaveChangesAsync();
            TempData["Basari"] = $"'{Path.GetFileName(dosya.FileName)}' ({tur}) başarıyla yüklendi.";
            return RedirectToAction(nameof(GecmisSiparislerim));
        }

        public async Task<IActionResult> BelgeIndir(int id)
        {
            var belge = await _veri.Belgeler.Include(b => b.Siparis).FirstOrDefaultAsync(b => b.Id == id);
            if (belge == null) return NotFound();

            var kullanici = await AktifKullaniciyiGetir();
            bool yetkili = User.IsInRole("Yonetici") || User.IsInRole("Personel") ||
                           (kullanici != null && belge.Siparis?.KullaniciId == kullanici.Id);
            if (!yetkili) return Forbid(); // [HOCA SORABİLİR]: Başkasının belgesini indirmeye çalışanlara 403 Yasak döner

            var goreliYol = belge.DosyaYolu.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var tamYol = Path.Combine(_ortam.ContentRootPath, goreliYol);
            if (!System.IO.File.Exists(tamYol))
                tamYol = Path.Combine(_ortam.WebRootPath ?? "", goreliYol);
            if (!System.IO.File.Exists(tamYol))
            {
                TempData["Hata"] = "Belge dosyası sunucuda bulunamadı.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var icerikTipi = Path.GetExtension(tamYol).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".jpg" => "image/jpeg",
                ".png" => "image/png",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                _ => "application/octet-stream"
            };
            return PhysicalFile(tamYol, icerikTipi, belge.OrijinalDosyaAdi);
        }

        public async Task<IActionResult> SiparisPdfIndir(int id)
        {
            var siparis = await _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.Kullanici)
                .Include(s => s.Belgeler)
                .Include(s => s.SiparisDetaylari!)
                    .ThenInclude(d => d.Yemek)
                .FirstOrDefaultAsync(s => s.Id == id);
            if (siparis == null) return NotFound();

            var kullanici = await AktifKullaniciyiGetir();
            bool yetkili = User.IsInRole("Yonetici") || User.IsInRole("Personel") ||
                           (kullanici != null && siparis.KullaniciId == kullanici.Id);
            if (!yetkili) return Forbid();

            var dosya = _rapor.SiparisDetayPdf(siparis);
            return File(dosya, "application/pdf", $"Siparis_{siparis.Id}_{DateTime.Now:yyyyMMdd}.pdf");
        }

        public async Task<IActionResult> FaturaIndir(int id)
        {
            var siparis = await _veri.Siparisler
                .Include(s => s.Durum)
                .Include(s => s.Kullanici)
                .Include(s => s.Belgeler)
                .Include(s => s.SiparisDetaylari!)
                    .ThenInclude(d => d.Yemek)
                .FirstOrDefaultAsync(s => s.Id == id);
            if (siparis == null) return NotFound();

            var kullanici = await AktifKullaniciyiGetir();
            bool yetkili = User.IsInRole("Yonetici") || User.IsInRole("Personel") ||
                           (kullanici != null && siparis.KullaniciId == kullanici.Id);
            if (!yetkili) return Forbid();

            if (!OnayKurallari.BelgeYuklenebilirMi(siparis.Durum?.DurumAdi))
            {
                TempData["Hata"] = "Fatura yalnızca onaylanmış siparişler için oluşturulabilir.";
                return RedirectToAction(nameof(GecmisSiparislerim));
            }

            var dosya = _rapor.SiparisFaturaPdf(siparis);
            return File(dosya, "application/pdf", $"Fatura_Siparis_{siparis.Id}_{DateTime.Now:yyyyMMdd}.pdf");
        }
    }
}