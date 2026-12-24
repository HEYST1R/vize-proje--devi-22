using System.ComponentModel.DataAnnotations;

namespace vize_proje_ödevi_22.Models
{
    public class Kategori
    {
        public int Id { get; set; }

        [Required]
        public string Ad { get; set; } = string.Empty;

        public List<Yemek> Yemekler { get; set; } = new();

        // Soft Delete (Geçici Silme)
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}