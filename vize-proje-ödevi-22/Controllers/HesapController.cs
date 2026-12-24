using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Controllers
{
    public class HesapController : Controller
    {
        private readonly VeritabaniBaglantisi _veri;

        public HesapController(VeritabaniBaglantisi veri)
        {
            _veri = veri;
        }

        public IActionResult GirisYap() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GirisYap(string eposta, string sifre) // [HOCA SORABİLİR]: Giriş işlemi - şifre SHA256 özeti ile veritabanında doğrulanır
        {
            if (string.IsNullOrWhiteSpace(eposta) || string.IsNullOrWhiteSpace(sifre))
            {
                ViewBag.Hata = "Lütfen e-posta ve şifre alanlarını doldurun.";
                return View();
            }

            var sifreOzet = SifreYardimcisi.OzetOlustur(sifre);
            var kullanici = await _veri.Kullanicilar
                .Include(k => k.Rol)
                .FirstOrDefaultAsync(k => k.Eposta == eposta && k.SifreOzet == sifreOzet);

            if (kullanici != null)
            {
                await OturumAc(kullanici, kullanici.Rol?.RolAdi ?? "Kullanici");

                if (kullanici.Rol?.RolAdi == "Yonetici")
                    return RedirectToAction("Index", "Yonetici");

                return RedirectToAction("Index", "AnaSayfa");
            }

            ViewBag.Hata = "E-posta veya şifre hatalı!";
            return View();
        }

        public IActionResult KayitOl() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KayitOl(string? adSoyad, string eposta, string sifre, string? sifreTekrar, string? adres) // [HOCA SORABİLİR]: Yeni üye kaydı - varsayılan Kullanici rolü atanır, şifre hashlenir
        {
            if (string.IsNullOrWhiteSpace(eposta) || string.IsNullOrWhiteSpace(sifre))
            {
                ViewBag.Hata = "E-posta ve şifre alanları zorunludur!";
                return View();
            }

            if (!string.IsNullOrEmpty(sifreTekrar) && sifre != sifreTekrar)
            {
                ViewBag.Hata = "Girdiğiniz şifreler uyuşmuyor!";
                return View();
            }

            if (await _veri.Kullanicilar.AnyAsync(k => k.Eposta == eposta))
            {
                ViewBag.Hata = "Bu e-posta adresi zaten sistemde kayıtlı!";
                return View();
            }

            var standartRol = await _veri.Roller.FirstAsync(r => r.RolAdi == "Kullanici");
            var yeniKullanici = new Kullanici
            {
                AdSoyad = string.IsNullOrWhiteSpace(adSoyad) ? eposta.Split('@')[0] : adSoyad,
                Eposta = eposta,
                SifreOzet = SifreYardimcisi.OzetOlustur(sifre),
                Adres = adres ?? "Adres belirtilmedi",
                RolId = standartRol.Id
            };

            _veri.Kullanicilar.Add(yeniKullanici);
            await _veri.SaveChangesAsync();

            await OturumAc(yeniKullanici, "Kullanici");
            return RedirectToAction("Index", "AnaSayfa");
        }

        private async Task<Kullanici?> AktifKullaniciyiGetir()
        {
            var eposta = User.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrEmpty(eposta))
            {
                var k = await _veri.Kullanicilar.Include(x => x.Rol).FirstOrDefaultAsync(x => x.Eposta == eposta);
                if (k != null) return k;
            }
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(claimId, out int kullaniciId))
                return await _veri.Kullanicilar.Include(x => x.Rol).FirstOrDefaultAsync(x => x.Id == kullaniciId);
            return null;
        }

        // YENİ SAYFA: MÜŞTERİ PROFİL, ADRES VE ŞİFRE GÜNCELLEME
        [Authorize]
        public async Task<IActionResult> Profilim()
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction(nameof(GirisYap));
            }
            return View(kullanici);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProfilGuncelle(string adSoyad, string eposta, string? adres) // [HOCA SORABİLİR]: Profil ve adres güncelleme + oturum çerezini (Cookie) yenileme
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction(nameof(GirisYap));
            }

            if (string.IsNullOrWhiteSpace(adSoyad) || string.IsNullOrWhiteSpace(eposta))
            {
                TempData["Hata"] = "Ad Soyad ve E-posta alanları boş bırakılamaz.";
                return RedirectToAction(nameof(Profilim));
            }

            var temizEposta = eposta.Trim();
            // Başka bir kullanıcı aynı e-postayı kullanıyor mu?
            if (await _veri.Kullanicilar.AnyAsync(k => k.Eposta == temizEposta && k.Id != kullanici.Id))
            {
                TempData["Hata"] = "Bu e-posta adresi başka bir hesap tarafından kullanılıyor.";
                return RedirectToAction(nameof(Profilim));
            }

            kullanici.AdSoyad = adSoyad.Trim();
            kullanici.Eposta = temizEposta;
            kullanici.Adres = adres?.Trim();
            await _veri.SaveChangesAsync();

            // Sağ üstteki kullanıcı adını güncellemek için oturumu yenile
            await OturumAc(kullanici, kullanici.Rol?.RolAdi ?? "Kullanici");

            TempData["Basari"] = "Profil ve teslimat adresi bilgileriniz başarıyla güncellendi.";
            return RedirectToAction(nameof(Profilim));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SifreDegistir(string mevcutSifre, string yeniSifre, string yeniSifreTekrar) // [HOCA SORABİLİR]: Mevcut şifre doğrulanıp yeni şifre SHA256 ile güncellenir
        {
            var kullanici = await AktifKullaniciyiGetir();
            if (kullanici == null)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction(nameof(GirisYap));
            }

            if (string.IsNullOrWhiteSpace(mevcutSifre) || string.IsNullOrWhiteSpace(yeniSifre))
            {
                TempData["Hata"] = "Lütfen tüm şifre alanlarını doldurun.";
                return RedirectToAction(nameof(Profilim));
            }

            if (kullanici.SifreOzet != SifreYardimcisi.OzetOlustur(mevcutSifre))
            {
                TempData["Hata"] = "Mevcut şifrenizi yanlış girdiniz!";
                return RedirectToAction(nameof(Profilim));
            }

            if (yeniSifre != yeniSifreTekrar)
            {
                TempData["Hata"] = "Yeni şifre ve tekrarı birbiriyle uyuşmuyor!";
                return RedirectToAction(nameof(Profilim));
            }

            kullanici.SifreOzet = SifreYardimcisi.OzetOlustur(yeniSifre);
            await _veri.SaveChangesAsync();

            TempData["Basari"] = "Şifreniz güvenli bir şekilde değiştirildi.";
            return RedirectToAction(nameof(Profilim));
        }

        private async Task OturumAc(Kullanici kullanici, string rolAdi) // [HOCA SORABİLİR]: Claim'ler (Id, Ad, Eposta, Rol) oluşturulup Cookie ile oturum açılır
        {
            var talepler = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, kullanici.Id.ToString()),
                new Claim(ClaimTypes.Name, kullanici.AdSoyad),
                new Claim(ClaimTypes.Email, kullanici.Eposta),
                new Claim(ClaimTypes.Role, rolAdi)
            };

            var kimlik = new ClaimsIdentity(talepler, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(kimlik));
        }

        public async Task<IActionResult> CikisYap()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "AnaSayfa");
        }

        public IActionResult ErisimReddedildi() => View();
    }
}