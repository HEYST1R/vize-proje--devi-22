using Microsoft.EntityFrameworkCore;
using vize_proje_ödevi_22.Models;

namespace vize_proje_ödevi_22.Data
{
    public class VeritabaniBaglantisi : DbContext
    {
        public VeritabaniBaglantisi(DbContextOptions<VeritabaniBaglantisi> options) : base(options)
        {
        }

        public DbSet<Kullanici> Kullanicilar { get; set; }
        public DbSet<Kategori> Kategoriler { get; set; }
        public DbSet<Yemek> Yemekler { get; set; }
        public DbSet<Siparis> Siparisler { get; set; }
        public DbSet<SiparisDetay> SiparisDetaylari { get; set; }
        public DbSet<RestoranDurumu> RestoranDurumlari { get; set; }

        public DbSet<Rol> Roller { get; set; }
        public DbSet<DurumReferans> Durumlar { get; set; }
        public DbSet<Belge> Belgeler { get; set; }
        public DbSet<IndirimKuponu> IndirimKuponlari { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            foreach (var iliski in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            {
                iliski.DeleteBehavior = DeleteBehavior.Restrict; // [HOCA SORABİLİR]: Çoklu cascade silme çakışmasını ve yanlışlıkla veri silinmesini önler
            }

            modelBuilder.Entity<Yemek>().Property(y => y.Fiyat).HasPrecision(18, 2); // [HOCA SORABİLİR]: SQL decimal(18,2) para hassasiyeti
            modelBuilder.Entity<Siparis>().Property(s => s.ToplamTutar).HasPrecision(18, 2);
            modelBuilder.Entity<Siparis>().Property(s => s.IndirimTutari).HasPrecision(18, 2);
            modelBuilder.Entity<SiparisDetay>().Property(d => d.BirimFiyat).HasPrecision(18, 2);
            modelBuilder.Entity<SiparisDetay>().Property(d => d.EkstraUcret).HasPrecision(18, 2);
            modelBuilder.Entity<IndirimKuponu>().Property(k => k.IndirimDegeri).HasPrecision(18, 2);
            modelBuilder.Entity<IndirimKuponu>().Property(k => k.MinimumTutar).HasPrecision(18, 2);
        }
    }
}