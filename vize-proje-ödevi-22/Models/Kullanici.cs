using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace vize_proje_ödevi_22.Models
{
    public class Kullanici
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Ad Soyad zorunludur.")]
        public string AdSoyad { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-posta zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
        public string Eposta { get; set; } = string.Empty;

        [NotMapped]
        public string Email
        {
            get => Eposta;
            set => Eposta = value;
        }

        [NotMapped]
        public string UserName
        {
            get => AdSoyad;
            set => AdSoyad = value;
        }

        [Required]
        public string SifreOzet { get; set; } = string.Empty;

        public string? Adres { get; set; }

        public int RolId { get; set; }
        public Rol? Rol { get; set; }

        // Ana Admin koruması
        public bool AnaAdminMi { get; set; }
    }
}