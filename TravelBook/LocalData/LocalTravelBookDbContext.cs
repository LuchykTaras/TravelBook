using System.IO;
using Microsoft.EntityFrameworkCore;
using TravelBook.Models;

namespace TravelBook.LocalData
{
    public class LocalTravelBookDbContext : DbContext
    {
        public DbSet<City> Settlements => Set<City>();

        public DbSet<Attraction> Landmarks => Set<Attraction>();

        public DbSet<TravelRoute> Routes => Set<TravelRoute>();

        public DbSet<RouteSettlement> RouteSettlements =>
            Set<RouteSettlement>();

        public DbSet<Budget> Budgets => Set<Budget>();

        public DbSet<Expense> Expenses => Set<Expense>();

        public static string DatabasePath
        {
            get
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "TravelBook");

                Directory.CreateDirectory(directory);

                return Path.Combine(
                    directory,
                    "travelbook-local.db");
            }
        }

        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlite(
                    $"Data Source={DatabasePath}");
            }
        }

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            /*
             * SETTLEMENTS
             */

            modelBuilder.Entity<City>(entity =>
            {
                entity.ToTable("Settlements");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Name)
                    .IsRequired();

                entity.Property(x => x.Country)
                    .IsRequired();

                entity.HasIndex(x => new
                {
                    x.Name,
                    x.Country
                });
            });


            /*
             * LANDMARKS
             */

            modelBuilder.Entity<Attraction>(entity =>
            {
                entity.ToTable("Landmarks");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.City)
                    .WithMany(x => x.Attractions)
                    .HasForeignKey(x => x.CityId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => x.CityId);
            });


            /*
             * ROUTES
             */

            modelBuilder.Entity<TravelRoute>(entity =>
            {
                entity.ToTable("Routes");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Name)
                    .IsRequired();
            });


            /*
             * ROUTE <-> SETTLEMENT
             */

            modelBuilder.Entity<RouteSettlement>(entity =>
            {
                entity.ToTable("RouteSettlements");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.Route)
                    .WithMany(x => x.RouteSettlements)
                    .HasForeignKey(x => x.RouteId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Settlement)
                    .WithMany(x => x.RouteSettlements)
                    .HasForeignKey(x => x.SettlementId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => new
                {
                    x.RouteId,
                    x.Position
                })
                .IsUnique();
            });


            /*
             * BUDGET
             */

            modelBuilder.Entity<Budget>(entity =>
            {
                entity.ToTable("Budgets");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .ValueGeneratedNever();

                entity.HasMany(x => x.Expenses)
                    .WithOne(x => x.Budget)
                    .HasForeignKey(x => x.BudgetId)
                    .OnDelete(DeleteBehavior.Cascade);
            });


            /*
             * EXPENSES
             */

            modelBuilder.Entity<Expense>(entity =>
            {
                entity.ToTable("Expenses");

                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.BudgetId);

                entity.HasIndex(x => x.Date);
            });
        }
    }
}