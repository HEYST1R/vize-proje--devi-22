using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;
using vize_proje_ödevi_22.Servisler;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(secenekler =>
{
    secenekler.ModelBinderProviders.Insert(0, new OndalikSayiBaglayiciSaglayici());
});

builder.Services.AddDbContext<VeritabaniBaglantisi>(secenekler => // [HOCA SORABİLİR]: Dependency Injection ile EF Core SQL Server bağlantısı
    secenekler.UseSqlServer(builder.Configuration.GetConnectionString("VarsayilanBaglanti")));

builder.Services.AddScoped<RaporServisi>(); // [HOCA SORABİLİR]: Excel/PDF servisi her HTTP isteğinde 1 kez üretilir (Scoped)

// Sepet için Session (Oturum) desteği
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(secenekler =>
{
    secenekler.IdleTimeout = TimeSpan.FromHours(2);
    secenekler.Cookie.HttpOnly = true;
    secenekler.Cookie.IsEssential = true;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(secenekler =>
    {
        secenekler.LoginPath = "/Hesap/GirisYap";
        secenekler.AccessDeniedPath = "/Hesap/ErisimReddedildi";
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/AnaSayfa/Hata");
}

var turkce = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(turkce),
    SupportedCultures = new[] { turkce },
    SupportedUICultures = new[] { turkce }
});

app.UseStaticFiles();
app.UseRouting();
app.UseSession(); // [HOCA SORABİLİR]: Sepet verisini oturumda tutmak için Middleware (UseRouting'den sonra olmalı)

app.UseAuthentication(); // [HOCA SORABİLİR]: Kimlik doğrulama (kim girdi?) - UseAuthorization'dan ÖNCE gelmeli
app.UseAuthorization();  // [HOCA SORABİLİR]: Yetkilendirme (hangi role izin var?)

using (var kapsam = app.Services.CreateScope())
{
    var veri = kapsam.ServiceProvider.GetRequiredService<VeritabaniBaglantisi>();

    if (app.Configuration.GetValue<bool>("VeritabaniniHerAcilistaSifirla"))
        veri.Database.EnsureDeleted();

    veri.Database.EnsureCreated();
    EksikSutunlariEkle(veri);

    if (!veri.Roller.Any())
    {
        veri.Roller.AddRange(
            new Rol { RolAdi = "Yonetici" },
            new Rol { RolAdi = "Personel" },
            new Rol { RolAdi = "Kullanici" }
        );
        veri.SaveChanges();
    }

    if (!veri.Durumlar.Any())
    {
        veri.Durumlar.AddRange(
            new DurumReferans { DurumAdi = "Beklemede", RozetRengi = "warning" },
            new DurumReferans { DurumAdi = "Onaylandı", RozetRengi = "primary" },
            new DurumReferans { DurumAdi = "Hazırlanıyor", RozetRengi = "info" },
            new DurumReferans { DurumAdi = "Yola Çıktı", RozetRengi = "dark" },
            new DurumReferans { DurumAdi = "Teslim Edildi", RozetRengi = "success" },
            new DurumReferans { DurumAdi = "Reddedildi", RozetRengi = "danger" },
            new DurumReferans { DurumAdi = "İptal Edildi", RozetRengi = "secondary" }
        );
        veri.SaveChanges();
    }
    else if (!veri.Durumlar.Any(d => d.DurumAdi == OnayKurallari.IptalEdildi))
    {
        veri.Durumlar.Add(new DurumReferans { DurumAdi = OnayKurallari.IptalEdildi, RozetRengi = "secondary" });
        veri.SaveChanges();
    }

    var yoneticiRolu = veri.Roller.First(r => r.RolAdi == "Yonetici");
    var personelRolu = veri.Roller.First(r => r.RolAdi == "Personel");
    var kullaniciRolu = veri.Roller.First(r => r.RolAdi == "Kullanici");
    var hazirlaniyorDurumu = veri.Durumlar.First(d => d.DurumAdi == "Hazırlanıyor");

    if (!veri.Kullanicilar.Any())
    {
        var yonetici = new Kullanici
        {
            AdSoyad = "Sistem Yöneticisi (Ana Admin)",
            Eposta = "admin@yemek.com",
            SifreOzet = SifreYardimcisi.OzetOlustur("1234"),
            RolId = yoneticiRolu.Id,
            Adres = "Merkez Şube",
            AnaAdminMi = true
        };

        var personel = new Kullanici
        {
            AdSoyad = "Mehmet Kurye (Personel)",
            Eposta = "personel@yemek.com",
            SifreOzet = SifreYardimcisi.OzetOlustur("1234"),
            RolId = personelRolu.Id,
            Adres = "Operasyon Birimi"
        };

        var kullanici = new Kullanici
        {
            AdSoyad = "Ahmet Yılmaz",
            Eposta = "user@yemek.com",
            SifreOzet = SifreYardimcisi.OzetOlustur("1234"),
            RolId = kullaniciRolu.Id,
            Adres = "Atatürk Mah. No:14 Kemalpaşa / İzmir"
        };

        veri.Kullanicilar.AddRange(yonetici, personel, kullanici);
        veri.SaveChanges();

        var kebap = new Kategori { Ad = "Kebap & Izgara" };
        var burger = new Kategori { Ad = "Burger & Fast Food" };
        var pide = new Kategori { Ad = "Pide & Lahmacun" };
        var makarna = new Kategori { Ad = "Makarna & Fit" };
        var tatli = new Kategori { Ad = "Tatlılar" };
        var icecek = new Kategori { Ad = "İçecekler" };
        veri.Kategoriler.AddRange(kebap, burger, pide, makarna, tatli, icecek);
        veri.SaveChanges();

        var iskender = new Yemek { Ad = "İskender Kebap", Aciklama = "Kızgın tereyağı, özel domates sosu ve süzme yoğurt ile", Malzemeler = "Yaprak Döner, Tırnak Pide, Tereyağı, Yoğurt", Fiyat = 340, KategoriId = kebap.Id };
        var adana = new Yemek { Ad = "Adana Kebap Dürüm / Porsiyon", Aciklama = "Zırh kıyması, közlenmiş biber, domates ve sumaklı soğan", Malzemeler = "Kuzu Kıyma, Kapya Biber, Lavaş, Sumak", Fiyat = 295, KategoriId = kebap.Id };
        var tavukSis = new Yemek { Ad = "Soslu Tavuk Şiş", Aciklama = "Özel baharatlarla marine edilmiş ızgara tavuk şiş ve pilav", Malzemeler = "Tavuk Göğüs, Bulgur Pilavı, Köz Domates", Fiyat = 245, KategoriId = kebap.Id };
        var smashBurger = new Yemek { Ad = "Double Smash Burger Menü", Aciklama = "Çift kat mühürlenmiş köfte, cheddar, karamelize soğan ve patates", Malzemeler = "Dana Köfte, Cheddar, Brioche Ekmek, Patates", Fiyat = 280, KategoriId = burger.Id };
        var cajunMenu = new Yemek { Ad = "Cajun Çıtır Tavuk Menü", Aciklama = "Özel baharatlı çıtır tavuk parçaları, patates kızartması ve sos", Malzemeler = "Tavuk Bonfile, Cajun Baharatı, Patates", Fiyat = 235, KategoriId = burger.Id };
        var kiymaliPide = new Yemek { Ad = "Taş Fırın Kıymalı Pide", Aciklama = "Odun ateşinde çıtır hamur üzerine özel harçlı kıymalı pide", Malzemeler = "Dana Kıyma, Domates, Biber, Maydanoz", Fiyat = 210, KategoriId = pide.Id };
        var kusbasiliKasarli = new Yemek { Ad = "Kuşbaşılı Kaşarlı Pide", Aciklama = "Lokum gibi dana kuşbaşı ve eritilmiş taze kaşar peyniri", Malzemeler = "Dana Kuşbaşı, Kaşar Peyniri, Tereyağı", Fiyat = 265, KategoriId = pide.Id };
        var lahmacun = new Yemek { Ad = "Çıtır Lahmacun (2 Adet)", Aciklama = "Bol yeşillik, limon ve sumaklı soğan salatası eşliğinde", Malzemeler = "İnce Hamur, Zırh Kıyması, Maydanoz, Limon", Fiyat = 160, KategoriId = pide.Id };
        var alfredo = new Yemek { Ad = "Fettuccine Alfredo", Aciklama = "Kremalı mantar sosu, ızgara tavuk dilimleri ve parmesan peyniri", Malzemeler = "Fettuccine, Krema, Mantar, Tavuk, Parmesan", Fiyat = 225, KategoriId = makarna.Id };
        var sezarSalata = new Yemek { Ad = "Izgara Tavuklu Sezar Salata", Aciklama = "Kıtır marul, kruton ekmek, parmesan ve orijinal sezar sos", Malzemeler = "Izgara Tavuk, Marul, Kruton, Parmesan", Fiyat = 195, KategoriId = makarna.Id };
        var kunefe = new Yemek { Ad = "Hatay Peynirli Künefe", Aciklama = "Sıcak şerbetli, bol Antep fıstıklı ve uzayan özel peynirli", Malzemeler = "Tel Kadayıf, Tuzsuz Peynir, Tereyağı, Antep Fıstığı", Fiyat = 150, KategoriId = tatli.Id };
        var sutlac = new Yemek { Ad = "Fırın Sütlaç", Aciklama = "Üzeri nar gibi kızarmış, bol fındıklı geleneksel sütlaç", Malzemeler = "Süt, Pirinç, Şeker, Kavrulmuş Fındık", Fiyat = 110, KategoriId = tatli.Id };
        var ayran = new Yemek { Ad = "Yayık Ayran (300 ml)", Aciklama = "Buz gibi köpüklü doğal yayık ayranı", Malzemeler = "Yoğurt, Su, Tuz", Fiyat = 40, KategoriId = icecek.Id };
        var kola = new Yemek { Ad = "Coca-Cola (330 ml)", Aciklama = "Soğuk kutu kola", Malzemeler = "Gazlı İçecek", Fiyat = 55, KategoriId = icecek.Id };
        var salgam = new Yemek { Ad = "Adana Şalgam Suyu (Acılı)", Aciklama = "Geleneksel fermente mor havuç şalgamı", Malzemeler = "Mor Havuç, Şalgam, Acı Biber", Fiyat = 45, KategoriId = icecek.Id };
        var limonata = new Yemek { Ad = "Ev Yapımı Naneli Limonata", Aciklama = "Taze sıkılmış limon ve taze nane yaprakları ile", Malzemeler = "Limon, Taze Nane, Su", Fiyat = 65, KategoriId = icecek.Id };

        veri.Yemekler.AddRange(iskender, adana, tavukSis, smashBurger, cajunMenu, kiymaliPide, kusbasiliKasarli, lahmacun, alfredo, sezarSalata, kunefe, sutlac, ayran, kola, salgam, limonata);
        veri.SaveChanges();

        var ornekSiparis = new Siparis
        {
            KullaniciId = kullanici.Id,
            ToplamTutar = 380,
            TeslimatAdresi = kullanici.Adres,
            DurumId = hazirlaniyorDurumu.Id,
            SiparisTarihi = DateTime.Now
        };
        veri.Siparisler.Add(ornekSiparis);
        veri.SaveChanges();

        veri.SiparisDetaylari.AddRange(
            new SiparisDetay { SiparisId = ornekSiparis.Id, YemekId = iskender.Id, Adet = 1, BirimFiyat = 340 },
            new SiparisDetay { SiparisId = ornekSiparis.Id, YemekId = ayran.Id, Adet = 1, BirimFiyat = 40 }
        );
        veri.SaveChanges();
    }

    OrnekSiparisleriEkle(veri, kullaniciRolu.Id);

    var anaAdmin = veri.Kullanicilar.FirstOrDefault(k => k.Eposta == "admin@yemek.com");
    if (anaAdmin != null && !anaAdmin.AnaAdminMi)
    {
        anaAdmin.AnaAdminMi = true;
        veri.SaveChanges();
    }

    MenuyuCesitlendir(veri);
    OrnekKuponlariEkle(veri);

    var resimsizYemekler = veri.Yemekler.Include(y => y.Kategori)
        .Where(y => string.IsNullOrEmpty(y.ResimYolu)).ToList();
    if (resimsizYemekler.Any())
    {
        foreach (var y in resimsizYemekler)
            y.ResimYolu = KategoriyeGoreResim(y.Kategori?.Ad);
        veri.SaveChanges();
    }
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=AnaSayfa}/{action=Index}/{id?}");

app.Run();

static void EksikSutunlariEkle(VeritabaniBaglantisi veri)
{
    veri.Database.ExecuteSqlRaw(@"
        IF COL_LENGTH('Siparisler', 'IptalSebebi') IS NULL
            ALTER TABLE Siparisler ADD IptalSebebi NVARCHAR(MAX) NULL;
        IF COL_LENGTH('Siparisler', 'RedSebebi') IS NULL
            ALTER TABLE Siparisler ADD RedSebebi NVARCHAR(MAX) NULL;
        IF COL_LENGTH('Kullanicilar', 'AnaAdminMi') IS NULL
            ALTER TABLE Kullanicilar ADD AnaAdminMi BIT NOT NULL CONSTRAINT DF_Kullanicilar_AnaAdminMi DEFAULT 0;
        IF COL_LENGTH('Belgeler', 'BelgeTuru') IS NULL
            ALTER TABLE Belgeler ADD BelgeTuru NVARCHAR(50) NOT NULL CONSTRAINT DF_Belgeler_BelgeTuru DEFAULT N'Dekont';
        IF COL_LENGTH('SiparisDetaylari', 'EklenenMalzemeler') IS NULL
            ALTER TABLE SiparisDetaylari ADD EklenenMalzemeler NVARCHAR(MAX) NOT NULL CONSTRAINT DF_SiparisDetaylari_Eklenen DEFAULT N'';
        IF COL_LENGTH('SiparisDetaylari', 'EkstraUcret') IS NULL
            ALTER TABLE SiparisDetaylari ADD EkstraUcret DECIMAL(18,2) NOT NULL CONSTRAINT DF_SiparisDetaylari_EkstraUcret DEFAULT 0;
        IF COL_LENGTH('Siparisler', 'OdemeYontemi') IS NULL
            ALTER TABLE Siparisler ADD OdemeYontemi NVARCHAR(100) NOT NULL CONSTRAINT DF_Siparisler_Odeme DEFAULT N'Kapıda Kredi Kartı';
        IF COL_LENGTH('Siparisler', 'SiparisNotu') IS NULL
            ALTER TABLE Siparisler ADD SiparisNotu NVARCHAR(MAX) NULL;
        IF COL_LENGTH('Siparisler', 'KuponKodu') IS NULL
            ALTER TABLE Siparisler ADD KuponKodu NVARCHAR(50) NULL;
        IF COL_LENGTH('Siparisler', 'IndirimTutari') IS NULL
            ALTER TABLE Siparisler ADD IndirimTutari DECIMAL(18,2) NOT NULL CONSTRAINT DF_Siparisler_Indirim DEFAULT 0;
        IF COL_LENGTH('Yemekler', 'IsDeleted') IS NULL
            ALTER TABLE Yemekler ADD IsDeleted BIT NOT NULL CONSTRAINT DF_Yemekler_IsDeleted DEFAULT 0;
        IF COL_LENGTH('Yemekler', 'DeletedAt') IS NULL
            ALTER TABLE Yemekler ADD DeletedAt DATETIME2 NULL;
        IF COL_LENGTH('Kategoriler', 'IsDeleted') IS NULL
            ALTER TABLE Kategoriler ADD IsDeleted BIT NOT NULL CONSTRAINT DF_Kategoriler_IsDeleted DEFAULT 0;
        IF COL_LENGTH('Kategoriler', 'DeletedAt') IS NULL
            ALTER TABLE Kategoriler ADD DeletedAt DATETIME2 NULL;
        IF OBJECT_ID('IndirimKuponlari', 'U') IS NULL
            CREATE TABLE IndirimKuponlari (
                Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                Kod NVARCHAR(50) NOT NULL,
                Aciklama NVARCHAR(200) NOT NULL DEFAULT N'',
                IndirimTuru NVARCHAR(20) NOT NULL DEFAULT N'Yuzde',
                IndirimDegeri DECIMAL(18,2) NOT NULL DEFAULT 0,
                MinimumTutar DECIMAL(18,2) NOT NULL DEFAULT 0,
                HosGeldinHediyesiMi BIT NOT NULL DEFAULT 0,
                AktifMi BIT NOT NULL DEFAULT 1,
                BitisTarihi DATETIME2 NULL,
                IsDeleted BIT NOT NULL DEFAULT 0,
                DeletedAt DATETIME2 NULL
            );
    ");
}

static void OrnekKuponlariEkle(VeritabaniBaglantisi veri)
{
    if (veri.IndirimKuponlari.Any()) return;

    veri.IndirimKuponlari.AddRange(
        new IndirimKuponu
        {
            Kod = "HOSGELDIN10",
            Aciklama = "İlk siparişe özel %10 Hoş Geldin Hediyesi",
            IndirimTuru = "Yuzde",
            IndirimDegeri = 10,
            MinimumTutar = 0,
            HosGeldinHediyesiMi = true,
            AktifMi = true
        },
        new IndirimKuponu
        {
            Kod = "HOSGELDIN75",
            Aciklama = "İlk siparişe özel 250 ₺ üzerine 75 ₺ Hoş Geldin Hediyesi",
            IndirimTuru = "Tutar",
            IndirimDegeri = 75,
            MinimumTutar = 250,
            HosGeldinHediyesiMi = true,
            AktifMi = true
        },
        new IndirimKuponu
        {
            Kod = "LEZZET50",
            Aciklama = "300 ₺ ve üzeri tüm siparişlerde 50 ₺ indirim",
            IndirimTuru = "Tutar",
            IndirimDegeri = 50,
            MinimumTutar = 300,
            HosGeldinHediyesiMi = false,
            AktifMi = true
        }
    );
    veri.SaveChanges();
}

static string KategoriyeGoreResim(string? kategoriAdi)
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

static void MenuyuCesitlendir(VeritabaniBaglantisi veri)
{
    Kategori KategoriAlVeyaEkle(string ad)
    {
        var mevcut = veri.Kategoriler.FirstOrDefault(k => k.Ad == ad);
        if (mevcut != null) return mevcut;
        var yeni = new Kategori { Ad = ad };
        veri.Kategoriler.Add(yeni);
        veri.SaveChanges();
        return yeni;
    }

    var corba = KategoriAlVeyaEkle("Çorbalar");
    var anaYemek = KategoriAlVeyaEkle("Ana Yemekler");
    var aperatif = KategoriAlVeyaEkle("Aperatifler");
    var tatli = KategoriAlVeyaEkle("Tatlılar");
    var icecek = KategoriAlVeyaEkle("İçecekler");

    var yeniYemekler = new Yemek[]
    {
        new() { Ad = "Süzme Mercimek Çorbası", Aciklama = "Kızgın tereyağı sosu, kruton ekmek ve limon eşliğinde", Malzemeler = "Kırmızı Mercimek, Tereyağı, Kruton, Limon, Pul Biber", Fiyat = 85, KategoriId = corba.Id, ResimYolu = "/images/yemekler/corba.svg" },
        new() { Ad = "Ezogelin Çorbası", Aciklama = "Nane ve pul biberli geleneksel sıcak ezogelin çorbası", Malzemeler = "Mercimek, Bulgur, Pirinç, Nane, Tereyağı", Fiyat = 90, KategoriId = corba.Id, ResimYolu = "/images/yemekler/corba.svg" },
        new() { Ad = "Kelle Paça Çorbası", Aciklama = "Sarımsaklı sirke sosu ve taze limon ile şifa deposu", Malzemeler = "Dana Kelle, Sarımsak, Sirke, Limon, Tereyağı", Fiyat = 155, KategoriId = corba.Id, ResimYolu = "/images/yemekler/corba.svg" },
        new() { Ad = "Hünkar Beğendi", Aciklama = "Köz patlıcan beğendi yatağında lokum dana tas kebabı", Malzemeler = "Dana Kuşbaşı, Köz Patlıcan, Kaşar Peyniri, Tereyağı", Fiyat = 315, KategoriId = anaYemek.Id, ResimYolu = "/images/yemekler/ana-yemek.svg" },
        new() { Ad = "Karnıyarık & Pirinç Pilavı", Aciklama = "Fırınlanmış patlıcan, bol kıymalı harç ve tereyağlı pilav", Malzemeler = "Patlıcan, Dana Kıyma, Domates, Biber, Pirinç Pilavı", Fiyat = 230, KategoriId = anaYemek.Id, ResimYolu = "/images/yemekler/ana-yemek.svg" },
        new() { Ad = "Köri Soslu Tavuk Sote & Pilav", Aciklama = "Kremalı köri soslu tavuk bonfile, mantar ve pilav", Malzemeler = "Tavuk Bonfile, Krema, Mantar, Köri, Pilav", Fiyat = 220, KategoriId = anaYemek.Id, ResimYolu = "/images/yemekler/ana-yemek.svg" },
        new() { Ad = "Çıtır Patates Kızartması", Aciklama = "Özel baharatlı çıtır patates, ketçap ve mayonez ile", Malzemeler = "Patates, Kajun Baharatı, Ketçap, Mayonez", Fiyat = 95, KategoriId = aperatif.Id, ResimYolu = "/images/yemekler/aperatif.svg" },
        new() { Ad = "Soğan Halkası (8 Adet)", Aciklama = "Altın sarısı çıtır paneli soğan halkaları ve ranch sos", Malzemeler = "Soğan, Galeta Unu, Ranch Sos", Fiyat = 105, KategoriId = aperatif.Id, ResimYolu = "/images/yemekler/aperatif.svg" },
        new() { Ad = "Peynirli Sigara Böreği (5 Adet)", Aciklama = "El açması yufkada beyaz peynirli ve maydanozlu sıcak börek", Malzemeler = "Yufka, Beyaz Peynir, Maydanoz", Fiyat = 115, KategoriId = aperatif.Id, ResimYolu = "/images/yemekler/aperatif.svg" },
        new() { Ad = "Tereyağlı Humus & Sıcak Pide", Aciklama = "Tahinli nohut ezmesi, zeytinyağı, sumak ve çıtır pide", Malzemeler = "Nohut, Tahin, Zeytinyağı, Sumak, Pide", Fiyat = 125, KategoriId = aperatif.Id, ResimYolu = "/images/yemekler/aperatif.svg" },
        new() { Ad = "Akışkan Sıcak Çikolatalı Sufle", Aciklama = "İçi akışkan Belçika çikolatalı sıcak sufle ve pudra şekeri", Malzemeler = "Bitter Çikolata, Tereyağı, Pudra Şekeri", Fiyat = 145, KategoriId = tatli.Id, ResimYolu = "/images/yemekler/tatli.svg" },
        new() { Ad = "Taze Sıkılmış Portakal Suyu", Aciklama = "Katkısız, %100 taze sıkılmış soğuk portakal suyu", Malzemeler = "Taze Portakal, Buz", Fiyat = 75, KategoriId = icecek.Id, ResimYolu = "/images/yemekler/icecek.svg" }
    };

    bool degisti = false;
    foreach (var y in yeniYemekler)
    {
        if (!veri.Yemekler.Any(m => m.Ad == y.Ad))
        {
            veri.Yemekler.Add(y);
            degisti = true;
        }
    }
    if (degisti) veri.SaveChanges();
}

static void OrnekSiparisleriEkle(VeritabaniBaglantisi veri, int kullaniciRolId)
{
    if (veri.Siparisler.Count() >= 10) return;

    var ornekMusteriler = new (string AdSoyad, string Eposta, string Adres)[]
    {
        ("Ayşe Demir", "ayse@yemek.com", "Cumhuriyet Cad. No:5 Bornova / İzmir"),
        ("Mehmet Kaya", "mehmet@yemek.com", "İnönü Mah. 1203 Sok. No:8 Karşıyaka / İzmir"),
        ("Zeynep Çelik", "zeynep@yemek.com", "Kordon Boyu No:22 Konak / İzmir"),
        ("Elif Şahin", "elif@yemek.com", "Mavişehir Konutları B Blok Karşıyaka / İzmir"),
        ("Burak Öztürk", "burak@yemek.com", "Gaziler Cad. No:101 Buca / İzmir")
    };

    foreach (var m in ornekMusteriler)
    {
        if (!veri.Kullanicilar.Any(k => k.Eposta == m.Eposta))
        {
            veri.Kullanicilar.Add(new Kullanici
            {
                AdSoyad = m.AdSoyad,
                Eposta = m.Eposta,
                SifreOzet = SifreYardimcisi.OzetOlustur("1234"),
                Adres = m.Adres,
                RolId = kullaniciRolId
            });
        }
    }
    veri.SaveChanges();

    var musteriler = veri.Kullanicilar.Where(k => k.RolId == kullaniciRolId).ToList();
    var yemekler = veri.Yemekler.OrderBy(y => y.Id).ToList();
    var durumlar = veri.Durumlar.ToDictionary(d => d.DurumAdi, d => d.Id);
    if (musteriler.Count == 0 || yemekler.Count == 0) return;

    var plan = new (string Durum, int GunOnce)[]
    {
        ("Beklemede", 0), ("Beklemede", 1), ("Beklemede", 2), ("Beklemede", 6),
        ("Onaylandı", 1), ("Onaylandı", 3), ("Onaylandı", 9),
        ("Hazırlanıyor", 0), ("Yola Çıktı", 0),
        ("Teslim Edildi", 4), ("Teslim Edildi", 12), ("Teslim Edildi", 20),
        ("Reddedildi", 5), ("Reddedildi", 15)
    };

    for (int i = 0; i < plan.Length; i++)
    {
        var musteri = musteriler[i % musteriler.Count];
        var yemek1 = yemekler[(i * 3) % yemekler.Count];
        var yemek2 = yemekler[(i * 5 + 7) % yemekler.Count];
        int adet1 = (i % 3) + 1;

        var siparis = new Siparis
        {
            KullaniciId = musteri.Id,
            TeslimatAdresi = musteri.Adres,
            DurumId = durumlar[plan[i].Durum],
            SiparisTarihi = DateTime.Now.AddDays(-plan[i].GunOnce).AddHours(-(i % 5)),
            ToplamTutar = yemek1.Fiyat * adet1 + yemek2.Fiyat
        };
        veri.Siparisler.Add(siparis);
        veri.SaveChanges();

        veri.SiparisDetaylari.AddRange(
            new SiparisDetay { SiparisId = siparis.Id, YemekId = yemek1.Id, Adet = adet1, BirimFiyat = yemek1.Fiyat },
            new SiparisDetay { SiparisId = siparis.Id, YemekId = yemek2.Id, Adet = 1, BirimFiyat = yemek2.Fiyat }
        );
    }
    veri.SaveChanges();
}