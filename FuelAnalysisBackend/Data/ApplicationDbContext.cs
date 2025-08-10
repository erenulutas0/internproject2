using Microsoft.EntityFrameworkCore;
using FuelAnalysisBackend.Models;

namespace FuelAnalysisBackend.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<AnalysisData> AnalysisData { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User entity configuration
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Username).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Email).IsRequired().HasMaxLength(100);
                entity.Property(e => e.PasswordHash).IsRequired();
                entity.HasIndex(e => e.Username).IsUnique();
                entity.HasIndex(e => e.Email).IsUnique();
            });

            // AnalysisData entity configuration
            modelBuilder.Entity<AnalysisData>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Plaka).IsRequired().HasMaxLength(20);
                entity.Property(e => e.FiloAdi).HasMaxLength(100);
                entity.Property(e => e.IstasyonAdi).HasMaxLength(100);
                entity.Property(e => e.Litre).HasPrecision(10, 2);
                entity.Property(e => e.Tutar).HasPrecision(10, 2);
                entity.Property(e => e.YakıtTipi).HasMaxLength(50);
            });

            // Seed admin user
            modelBuilder.Entity<User>().HasData(new User
            {
                Id = 1,
                Username = "admin",
                Email = "admin@fuelanalysis.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            });
        }
    }
} 