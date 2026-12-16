using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TravelBook.Models;

namespace TravelBook.DataTraditions
{
    public class TravelBookDbContext : DbContext
    {
        public DbSet<Tradition> Traditions { get; set; } = null!;
#if PORTABLE_PACKAGE_TEST
        internal static string? TestDatabasePath { get; set; }
#endif
        public static string DatabasePath =>
#if PORTABLE_PACKAGE_TEST
            TestDatabasePath ??
#endif
            GetDatabasePath();

        public TravelBookDbContext()
        {
            Database.EnsureCreated();
            EnsureMediaColumns();
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite(new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ToString());
        }

        private void EnsureMediaColumns()
        {
            Database.OpenConnection();
            try
            {
                var connection = Database.GetDbConnection();
                using var transaction = connection.BeginTransaction();
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "PRAGMA table_info('Traditions')";
                bool tableExists = false, hasImage = false, hasVideo = false;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        tableExists = true;
                        if (string.Equals(reader.GetString(1), "ImagePath", StringComparison.OrdinalIgnoreCase)) hasImage = true;
                        if (string.Equals(reader.GetString(1), "VideoPath", StringComparison.OrdinalIgnoreCase)) hasVideo = true;
                    }
                }
                if (!tableExists) throw new InvalidOperationException("У локальній базі відсутня таблиця Traditions.");
                if (!hasImage)
                {
                    command.CommandText = "ALTER TABLE Traditions ADD COLUMN ImagePath TEXT NULL";
                    command.ExecuteNonQuery();
                }
                if (!hasVideo)
                {
                    command.CommandText = "ALTER TABLE Traditions ADD COLUMN VideoPath TEXT NULL";
                    command.ExecuteNonQuery();
                }
                transaction.Commit();
            }
            finally { Database.CloseConnection(); }
        }

        private static string GetDatabasePath()
        {
            // Keep the existing source-tree location when running from Visual Studio.
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "TravelBook.csproj")))
                    return Path.Combine(directory.FullName, "travelbook.db");
                directory = directory.Parent;
            }

            // For a published EXE use a stable writable per-user location.
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TravelBook");
            Directory.CreateDirectory(root);
            var target = Path.Combine(root, "traditions.db");
            if (File.Exists(target)) return target;
            var legacy = new[] { Path.Combine(Environment.CurrentDirectory, "travelbook.db"), Path.Combine(AppContext.BaseDirectory, "travelbook.db") }
                .Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(File.Exists);
            if (legacy == null) return target;
            var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacy, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
                using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ToString()))
                {
                    source.Open(); destination.Open(); source.BackupDatabase(destination);
                }
                try { File.Move(temp, target); }
                catch (IOException) when (File.Exists(target)) { }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return target;
        }
    }
}
