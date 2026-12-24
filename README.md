# LezzetKapı — ASP.NET Core MVC Yemek Sipariş & Takip Sistemi

**LezzetKapı**, ASP.NET Core MVC ve Entity Framework Core ile geliştirilmiş; müşteri sepet/özelleştirme, yönetici onaylı belge & fatura yönetimi, personel teslimat takibi, **Soft Delete (Geçici Silme / Çöp Kutusu)**, dinamik **Excel (`.xlsx`)** ve **PDF** raporlama modüllerini içeren çok rollü web uygulamasıdır.

## Kullanılan Teknolojiler

- **Backend:** ASP.NET Core MVC (.NET 10 / C#)
- **Veritabanı & ORM:** Microsoft SQL Server (LocalDB), Entity Framework Core
- **Kimlik Doğrulama & Yetkilendirme:** Cookie Authentication + Rol Tabanlı Yetkilendirme (`Ana Admin`, `Yonetici`, `Personel`, `Kullanici`)
- **Excel Dışa Aktarım:** ClosedXML
- **PDF Raporlama & E-Fatura:** QuestPDF
- **Arayüz:** Bootstrap 5, Bootstrap Icons, özel responsive CSS teması

## Temel Özellikler

- **Karşılama Ekranı & Akıcı Menü:** Restoran bilgi şeridi, yapışkan kategori sekmeleri, küçük resimli liste menü, canlı özet istatistikler ve son eklenen 5 ürün.
- **Sepet, Malzeme Çıkarma & Ekstra Fiyatlandırma:** Birden fazla ürünü sepete ekleme, istemediği malzemeleri çıkarma, ürünün değerine göre oransal fiyatlandırılan ekstra ekleme, indirim kuponu (`HOSGELDIN10`, `LEZZET50`), ödeme yöntemi ve kurye notu.
- **Sipariş İptal / Güncelleme & Red Sebebi:** Müşterinin siparişi güncelleme veya sebep yazarak iptal etme; yönetici ve personelin sebep yazarak reddetme özelliği.
- **Admin Onayı Sonrası Dekont & Fatura:** Yalnızca onaylanan siparişlerde `.pdf`, `.docx`, `.xlsx`, `.jpg`, `.png` (maks. 5 MB) `Guid` isimlendirmeli güvenli belge yükleme ve tek tıkla resmi PDF fatura indirme.
- **Dinamik Filtreleme (GET + `IQueryable`), Excel & PDF Raporlama:** Tüm listeleme sayfalarında çoklu filtreleme, aktif filtrelerle uyumlu `.xlsx` ve `Sayfa X / Y` alt bilgili PDF rapor üretimi.
- **Soft Delete (Geçici Silme) & Çöp Kutusu:** `Yemek` ve `Kategori` kayıtları fiziksel silinmez (`IsDeleted = true`, `DeletedAt`); silinen kayıtlara doğrudan URL erişimi `404 NotFound` döndürür ve **Çöp Kutusu** ekranından tek tıkla geri yüklenebilir (`Restore`).
- **Ana Admin Yetki Hiyerarşisi:** Sadece Ana Admin yeni yönetici atayabilir veya diğer yöneticilerin yetkisini düşürebilir.

## Yerel Ortamda Çalıştırma

1. Depoyu bilgisayarınıza klonlayın veya indirin.
2. `vize-proje-ödevi-22.slnx` çözümünü Visual Studio ile açın.
3. `appsettings.json` içindeki `VarsayilanBaglanti` dizesi varsayılan olarak yerel `(localdb)\mssqllocaldb` kullanır (kişisel şifre içermez).
4. **Derle → Çözümü Yeniden Derle** yapıp **`Ctrl + F5`** (veya `dotnet run`) ile çalıştırın.
5. Uygulama ilk açılışta veritabanını, eksik sütunları, rolleri, kategorileri, menü ürünlerini ve örnek siparişleri otomatik olarak oluşturur.

## Varsayılan Test Hesapları

| Rol | E-posta | Şifre |
|---|---|---|
| **Ana Admin (Yönetici)** | `admin@yemek.com` | `1234` |
| **Personel** | `personel@yemek.com` | `1234` |
| **Müşteri** | `user@yemek.com` | `1234` |
