namespace vize_proje_ödevi_22.Models
{
    public class RestoranDurumu
    {
        public int Id { get; set; }
        public TimeSpan AcilisSaati { get; set; } = new TimeSpan(9, 0, 0);
        public TimeSpan KapanisSaati { get; set; } = new TimeSpan(22, 0, 0);

        public bool AcikMi()
        {
            var suAn = DateTime.Now.TimeOfDay;
            return suAn >= AcilisSaati && suAn <= KapanisSaati;
        }
    }
}