using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Models
{
    public class Rol
    {
        public int Id { get; set; }
        public string RolAdi { get; set; } = string.Empty; // "Yonetici", "Kullanici"
        public ICollection<Kullanici>? Kullanicilar { get; set; }
    }
}