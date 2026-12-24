using System.ComponentModel.DataAnnotations;

namespace vize_proje_ödevi_22.Models
{
    public class IndirimKuponu
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Kod { get; set; } = string.Empty; // Örn: HOSGELDIN10, LEZZET50

        [MaxLength(200)]
        public string Aciklama { get; set; } = string.Empty;

        // "Yuzde" (% indirim) veya "Tutar" (TL indirim)
        [MaxLength(20)]
        public string IndirimTuru { get; set; } = "Yuzde";

        // Örn: 10 (%10) veya 50 (50 TL)
        public decimal IndirimDegeri { get; set; }

        // Ne kadar tutar üzerine geçerli (0 ise alt sınır yok)
        public decimal MinimumTutar { get; set; }

        // Sadece ilk siparişini verecek müşterilere özel "Hoş Geldin Hediyesi" mi?
        public bool HosGeldinHediyesiMi { get; set; }

        public bool AktifMi { get; set; } = true;
        public DateTime? BitisTarihi { get; set; }

        // Soft Delete (Geçici Silme)
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}
