using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TravelBook.DataTraditions;
using TravelBook.LocalData;
using TravelBook.Models;
using TravelBook.Services;

var root = Path.Combine(Path.GetTempPath(), "travelbook-share-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    Setup("source");
    string photo = Path.Combine(root, "source-private-name.png");
    File.WriteAllBytes(photo, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jXxkAAAAASUVORK5CYII="));
    using (var t = new TravelBookDbContext())
    {
        t.Traditions.Add(new Tradition { Title = "Test tradition", Country = "Ukraine", Category = "General", Description = "Test description", ImagePath = photo });
        t.Traditions.Add(new Tradition { Title = "Unselected tradition", Country = "Ukraine", Category = "General", Description = "Private text" });
        t.SaveChanges();
    }
    using (var db = new LocalTravelBookDbContext())
    {
        var city = new City { Name = "Vinnytsia", Country = "Ukraine", Description = "Private city description", ImagePath = photo };
        var route = new TravelRoute { Name = "Test route" };
        db.Settlements.Add(city); db.Routes.Add(route); db.SaveChanges();
        db.Landmarks.Add(new Attraction { CityId = city.Id, Name = "Museum", Category = AttractionCategory.Museum, Rating = 4, EntryPrice = 100, Address = "Address" });
        db.RouteSettlements.Add(new RouteSettlement { RouteId = route.Id, SettlementId = city.Id, Position = 0 });
        db.Budgets.Add(new Budget { Id = 1, TotalAmount = 1500 });
        db.Expenses.Add(new Expense { BudgetId = 1, Title = "Hotel", Category = ExpenseCategory.Housing, Amount = 300 });
        db.SaveChanges();
    }
    var local = PortablePackageService.LoadLocal();
    var all = PortablePackageService.Choices(local).Select(x => x.Key).ToHashSet();
    var selective = PortablePackageService.Choices(local).Where(x => x.Label.StartsWith("Test tradition") || x.Group == "Маршрути").Select(x => x.Key).ToHashSet();
    string subset = Path.Combine(root, "subset.travelbook"), full = Path.Combine(root, "full.travelbook");
    PortablePackageService.Export(subset, local, selective, false, false);
    var preview = PortablePackageService.Preview(subset);
    Check(preview.Traditions.Count == 1 && preview.Traditions[0].Photo == null && preview.Routes.Count == 1 && preview.Cities.Single().DependencyOnly && preview.Cities[0].Description == "" && preview.Expenses.Count == 0 && preview.Budget == null, "selective export and minimal route dependencies");
    using (var zip = ZipFile.OpenRead(subset)) Check(zip.Entries.Count == 1, "unselected media omitted");
    var unsafeDestination = Path.Combine(root, "do-not-overwrite.db");
    File.WriteAllText(unsafeDestination, "keep this file");
    ExpectFailure(() => PortablePackageService.Export(unsafeDestination, local, all, true, true), "non-package export path rejected");
    Check(File.ReadAllText(unsafeDestination) == "keep this file", "existing non-package file preserved");
    var unknown = new HashSet<string>(all) { "t:99999999" };
    ExpectFailure(() => PortablePackageService.Export(full, local, unknown, true, true), "unknown selected record rejected");
    PortablePackageService.Export(full, local, all, true, true);
    preview = PortablePackageService.Preview(full);
    Check(preview.Traditions[0].Photo!.StartsWith("media/") && !preview.Traditions[0].Photo!.Contains("source-private-name"), "no source path in archive");
    // Regression: reimport into the sender must compare media bytes, not paths.
    var selfKeys = PortablePackageService.Choices(preview)
        .Where(x => x.Group == "Традиції" || x.Group == "Населені пункти")
        .Select(x => x.Key).ToHashSet();
    var selfResult = PortablePackageService.Import(full, preview, selfKeys, true, true);
    Check(selfResult.Traditions == 0 && selfResult.Cities == 0 && selfResult.Skipped == 3,
        "sender self-import with legacy media names adds no duplicate traditions or cities");
    var afterSelfImport = PortablePackageService.LoadLocal();
    Check(afterSelfImport.Traditions.Count == 2 && afterSelfImport.Cities.Count == 1,
        "original records preserved on sender");
    Setup("recipient");
    using (var db = new LocalTravelBookDbContext()) { db.Budgets.Add(new Budget { Id = 1, TotalAmount = 200 }); db.SaveChanges(); }
    using (var db = new TravelBookDbContext()) { db.Traditions.Add(new Tradition { Title = "Recipient original", Country = "Ukraine", Category = "General" }); db.SaveChanges(); }
    var result = PortablePackageService.Import(full, preview, all, true, true);
    Check(result.Traditions == 2 && result.Cities == 1 && result.Routes == 1 && result.Landmarks == 1 && result.Expenses == 1 && result.BudgetAdded, "all selected categories imported");
    var received = PortablePackageService.LoadLocal();
    Check(received.Traditions.Count == 3 && received.Budget == 1700 && received.Routes.Single().CityIds.Single() == received.Cities.Single().Id, "recipient data kept; relationships remapped; budget additive");
    Check(File.Exists(received.Traditions.Single(x => x.Title == "Test tradition").Photo), "photo restored");
    result = PortablePackageService.Import(full, preview, all, true, true);
    Check(result.Traditions == 0 && result.Cities == 0 && result.Routes == 0 && result.Expenses == 0 && !result.BudgetAdded, "repeat import does not duplicate records");
    Setup("namesake");
    using (var db = new LocalTravelBookDbContext())
    {
        db.Settlements.Add(new City { Name = "Vinnytsia", Country = "Ukraine", Description = "Different original city" });
        db.SaveChanges();
    }
    PortablePackageService.Import(full, preview, all, true, true);
    var routeOnly = PortablePackageService.Choices(preview).Where(x => x.Group == "Маршрути").Select(x => x.Key).ToHashSet();
    var partial = PortablePackageService.Import(full, preview, routeOnly, true, true);
    Check(partial.Routes == 0 && partial.Cities == 0, "partial repeat uses the previously imported complete city, not a namesake");
    string badJson = Path.Combine(root, "bad-json.travelbook");
    using (var archive = ZipFile.Open(badJson, ZipArchiveMode.Create))
    using (var stream = archive.CreateEntry("manifest.json").Open())
    using (var writer = new StreamWriter(stream)) writer.Write("{ broken json");
    ExpectFailure(() => PortablePackageService.Preview(badJson), "malformed manifest rejected");
    string unsafeZip = Path.Combine(root, "unsafe.travelbook");
    File.Copy(full, unsafeZip);
    using (var zip = ZipFile.Open(unsafeZip, ZipArchiveMode.Update)) { using var file = zip.CreateEntry("../evil.exe").Open(); file.WriteByte(1); }
    ExpectFailure(() => PortablePackageService.Preview(unsafeZip), "path traversal rejected");
    string corrupted = Path.Combine(root, "corrupt.travelbook");
    File.Copy(full, corrupted);
    using (var zip = ZipFile.Open(corrupted, ZipArchiveMode.Update))
    {
        var original = zip.Entries.First(x => x.FullName.StartsWith("media/")); var name = original.FullName; original.Delete();
        using var file = zip.CreateEntry(name).Open(); file.Write(new byte[] { 137,80,78,71,13,10,26,10,0 });
    }
    var corruptPreview = PortablePackageService.Preview(corrupted);
    ExpectFailure(() => PortablePackageService.Import(corrupted, corruptPreview, all, true, true), "wrong media hash rejected");
    Setup("rollback");
    using (var db = new SqliteConnection($"Data Source={LocalTravelBookDbContext.DatabasePath};Pooling=False"))
    {
        db.Open(); using var command = db.CreateCommand(); command.CommandText = "CREATE TRIGGER reject_expenses BEFORE INSERT ON Expenses BEGIN SELECT RAISE(ABORT, 'test rollback'); END"; command.ExecuteNonQuery();
    }
    ExpectFailure(() => PortablePackageService.Import(full, preview, all, true, true), "late DB failure detected");
    var rollback = PortablePackageService.LoadLocal();
    Check(rollback.Traditions.Count == 0 && rollback.Cities.Count == 0 && rollback.Routes.Count == 0 && rollback.Expenses.Count == 0, "both SQLite databases rolled back");
    Check(!Directory.EnumerateFiles(PortablePackageService.TestMediaRoot!, "*.png", SearchOption.AllDirectories).Any() && !Directory.EnumerateDirectories(PortablePackageService.TestMediaRoot!, ".stage-*").Any(), "failed import removes new media and staging directory");
    // Exercise the actual patched traditions context, not a stub.
    TravelBookDbContext.TestDatabasePath = Path.Combine(root, "old-traditions.db");
    using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = TravelBookDbContext.DatabasePath, Pooling = false }.ToString()))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Traditions (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL, Description TEXT NOT NULL, Country TEXT NOT NULL, CityOrVillage TEXT NULL, Category TEXT NOT NULL); INSERT INTO Traditions VALUES (1,'Legacy','Description','Ukraine',NULL,'General');";
        command.ExecuteNonQuery();
    }
    using (var db = new TravelBookDbContext())
    {
        var item = db.Traditions.Single();
        Check(item.Title == "Legacy" && item.ImagePath == null && item.VideoPath == null, "legacy schema upgraded without losing records");
        item.VideoPath = "example.mp4"; db.SaveChanges();
    }
    using (var db = new TravelBookDbContext()) Check(db.Traditions.Single().VideoPath == "example.mp4", "legacy schema upgrade is repeatable and video saved");
    Console.WriteLine("ALL PORTABLE PACKAGE SMOKE TESTS PASSED");
}
finally
{
    SqliteConnection.ClearAllPools();
    Directory.Delete(root, true);
}
void Setup(string name)
{
    PortablePackageService.TestMediaRoot = Path.Combine(root, name + "-media");
    TravelBookDbContext.TestDatabasePath = Path.Combine(root, name + "-traditions.db");
    LocalTravelBookDbContext.DatabasePath = Path.Combine(root, name + "-local.db");
    using var t = new TravelBookDbContext(); using var local = new LocalTravelBookDbContext(); local.Database.EnsureCreated();
}
static void Check(bool condition, string title)
{
    if (!condition) throw new Exception("FAIL: " + title);
    Console.WriteLine("PASS: " + title);
}
static void ExpectFailure(Action action, string title)
{
    try { action(); } catch (Exception ex) when (ex is InvalidDataException or SqliteException) { Console.WriteLine("PASS: " + title); return; }
    throw new Exception("FAIL: " + title);
}
