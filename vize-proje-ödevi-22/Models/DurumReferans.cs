using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Models
{
    public class DurumReferans
    {
        public int Id { get; set; }
        public string DurumAdi { get; set; } = string.Empty; // Beklemede, İnceleniyor, Onaylandı, Reddedildi
        public string RozetRengi { get; set; } = "secondary";
        public ICollection<Siparis>? Siparisler { get; set; }
    }
}