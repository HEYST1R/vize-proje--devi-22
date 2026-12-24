namespace vize_proje_ödevi_22.Models
{
    public class Yemek
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
        public string? Aciklama { get; set; }
        public string? Malzemeler { get; set; } // Hata veren 3 yeri çözen özellik
        public decimal Fiyat { get; set; }
        public string? ResimYolu { get; set; }

        public int KategoriId { get; set; }
        public Kategori? Kategori { get; set; }

        // Soft Delete (Geçici Silme)
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}