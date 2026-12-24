using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Controllers
{
    public class AnaSayfaController : Controller
    {
        private readonly VeritabaniBaglantisi _veri;

        public AnaSayfaController(VeritabaniBaglantisi veri)
        {
            _veri = veri;
        }

        [HttpGet] // [HOCA SORABİLİR]: Filtreler GET ile gider, URL'de (QueryString) görünür ve yenilenince bozulmaz
        public async Task<IActionResult> Index(string? arama, int? kategoriId, decimal? minFiyat, decimal? maxFiyat, string? siralama)
        {
            var sorgu = _veri.Yemekler
                .Include(y => y.Kategori) // [HOCA SORABİLİR]: İlişkili Kategori tablosunu tek sorguda çeker (NullReference önler)
                .Where(y => !y.IsDeleted && y.Kategori != null && !y.Kategori.IsDeleted) // [HOCA SORABİLİR]: Soft Delete - sadece silinmemiş kayıtlar
                .AsQueryable(); // [HOCA SORABİLİR]: IQueryable ile filtreler bellekte değil SQL veritabanında çalışır

            if (!string.IsNullOrWhiteSpace(arama))
            {
                sorgu = sorgu.Where(y => y.Ad.Contains(arama) ||
                                         (y.Aciklama != null && y.Aciklama.Contains(arama)) ||
                                         (y.Malzemeler != null && y.Malzemeler.Contains(arama)));
            }

            if (kategoriId.HasValue && kategoriId.Value > 0)
                sorgu = sorgu.Where(y => y.KategoriId == kategoriId.Value);

            if (minFiyat.HasValue)
                sorgu = sorgu.Where(y => y.Fiyat >= minFiyat.Value);

            if (maxFiyat.HasValue)
                sorgu = sorgu.Where(y => y.Fiyat <= maxFiyat.Value);

            sorgu = siralama switch
            {
                "fiyat_artan" => sorgu.OrderBy(y => y.Fiyat),
                "fiyat_azalan" => sorgu.OrderByDescending(y => y.Fiyat),
                "yeni" => sorgu.OrderByDescending(y => y.Id),
                _ => sorgu.OrderBy(y => y.Ad)
            };

            var gorunumModeli = new AnaSayfaGorunumModeli // [HOCA SORABİLİR]: ViewBag karmaşası yerine düzenli ViewModel kullanımı
            {
                ToplamYemekSayisi = await _veri.Yemekler.CountAsync(y => !y.IsDeleted),
                ToplamKategoriSayisi = await _veri.Kategoriler.CountAsync(k => !k.IsDeleted),
                ToplamSiparisSayisi = await _veri.Siparisler.CountAsync(),
                AktifSiparisSayisi = await _veri.Siparisler
                    .CountAsync(s => s.Durum != null
                        && s.Durum.DurumAdi != "Teslim Edildi"
                        && s.Durum.DurumAdi != OnayKurallari.Reddedildi
                        && s.Durum.DurumAdi != OnayKurallari.IptalEdildi),

                Kategoriler = await _veri.Kategoriler.Where(k => !k.IsDeleted).OrderBy(k => k.Ad).ToListAsync(),
                AramaMetni = arama,
                SeciliKategoriId = kategoriId,
                MinFiyat = minFiyat,
                MaxFiyat = maxFiyat,
                Siralama = siralama,

                Yemekler = await sorgu.ToListAsync(), // [HOCA SORABİLİR]: Tüm Where şartları eklendikten sonra SQL burada çalışır
                SonEklenenYemekler = await _veri.Yemekler
                    .Include(y => y.Kategori)
                    .Where(y => !y.IsDeleted && y.Kategori != null && !y.Kategori.IsDeleted)
                    .OrderByDescending(y => y.Id)
                    .Take(5)
                    .ToListAsync()
            };

            ViewBag.AktifKuponlar = await _veri.IndirimKuponlari
                .Where(k => !k.IsDeleted && k.AktifMi && (!k.BitisTarihi.HasValue || k.BitisTarihi.Value >= DateTime.Today))
                .OrderByDescending(k => k.HosGeldinHediyesiMi)
                .ThenBy(k => k.MinimumTutar)
                .ToListAsync();

            bool ilkSiparisMi = true;
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var eposta = User.FindFirstValue(ClaimTypes.Email);
                var kullanici = !string.IsNullOrEmpty(eposta)
                    ? await _veri.Kullanicilar.FirstOrDefaultAsync(k => k.Eposta == eposta)
                    : null;
                if (kullanici != null)
                {
                    ilkSiparisMi = !await _veri.Siparisler
                        .Include(s => s.Durum)
                        .AnyAsync(s => s.KullaniciId == kullanici.Id
                            && s.Durum != null
                            && s.Durum.DurumAdi != OnayKurallari.IptalEdildi
                            && s.Durum.DurumAdi != OnayKurallari.Reddedildi);
                }
            }
            ViewBag.IlkSiparisMi = ilkSiparisMi;

            return View(gorunumModeli);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Hata()
        {
            return View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}