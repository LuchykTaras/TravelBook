using Microsoft.EntityFrameworkCore;
using TravelBook.Models;

namespace TravelBook.LocalData
{
    public class LocalTravelBookDbContext : DbContext
    {
        public static string DatabasePath { get; set; } = "";
        public DbSet<City> Settlements => Set<City>();
        public DbSet<Attraction> Landmarks => Set<Attraction>();
        public DbSet<TravelRoute> Routes => Set<TravelRoute>();
        public DbSet<RouteSettlement> RouteSettlements => Set<RouteSettlement>();
        public DbSet<Budget> Budgets => Set<Budget>();
        public DbSet<Expense> Expenses => Set<Expense>();
        protected override void OnConfiguring(DbContextOptionsBuilder b) => b.UseSqlite($"Data Source={DatabasePath};Pooling=False");
        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<City>().ToTable("Settlements");
            b.Entity<Attraction>().ToTable("Landmarks").HasOne(a => a.City).WithMany(c => c.Attractions).HasForeignKey(a => a.CityId);
            b.Entity<TravelRoute>().ToTable("Routes");
            b.Entity<RouteSettlement>().ToTable("RouteSettlements");
            b.Entity<RouteSettlement>().HasOne(x => x.Route).WithMany(x => x.RouteSettlements).HasForeignKey(x => x.RouteId);
            b.Entity<RouteSettlement>().HasOne(x => x.Settlement).WithMany(x => x.RouteSettlements).HasForeignKey(x => x.SettlementId);
            b.Entity<RouteSettlement>().HasIndex(x => new { x.RouteId, x.Position }).IsUnique();
            b.Entity<Budget>().ToTable("Budgets").Property(x => x.Id).ValueGeneratedNever();
            b.Entity<Expense>().ToTable("Expenses").HasOne(x => x.Budget).WithMany(x => x.Expenses).HasForeignKey(x => x.BudgetId);
        }
    }
}
namespace TravelBook.Services
{
    public static class MediaImportService
    {
        public const long MaxImageBytes = 50L * 1024 * 1024;
        public const long MaxVideoBytes = 500L * 1024 * 1024;
        public static string? ResolveStoredPath(string? path) => path;
    }
}
