using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using vize_proje_ödevi_22.Data;
using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Servisler
{
    public class RaporServisi
    {
        private const string ProjeAdi = "YEMEK SİPARİŞ YÖNETİM SİSTEMİ";

        private static string BelgeDurumu(Siparis s)
        {
            int adet = s.Belgeler?.Count ?? 0;
            return adet > 0 ? $"{adet} belge yüklendi" : "Yüklenmedi";
        }

        public byte[] SiparisListesiExcel(List<Siparis> liste)
        {
            using var calismaKitabi = new XLWorkbook();
            var sayfa = calismaKitabi.Worksheets.Add("Sipariş Listesi");

            string[] basliklar = { "Sipariş No", "Müşteri Ad Soyad", "E-posta", "Teslimat Adresi", "Sipariş Tarihi", "Tutar (TL)", "Onay Durumu", "Belge Durumu", "İptal / Red Sebebi" };
            for (int i = 0; i < basliklar.Length; i++)
                sayfa.Cell(1, i + 1).Value = basliklar[i];

            var baslikAraligi = sayfa.Range(1, 1, 1, basliklar.Length);
            baslikAraligi.Style.Font.Bold = true;
            baslikAraligi.Style.Font.FontColor = XLColor.White;
            baslikAraligi.Style.Fill.BackgroundColor = XLColor.DarkGreen;
            baslikAraligi.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            for (int i = 0; i < liste.Count; i++)
            {
                var s = liste[i];
                int satir = i + 2;
                sayfa.Cell(satir, 1).Value = s.Id;
                sayfa.Cell(satir, 2).Value = s.Kullanici?.AdSoyad ?? "-";
                sayfa.Cell(satir, 3).Value = s.Kullanici?.Eposta ?? "-";
                sayfa.Cell(satir, 4).Value = s.TeslimatAdresi ?? "-";
                sayfa.Cell(satir, 5).Value = s.SiparisTarihi;
                sayfa.Cell(satir, 5).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
                sayfa.Cell(satir, 6).Value = s.ToplamTutar;
                sayfa.Cell(satir, 6).Style.NumberFormat.Format = "#,##0.00";
                sayfa.Cell(satir, 7).Value = s.Durum?.DurumAdi ?? "Beklemede";
                sayfa.Cell(satir, 8).Value = BelgeDurumu(s);
                sayfa.Cell(satir, 9).Value = !string.IsNullOrWhiteSpace(s.RedSebebi)
                    ? $"Red: {s.RedSebebi}"
                    : (!string.IsNullOrWhiteSpace(s.IptalSebebi) ? $"İptal: {s.IptalSebebi}" : "-");
            }

            int toplamSatiri = liste.Count + 2;
            sayfa.Cell(toplamSatiri, 5).Value = "TOPLAM";
            sayfa.Cell(toplamSatiri, 5).Style.Font.Bold = true;
            if (liste.Count > 0)
                sayfa.Cell(toplamSatiri, 6).FormulaA1 = $"SUM(F2:F{liste.Count + 1})";
            sayfa.Cell(toplamSatiri, 6).Style.Font.Bold = true;
            sayfa.Cell(toplamSatiri, 6).Style.NumberFormat.Format = "#,##0.00";

            sayfa.SheetView.FreezeRows(1); //Başlık satırını kaydırmada sabitler
            sayfa.Range(1, 1, Math.Max(liste.Count + 1, 1), basliklar.Length).SetAutoFilter();
            sayfa.Columns().AdjustToContents(); //Sütun genişliklerini içeriğe göre otomatik ayarlar (AutoFit)

            using var akis = new MemoryStream();
            calismaKitabi.SaveAs(akis);
            return akis.ToArray();
        }

        public byte[] SiparisListesiPdf(List<Siparis> liste, string filtreAciklamasi)
        {
            int beklemede = liste.Count(s => s.Durum?.DurumAdi == OnayKurallari.Beklemede);
            int onaylanan = liste.Count(s => OnayKurallari.BelgeYuklenebilirMi(s.Durum?.DurumAdi));
            int redVeyaIptal = liste.Count(s => s.Durum?.DurumAdi == OnayKurallari.Reddedildi || s.Durum?.DurumAdi == OnayKurallari.IptalEdildi);
            int belgeli = liste.Count(s => (s.Belgeler?.Count ?? 0) > 0);
            decimal toplamTutar = liste.Sum(s => s.ToplamTutar);

            return Document.Create(kapsayici =>
            {
                kapsayici.Page(sayfa =>
                {
                    SayfaAyarla(sayfa);
                    UstBilgi(sayfa, "Sipariş Onay Durumu ve Belge Raporu");

                    sayfa.Content().PaddingVertical(10).Column(icerik =>
                    {
                        icerik.Spacing(10);
                        icerik.Item().Text($"Uygulanan filtre: {filtreAciklamasi}").FontSize(9).Italic().FontColor(Colors.Grey.Darken1);

                        icerik.Item().Row(satir =>
                        {
                            satir.Spacing(6);
                            OzetKutusu(satir, "Toplam Kayıt", liste.Count.ToString(), Colors.Blue.Lighten4);
                            OzetKutusu(satir, "Onaylanan", onaylanan.ToString(), Colors.Green.Lighten4);
                            OzetKutusu(satir, "Bekleyen", beklemede.ToString(), Colors.Orange.Lighten4);
                            OzetKutusu(satir, "Red / İptal", redVeyaIptal.ToString(), Colors.Red.Lighten4);
                            OzetKutusu(satir, "Belge Yüklenen", belgeli.ToString(), Colors.Grey.Lighten3);
                        });

                        icerik.Item().Table(tablo =>
                        {
                            tablo.ColumnsDefinition(sutunlar =>
                            {
                                sutunlar.ConstantColumn(40);
                                sutunlar.RelativeColumn(3);
                                sutunlar.RelativeColumn(2);
                                sutunlar.RelativeColumn(2);
                                sutunlar.RelativeColumn(2);
                                sutunlar.RelativeColumn(2);
                            });

                            tablo.Header(baslik =>
                            {
                                foreach (var metin in new[] { "No", "Müşteri Ad Soyad", "Sipariş Tarihi", "Onay Durumu", "Belge Durumu", "Tutar" })
                                    baslik.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(metin).Bold();
                            });

                            if (liste.Count == 0)
                                tablo.Cell().ColumnSpan(6).Padding(10).AlignCenter().Text("Kriterlere uygun kayıt bulunamadı.").Italic();

                            foreach (var s in liste)
                            {
                                Hucre(tablo).Text($"#{s.Id}");
                                Hucre(tablo).Text(s.Kullanici?.AdSoyad ?? "-");
                                Hucre(tablo).Text(s.SiparisTarihi.ToString("dd.MM.yyyy HH:mm"));
                                Hucre(tablo).Text(s.Durum?.DurumAdi ?? "Beklemede");
                                Hucre(tablo).Text(BelgeDurumu(s));
                                Hucre(tablo).AlignRight().Text($"{s.ToplamTutar:N2} ₺");
                            }
                        });

                        icerik.Item().AlignRight().Text($"Genel Toplam: {toplamTutar:N2} ₺").Bold().FontSize(11);
                    });

                    AltBilgi(sayfa);
                });
            }).GeneratePdf();
        }

        public byte[] SiparisDetayPdf(Siparis s)
        {
            return Document.Create(kapsayici =>
            {
                kapsayici.Page(sayfa =>
                {
                    SayfaAyarla(sayfa);
                    UstBilgi(sayfa, $"Sipariş Detay Belgesi — #{s.Id}");

                    sayfa.Content().PaddingVertical(10).Column(icerik =>
                    {
                        icerik.Spacing(8);
                        icerik.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(bilgi =>
                        {
                            bilgi.Spacing(3);
                            BilgiSatiri(bilgi, "Müşteri", s.Kullanici?.AdSoyad ?? "-");
                            BilgiSatiri(bilgi, "E-posta", s.Kullanici?.Eposta ?? "-");
                            BilgiSatiri(bilgi, "Teslimat Adresi", s.TeslimatAdresi ?? "-");
                            BilgiSatiri(bilgi, "Sipariş Tarihi", s.SiparisTarihi.ToString("dd.MM.yyyy HH:mm"));
                            BilgiSatiri(bilgi, "Admin Onay Durumu", s.Durum?.DurumAdi ?? "Beklemede");
                            BilgiSatiri(bilgi, "Belge Durumu", BelgeDurumu(s));
                            if (!string.IsNullOrWhiteSpace(s.RedSebebi))
                                BilgiSatiri(bilgi, "Reddetme Sebebi", s.RedSebebi);
                            if (!string.IsNullOrWhiteSpace(s.IptalSebebi))
                                BilgiSatiri(bilgi, "Müşteri İptal Sebebi", s.IptalSebebi);
                        });

                        icerik.Item().PaddingTop(5).Text("Sipariş İçeriği").Bold().FontSize(12);
                        icerik.Item().Table(tablo =>
                        {
                            tablo.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(4);
                                c.RelativeColumn(1);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                            });
                            tablo.Header(b =>
                            {
                                foreach (var metin in new[] { "Ürün", "Adet", "Birim Fiyat", "Ara Toplam" })
                                    b.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(metin).Bold();
                            });
                            foreach (var d in s.SiparisDetaylari ?? new List<SiparisDetay>())
                            {
                                var urunMetni = d.Yemek?.Ad ?? "Ürün";
                                if (!string.IsNullOrWhiteSpace(d.CikarilanMalzemeler)) urunMetni += $"\n  - Çıkarılan: {d.CikarilanMalzemeler}";
                                if (!string.IsNullOrWhiteSpace(d.EklenenMalzemeler)) urunMetni += $"\n  + Ekstra: {d.EklenenMalzemeler}";
                                Hucre(tablo).Text(urunMetni);
                                Hucre(tablo).Text(d.Adet.ToString());
                                Hucre(tablo).AlignRight().Text($"{d.BirimFiyat:N2} ₺");
                                Hucre(tablo).AlignRight().Text($"{d.BirimFiyat * d.Adet:N2} ₺");
                            }
                        });
                        icerik.Item().AlignRight().Text($"Toplam Tutar: {s.ToplamTutar:N2} ₺").Bold().FontSize(12);

                        icerik.Item().PaddingTop(5).Text("Yüklenen Belgeler").Bold().FontSize(12);
                        if (s.Belgeler == null || s.Belgeler.Count == 0)
                            icerik.Item().Text("Bu siparişe ait yüklenmiş belge bulunmamaktadır.").Italic();
                        else
                            foreach (var b in s.Belgeler.OrderBy(b => b.YuklenmeTarihi))
                                icerik.Item().Text($"• [{b.BelgeTuru}] {b.OrijinalDosyaAdi} ({b.YuklenmeTarihi:dd.MM.yyyy HH:mm})");
                    });

                    AltBilgi(sayfa);
                });
            }).GeneratePdf();
        }

        public byte[] SiparisFaturaPdf(Siparis s)
        {
            decimal kdvOrani = 0.10m;
            decimal kdvHaric = Math.Round(s.ToplamTutar / (1 + kdvOrani), 2);
            decimal kdvTutari = s.ToplamTutar - kdvHaric;
            string faturaNo = $"FTR-{s.SiparisTarihi:yyyy}-{s.Id:D6}";

            return Document.Create(kapsayici =>
            {
                kapsayici.Page(sayfa =>
                {
                    SayfaAyarla(sayfa);
                    UstBilgi(sayfa, $"RESMİ SİPARİŞ FATURASI — {faturaNo}");

                    sayfa.Content().PaddingVertical(12).Column(icerik =>
                    {
                        icerik.Spacing(10);
                        icerik.Item().Row(satir =>
                        {
                            satir.Spacing(12);
                            satir.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(sol =>
                            {
                                sol.Spacing(3);
                                sol.Item().Text("SATICI BİLGİLERİ").Bold().FontColor(Colors.Red.Darken3);
                                sol.Item().Text("Yemek Sipariş Yönetim Sistemleri A.Ş.");
                                sol.Item().Text("Merkez Şube, İzmir / Türkiye");
                                sol.Item().Text("VKN: 1234567890");
                            });
                            satir.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(sag =>
                            {
                                sag.Spacing(3);
                                sag.Item().Text("ALICI (MÜŞTERİ) BİLGİLERİ").Bold().FontColor(Colors.Blue.Darken3);
                                sag.Item().Text(s.Kullanici?.AdSoyad ?? "-").Bold();
                                sag.Item().Text(s.Kullanici?.Eposta ?? "-");
                                sag.Item().Text(s.TeslimatAdresi ?? "-");
                            });
                        });

                        icerik.Item().Background(Colors.Grey.Lighten4).Padding(8).Row(r =>
                        {
                            r.RelativeItem().Text($"Fatura No: {faturaNo}").Bold();
                            r.RelativeItem().Text($"Sipariş No: #{s.Id}").Bold();
                            r.RelativeItem().AlignRight().Text($"Tarih: {s.SiparisTarihi:dd.MM.yyyy HH:mm}");
                        });

                        icerik.Item().Table(tablo =>
                        {
                            tablo.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(30);
                                c.RelativeColumn(4);
                                c.RelativeColumn(1);
                                c.RelativeColumn(2);
                                c.RelativeColumn(2);
                            });
                            tablo.Header(b =>
                            {
                                foreach (var metin in new[] { "#", "Ürün / Hizmet Adı", "Adet", "Birim Fiyat", "Tutar" })
                                    b.Cell().Background(Colors.Grey.Lighten3).Padding(6).Text(metin).Bold();
                            });

                            int sira = 1;
                            foreach (var d in s.SiparisDetaylari ?? new List<SiparisDetay>())
                            {
                                var urunMetni = d.Yemek?.Ad ?? "Ürün";
                                if (!string.IsNullOrWhiteSpace(d.CikarilanMalzemeler)) urunMetni += $"\n  - Çıkarılan: {d.CikarilanMalzemeler}";
                                if (!string.IsNullOrWhiteSpace(d.EklenenMalzemeler)) urunMetni += $"\n  + Ekstra: {d.EklenenMalzemeler}";
                                Hucre(tablo).Text(sira++.ToString());
                                Hucre(tablo).Text(urunMetni);
                                Hucre(tablo).Text(d.Adet.ToString());
                                Hucre(tablo).AlignRight().Text($"{d.BirimFiyat:N2} ₺");
                                Hucre(tablo).AlignRight().Text($"{d.BirimFiyat * d.Adet:N2} ₺");
                            }
                        });

                        icerik.Item().AlignRight().Width(240).Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(ozet =>
                        {
                            ozet.Spacing(4);
                            ozet.Item().Row(r => { r.RelativeItem().Text("Ödeme Yöntemi:"); r.AutoItem().Text(s.OdemeYontemi); });
                            if (!string.IsNullOrWhiteSpace(s.KuponKodu) && s.IndirimTutari > 0)
                                ozet.Item().Row(r => { r.RelativeItem().Text($"Kupon ({s.KuponKodu}):"); r.AutoItem().Text($"-{s.IndirimTutari:N2} ₺").FontColor(Colors.Green.Darken2); });
                            ozet.Item().Row(r => { r.RelativeItem().Text("Ara Toplam (KDV Hariç):"); r.AutoItem().Text($"{kdvHaric:N2} ₺"); });
                            ozet.Item().Row(r => { r.RelativeItem().Text("KDV (%10):"); r.AutoItem().Text($"{kdvTutari:N2} ₺"); });
                            ozet.Item().LineHorizontal(1).LineColor(Colors.Grey.Medium);
                            ozet.Item().Row(r => { r.RelativeItem().Text("GENEL TOPLAM:").Bold().FontSize(11); r.AutoItem().Text($"{s.ToplamTutar:N2} ₺").Bold().FontSize(11).FontColor(Colors.Green.Darken3); });
                        });

                        icerik.Item().PaddingTop(10).Text("Bu fatura Yemek Sipariş Yönetim Sistemi tarafından elektronik olarak oluşturulmuştur.").FontSize(8).Italic().FontColor(Colors.Grey.Darken1);
                    });

                    AltBilgi(sayfa);
                });
            }).GeneratePdf();
        }

        private static void SayfaAyarla(PageDescriptor sayfa)
        {
            sayfa.Size(PageSizes.A4);
            sayfa.Margin(1.5f, Unit.Centimetre);
            sayfa.DefaultTextStyle(x => x.FontSize(10));
        }

        private static void UstBilgi(PageDescriptor sayfa, string raporBasligi)
        {
            sayfa.Header().BorderBottom(1).BorderColor(Colors.Red.Darken3).PaddingBottom(5).Row(satir =>
            {
                satir.RelativeItem().Column(sutun =>
                {
                    sutun.Item().Text(ProjeAdi).Bold().FontSize(16).FontColor(Colors.Red.Darken3);
                    sutun.Item().Text(raporBasligi).FontSize(11);
                });
                satir.ConstantItem(150).AlignRight().AlignMiddle()
                    .Text($"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm}").FontSize(9);
            });
        }

        private static void AltBilgi(PageDescriptor sayfa) //Çok sayfalı PDF çıktısında "Sayfa X / Y" alt bilgisi
        {
            sayfa.Footer().AlignCenter().Text(x =>
            {
                x.Span("Sayfa ");
                x.CurrentPageNumber();
                x.Span(" / ");
                x.TotalPages();
            });
        }

        private static IContainer Hucre(TableDescriptor tablo)
            => tablo.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5);

        private static void OzetKutusu(RowDescriptor satir, string baslik, string deger, Color renk)
        {
            satir.RelativeItem().Background(renk).Padding(6).Column(c =>
            {
                c.Item().Text(baslik).FontSize(8);
                c.Item().Text(deger).Bold().FontSize(14);
            });
        }

        private static void BilgiSatiri(ColumnDescriptor sutun, string etiket, string deger)
        {
            sutun.Item().Text(t =>
            {
                t.Span($"{etiket}: ").Bold();
                t.Span(deger);
            });
        }
    }
}