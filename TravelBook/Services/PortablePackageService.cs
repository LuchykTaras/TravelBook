using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TravelBook.DataTraditions;
using TravelBook.LocalData;
using TravelBook.Models;

namespace TravelBook.Services;

public sealed record SharedTradition(int Id, string Title, string Description, string Country, string? City, string Category, string? Photo, string? Video);
public sealed record SharedCity(int Id, string Name, string Country, string Description, string? Photo, bool DependencyOnly = false);
public sealed record SharedLandmark(int Id, int CityId, string Name, int Category, string Address, decimal Price, int Rating);
public sealed record SharedRoute(int Id, string Name, DateTime Created, List<int> CityIds);
public sealed record SharedExpense(int Id, string Title, int Category, decimal Amount, DateTime Date);
public sealed class SharedPackage
{
    public string Format { get; set; } = "";
    public int Version { get; set; }
    public List<SharedTradition> Traditions { get; set; } = new();
    public List<SharedCity> Cities { get; set; } = new();
    public List<SharedLandmark> Landmarks { get; set; } = new();
    public List<SharedRoute> Routes { get; set; } = new();
    public decimal? Budget { get; set; }
    public List<SharedExpense> Expenses { get; set; } = new();
}
public sealed record SharedChoice(string Key, string Group, string Label);
public sealed record SharedImportResult(int Traditions, int Cities, int Landmarks, int Routes, int Expenses, bool BudgetAdded, int Skipped);

public static class PortablePackageService
{
    private const string Format = "TravelBook.Share";
    private const int MaxRecords = 10000;
    private const int MaxManifest = 8 * 1024 * 1024;
    private const long MaxTotal = 2L * 1024 * 1024 * 1024;
    private static readonly HashSet<string> Images = new(StringComparer.Ordinal) { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico" };
    private static readonly HashSet<string> Videos = new(StringComparer.Ordinal) { ".mp4", ".m4v" };
    private static readonly JsonSerializerOptions Json = new() { MaxDepth = 24 };
    #if PORTABLE_PACKAGE_TEST
    internal static string? TestMediaRoot { get; set; }
#endif
    private static string MediaRoot =>
#if PORTABLE_PACKAGE_TEST
        TestMediaRoot ??
#endif
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TravelBook", "SharedMedia");
    private static string Key(string kind, int id) => kind + ":" + id.ToString(CultureInfo.InvariantCulture);

    public static SharedPackage LoadLocal()
    {
        using var traditions = new TravelBookDbContext();
        using var local = new LocalTravelBookDbContext();
        var p = new SharedPackage { Format = Format, Version = 1 };
        p.Traditions = traditions.Traditions.AsNoTracking().ToList().Select(t => new SharedTradition(t.Id, t.Title, t.Description, t.Country, t.CityOrVillage, t.Category, t.ImagePath, t.VideoPath)).ToList();
        p.Cities = local.Settlements.AsNoTracking().ToList().Select(c => new SharedCity(c.Id, c.Name, c.Country, c.Description, c.ImagePath)).ToList();
        p.Landmarks = local.Landmarks.AsNoTracking().ToList().Select(a => new SharedLandmark(a.Id, a.CityId, a.Name, (int)a.Category, a.Address, a.EntryPrice, a.Rating)).ToList();
        p.Routes = local.Routes.AsNoTracking().Include(r => r.RouteSettlements).ToList().Select(r => new SharedRoute(r.Id, r.Name, r.CreatedDate, r.RouteSettlements.OrderBy(x => x.Position).Select(x => x.SettlementId).ToList())).ToList();
        p.Budget = local.Budgets.AsNoTracking().SingleOrDefault(b => b.Id == 1)?.TotalAmount;
        p.Expenses = local.Expenses.AsNoTracking().Where(e => e.BudgetId == 1).ToList().Select(e => new SharedExpense(e.Id, e.Title, (int)e.Category, e.Amount, e.Date)).ToList();
        return p;
    }

    public static List<SharedChoice> Choices(SharedPackage p)
    {
        var result = new List<SharedChoice>();
        var cities = p.Cities.ToDictionary(c => c.Id);
        result.AddRange(p.Traditions.Select(x => new SharedChoice(Key("t", x.Id), "Традиції", $"{x.Title} — {x.Country}")));
        result.AddRange(p.Cities.Where(x => !x.DependencyOnly).Select(x => new SharedChoice(Key("c", x.Id), "Населені пункти", $"{x.Name}, {x.Country}")));
        result.AddRange(p.Landmarks.Select(x => new SharedChoice(Key("l", x.Id), "Пам’ятки", $"{x.Name} — {cities[x.CityId].Name}")));
        result.AddRange(p.Routes.Select(x => new SharedChoice(Key("r", x.Id), "Маршрути", x.Name)));
        if (p.Budget.HasValue) result.Add(new SharedChoice("budget", "Бюджет", $"Сума бюджету: {p.Budget.Value:N2} грн (додати до наявної)"));
        result.AddRange(p.Expenses.Select(x => new SharedChoice(Key("e", x.Id), "Витрати", $"{x.Title} — {x.Amount:N2} грн, {x.Date:dd.MM.yyyy}")));
        return result;
    }

    private static SharedPackage Select(SharedPackage p, HashSet<string> keys, bool photos, bool videos)
    {
        var selected = new SharedPackage { Format = Format, Version = 1 };
        selected.Traditions = p.Traditions.Where(x => keys.Contains(Key("t", x.Id))).Select(x => x with { Photo = photos ? EmptyToNull(x.Photo) : null, Video = videos ? EmptyToNull(x.Video) : null }).ToList();
        selected.Landmarks = p.Landmarks.Where(x => keys.Contains(Key("l", x.Id))).ToList();
        selected.Routes = p.Routes.Where(x => keys.Contains(Key("r", x.Id))).ToList();
        var dependencies = selected.Landmarks.Select(x => x.CityId).Concat(selected.Routes.SelectMany(x => x.CityIds)).ToHashSet();
        foreach (var city in p.Cities)
        {
            if (!city.DependencyOnly && keys.Contains(Key("c", city.Id))) selected.Cities.Add(city with { Photo = photos ? EmptyToNull(city.Photo) : null });
            else if (dependencies.Contains(city.Id)) selected.Cities.Add(city with { Description = "", Photo = null, DependencyOnly = true });
        }
        selected.Budget = keys.Contains("budget") ? p.Budget : null;
        selected.Expenses = p.Expenses.Where(x => keys.Contains(Key("e", x.Id))).ToList();
        Validate(selected, false);
        var selectedKeys = Choices(selected).Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        if (selectedKeys.Count == 0) throw new InvalidDataException("Не вибрано жодного запису.");
        if (!selectedKeys.SetEquals(keys)) throw new InvalidDataException("Вибір містить недоступні записи. Оновіть перелік і повторіть вибір.");
        return selected;
    }

    public static void Export(string destination, SharedPackage local, HashSet<string> keys, bool photos, bool videos)
    {
        if (!string.Equals(Path.GetExtension(destination), ".travelbook", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Файл експорту повинен мати розширення .travelbook.");
        var p = Select(local, keys, photos, videos);
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        long total = 0;
        try
        {
            using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                var written = new HashSet<string>(StringComparer.Ordinal);
                string? AddMedia(string? value, bool video)
                {
                    if (value == null) return null;
                    var source = MediaImportService.ResolveStoredPath(value) ?? throw new InvalidDataException("Відсутній шлях до медіа.");
                    var ext = Path.GetExtension(source).ToLowerInvariant();
                    CheckExtension(ext, video);
                    using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
                    var length = input.Length;
                    CheckLength(length, video);
                    CheckHeader(input, ext);
                    var hash = Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
                    var name = "media/" + hash + ext;
                    if (!written.Add(name)) return name;
                    total = checked(total + length);
                    if (total > MaxTotal) throw new InvalidDataException("Медіа пакета перевищують 2 ГіБ.");
                    input.Position = 0;
                    using var output = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
                    CopyExact(input, output, length);
                    return name;
                }
                p.Traditions = p.Traditions.Select(x => x with { Photo = AddMedia(x.Photo, false), Video = AddMedia(x.Video, true) }).ToList();
                p.Cities = p.Cities.Select(x => x with { Photo = AddMedia(x.Photo, false) }).ToList();
                Validate(p, true);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(p, Json);
                if (bytes.Length > MaxManifest) throw new InvalidDataException("Маніфест завеликий.");
                using var manifest = archive.CreateEntry("manifest.json", CompressionLevel.Optimal).Open();
                manifest.Write(bytes);
            }
            File.Move(temp, destination, true);
        }
        finally { try { File.Delete(temp); } catch { } }
    }

    public static SharedPackage Preview(string source)
    {
        using var zip = Open(source);
        return ReadManifest(zip);
    }

    public static SharedImportResult Import(string source, SharedPackage preview, HashSet<string> keys, bool photos, bool videos)
    {
        using var zip = Open(source);
        var actual = ReadManifest(zip);
        if (!JsonSerializer.SerializeToUtf8Bytes(actual, Json).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(preview, Json)))
            throw new InvalidDataException("Пакет змінився після перегляду. Відкрийте його знову.");
        var p = Select(actual, keys, photos, videos);
        // Hold the same per-user lock until both SQL rollback and media cleanup finish.
        // A second application instance must not reuse a file that this import may remove.
        Directory.CreateDirectory(MediaRoot);
        using var importLock = AcquireImportLock();
        var staged = new Dictionary<string, string>(StringComparer.Ordinal);
        var newFiles = new List<string>();
        var stage = Path.Combine(MediaRoot, ".stage-" + Guid.NewGuid().ToString("N"));
        long total = 0;
        bool committed = false;
        Directory.CreateDirectory(stage);
        try
        {
            string? StageMedia(string? name, bool video)
            {
                if (name == null) return null;
                ValidateReference(name, video);
                var final = Path.Combine(MediaRoot, Path.GetFileName(name));
                if (staged.ContainsKey(final)) return final;
                var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Медіа відсутні в пакеті.");
                CheckLength(entry.Length, video);
                total = checked(total + entry.Length);
                if (total > MaxTotal) throw new InvalidDataException("Медіа пакета перевищують 2 ГіБ.");
                var temp = Path.Combine(stage, Path.GetFileName(name));
                using (var input = entry.Open())
                using (var output = new FileStream(temp, FileMode.CreateNew)) CopyExact(input, output, entry.Length);
                using (var input = File.OpenRead(temp))
                {
                    CheckHeader(input, Path.GetExtension(name));
                    var hash = Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
                    if (hash != Path.GetFileNameWithoutExtension(name)) throw new InvalidDataException("Контрольна сума медіа не збігається.");
                }
                staged.Add(final, temp);
                return final;
            }
            p.Traditions = p.Traditions.Select(x => x with { Photo = StageMedia(x.Photo, false), Video = StageMedia(x.Video, true) }).ToList();
            p.Cities = p.Cities.Select(x => x with { Photo = StageMedia(x.Photo, false) }).ToList();
            using (var ensure = new TravelBookDbContext()) { }
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = LocalTravelBookDbContext.DatabasePath, ForeignKeys = true, Pooling = false }.ToString());
            connection.Open();
            using (var attach = connection.CreateCommand())
            {
                attach.CommandText = "ATTACH DATABASE $path AS share_traditions";
                attach.Parameters.AddWithValue("$path", TravelBookDbContext.DatabasePath);
                attach.ExecuteNonQuery();
            }
            using var tx = connection.BeginTransaction();
            Execute("CREATE TABLE IF NOT EXISTS main.TravelBookShareImports (Fingerprint TEXT PRIMARY KEY NOT NULL)");
            foreach (var (final, temp) in staged)
            {
                if (File.Exists(final))
                {
                    using var existing = File.OpenRead(final);
                    if (Convert.ToHexString(SHA256.HashData(existing)).ToLowerInvariant() != Path.GetFileNameWithoutExtension(final))
                        throw new InvalidDataException("Локальна копія медіа пошкоджена.");
                }
                else { File.Move(temp, final); newFiles.Add(final); }
            }
            int traditions = 0, cities = 0, landmarks = 0, routes = 0, expenses = 0, skipped = 0;
            bool budgetAdded = false;
            var cityMap = new Dictionary<int, long>();
            var manifestCities = actual.Cities.ToDictionary(x => x.Id);
            var mediaHashes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var city in p.Cities)
            {
                object? existing;
                if (city.DependencyOnly)
                {
                    var original = manifestCities[city.Id];
                    // Prefer the exact previously imported full city when the recipient
                    // chooses only a dependent route/landmark on a later import.
                    existing = original.DependencyOnly ? null : FindCity(original, original.Photo);
                    if (existing == null && !original.DependencyOnly && original.Photo != null)
                    {
                        existing = FindCity(original, null);
                    }
                    existing ??= Scalar("SELECT Id FROM main.Settlements WHERE Name = $n COLLATE NOCASE AND Country = $c COLLATE NOCASE ORDER BY Id LIMIT 1", ("$n", city.Name), ("$c", city.Country));
                }
                else
                {
                    existing = FindCity(city, city.Photo);
                }
                if (existing != null && existing != DBNull.Value)
                {
                    cityMap.Add(city.Id, Convert.ToInt64(existing));
                    if (!city.DependencyOnly) skipped++;
                    continue;
                }
                Execute("INSERT INTO main.Settlements (Name,Country,Description,ImagePath) VALUES ($n,$c,$d,$p)", ("$n", city.Name), ("$c", city.Country), ("$d", city.Description), ("$p", city.Photo ?? ""));
                cityMap.Add(city.Id, LastId()); cities++;
            }
            foreach (var item in p.Traditions)
            {
                if (!New("tradition", new { item.Title, item.Description, item.Country, City = item.City ?? "", item.Category, Photo = MediaKey(item.Photo), Video = MediaKey(item.Video) })) { skipped++; continue; }
                var exists = FindTradition(item);
                if (exists != null) { skipped++; continue; }
                Execute("INSERT INTO share_traditions.Traditions (Title,Description,Country,CityOrVillage,Category,ImagePath,VideoPath) VALUES ($t,$d,$c,$v,$g,$p,$m)", ("$t", item.Title), ("$d", item.Description), ("$c", item.Country), ("$v", item.City), ("$g", item.Category), ("$p", item.Photo), ("$m", item.Video)); traditions++;
            }
            foreach (var item in p.Landmarks)
            {
                var cityId = cityMap[item.CityId];
                if (!New("landmark", new { cityId, item.Name, item.Category, item.Address, item.Price, item.Rating })) { skipped++; continue; }
                Execute("INSERT INTO main.Landmarks (CityId,Name,Category,Address,EntryPrice,Rating) VALUES ($c,$n,$g,$a,$p,$r)", ("$c", cityId), ("$n", item.Name), ("$g", item.Category), ("$a", item.Address), ("$p", item.Price), ("$r", item.Rating)); landmarks++;
            }
            foreach (var item in p.Routes)
            {
                var ids = item.CityIds.Select(id => cityMap[id]).ToList();
                if (!New("route", new { item.Name, item.Created, ids })) { skipped++; continue; }
                Execute("INSERT INTO main.Routes (Name,CreatedDate) VALUES ($n,$d)", ("$n", item.Name), ("$d", item.Created));
                var routeId = LastId();
                for (int i = 0; i < ids.Count; i++) Execute("INSERT INTO main.RouteSettlements (RouteId,SettlementId,Position) VALUES ($r,$c,$p)", ("$r", routeId), ("$c", ids[i]), ("$p", i));
                routes++;
            }
            if (p.Budget.HasValue || p.Expenses.Count > 0)
                Execute("INSERT OR IGNORE INTO main.Budgets (Id,TotalAmount) VALUES (1,'0')");
            if (p.Budget is decimal amount)
            {
                if (New("budget", amount))
                {
                    var current = Convert.ToDecimal(Scalar("SELECT TotalAmount FROM main.Budgets WHERE Id=1"), CultureInfo.InvariantCulture);
                    Execute("UPDATE main.Budgets SET TotalAmount=$a WHERE Id=1", ("$a", checked(current + amount)));
                    budgetAdded = true;
                }
                else skipped++;
            }
            foreach (var item in p.Expenses)
            {
                if (!New("expense", new { item.Title, item.Category, item.Amount, item.Date })) { skipped++; continue; }
                Execute("INSERT INTO main.Expenses (BudgetId,Title,Category,Amount,Date) VALUES (1,$t,$g,$a,$d)", ("$t", item.Title), ("$g", item.Category), ("$a", item.Amount), ("$d", item.Date)); expenses++;
            }
            tx.Commit(); committed = true;
            return new SharedImportResult(traditions, cities, landmarks, routes, expenses, budgetAdded, skipped);

            SqliteCommand Command(string sql, params (string, object?)[] args)
            {
                var command = connection.CreateCommand(); command.Transaction = tx; command.CommandText = sql;
                foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
                return command;
            }
            int Execute(string sql, params (string, object?)[] args) { using var command = Command(sql, args); return command.ExecuteNonQuery(); }
            object? Scalar(string sql, params (string, object?)[] args) { using var command = Command(sql, args); return command.ExecuteScalar(); }
            long LastId() => Convert.ToInt64(Scalar("SELECT last_insert_rowid()"));

            long? FindCity(SharedCity item, string? expectedPhoto)
            {
                using var command = Command(
                    "SELECT Id, ImagePath FROM main.Settlements WHERE Name=$n AND Country=$c AND Description=$d ORDER BY Id",
                    ("$n", item.Name), ("$c", item.Country), ("$d", item.Description));
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    if (SameMedia(reader.IsDBNull(1) ? null : reader.GetString(1), expectedPhoto))
                        return reader.GetInt64(0);
                return null;
            }

            long? FindTradition(SharedTradition item)
            {
                using var command = Command(
                    "SELECT Id, ImagePath, VideoPath FROM share_traditions.Traditions WHERE Title=$t AND Description=$d AND Country=$c AND COALESCE(CityOrVillage,'')=$v AND Category=$g ORDER BY Id",
                    ("$t", item.Title), ("$d", item.Description), ("$c", item.Country),
                    ("$v", item.City ?? ""), ("$g", item.Category));
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    if (SameMedia(reader.IsDBNull(1) ? null : reader.GetString(1), item.Photo)
                        && SameMedia(reader.IsDBNull(2) ? null : reader.GetString(2), item.Video))
                        return reader.GetInt64(0);
                return null;
            }

            bool SameMedia(string? storedPath, string? expectedReference)
            {
                // The package uses SHA-256-based names; legacy files may use arbitrary names.
                // Missing media is not equivalent to a present file.
                if (string.IsNullOrWhiteSpace(expectedReference))
                    return string.IsNullOrWhiteSpace(storedPath);
                if (string.IsNullOrWhiteSpace(storedPath)) return false;
                var expectedHash = Path.GetFileNameWithoutExtension(expectedReference);
                if (!mediaHashes.TryGetValue(storedPath, out var hash))
                {
                    try
                    {
                        var path = MediaImportService.ResolveStoredPath(storedPath);
                        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                        {
                            using var stream = File.OpenRead(path);
                            if (stream.Length <= MediaImportService.MaxVideoBytes)
                                hash = Convert.ToHexString(SHA256.HashData(stream));
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        // A missing or unreadable legacy file must not cause a false match.
                    }
                    mediaHashes[storedPath] = hash;
                }
                return hash != null && string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase);
            }

            bool New(string kind, object value)
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(kind + ":" + JsonSerializer.Serialize(value, Json))));
                return Execute("INSERT OR IGNORE INTO main.TravelBookShareImports (Fingerprint) VALUES ($h)", ("$h", hash)) == 1;
            }
        }
        finally
        {
            if (!committed) foreach (var file in newFiles) { try { File.Delete(file); } catch { } }
            try { Directory.Delete(stage, true); } catch { }
        }
    }

    private static FileStream AcquireImportLock()
    {
        try
        {
            return new FileStream(Path.Combine(MediaRoot, ".import.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException("Інший імпорт вже виконується або сховище медіа недоступне. Повторіть спробу.", ex);
        }
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string? MediaKey(string? value) => value == null ? null : Path.GetFileName(value);

    private static ZipArchive Open(string source)
    {
        if (new FileInfo(source).Length > MaxTotal + MaxManifest + 32L * 1024 * 1024) throw new InvalidDataException("Пакет завеликий.");
        var zip = ZipFile.OpenRead(source);
        try
        {
            if (zip.Entries.Count > 2 * MaxRecords + 1 || zip.Entries.Select(e => e.FullName).Distinct(StringComparer.Ordinal).Count() != zip.Entries.Count)
                throw new InvalidDataException("Некоректний ZIP-архів.");
            long total = 0;
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName == "manifest.json") { if (entry.Length > MaxManifest) throw new InvalidDataException("Маніфест завеликий."); continue; }
                bool video = Videos.Contains(Path.GetExtension(entry.FullName));
                ValidateReference(entry.FullName, video); CheckLength(entry.Length, video);
                total = checked(total + entry.Length);
                if (total > MaxTotal) throw new InvalidDataException("Архів містить забагато медіа.");
            }
            return zip;
        }
        catch { zip.Dispose(); throw; }
    }

    private static SharedPackage ReadManifest(ZipArchive zip)
    {
        var entry = zip.GetEntry("manifest.json") ?? throw new InvalidDataException("В архіві немає маніфесту TravelBook.");
        if (entry.Length <= 0 || entry.Length > MaxManifest) throw new InvalidDataException("Некоректний розмір маніфесту.");
        using var memory = new MemoryStream();
        using (var input = entry.Open()) CopyExact(input, memory, entry.Length);
        SharedPackage p;
        try
        {
            p = JsonSerializer.Deserialize<SharedPackage>(memory.ToArray(), Json) ?? throw new InvalidDataException("Порожній маніфест.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Пошкоджений JSON-маніфест TravelBook.", ex);
        }
        Validate(p, true);
        var refs = p.Traditions.SelectMany(t => new[] { t.Photo, t.Video }).Concat(p.Cities.Select(c => c.Photo)).Where(x => x != null).Cast<string>().ToHashSet(StringComparer.Ordinal);
        if (!refs.SetEquals(zip.Entries.Where(x => x.FullName != "manifest.json").Select(x => x.FullName))) throw new InvalidDataException("Перелік медіа не відповідає маніфесту.");
        return p;
    }

    private static void Validate(SharedPackage p, bool refs)
    {
        if (p.Format != Format || p.Version != 1 || p.Traditions == null || p.Cities == null || p.Landmarks == null || p.Routes == null || p.Expenses == null)
            throw new InvalidDataException("Непідтримуваний формат TravelBook.");
        if ((long)p.Traditions.Count + p.Cities.Count + p.Landmarks.Count + p.Routes.Count + p.Expenses.Count > MaxRecords) throw new InvalidDataException("Забагато записів.");
        static void Require(string? value, bool nonempty = false) { if (value == null || value.Length > 65536 || (nonempty && string.IsNullOrWhiteSpace(value))) throw new InvalidDataException("Некоректне текстове поле."); }
        static void Ids(IEnumerable<int> values) { var list = values.ToList(); if (list.Any(x => x <= 0) || list.Distinct().Count() != list.Count) throw new InvalidDataException("Некоректні ідентифікатори пакета."); }
        if (p.Traditions.Any(x => x == null) || p.Cities.Any(x => x == null) || p.Landmarks.Any(x => x == null) || p.Routes.Any(x => x == null) || p.Expenses.Any(x => x == null)) throw new InvalidDataException("Порожній запис.");
        Ids(p.Traditions.Select(x => x.Id)); Ids(p.Cities.Select(x => x.Id)); Ids(p.Landmarks.Select(x => x.Id)); Ids(p.Routes.Select(x => x.Id)); Ids(p.Expenses.Select(x => x.Id));
        var cities = p.Cities.Select(x => x.Id).ToHashSet();
        foreach (var t in p.Traditions) { Require(t.Title, true); Require(t.Description); Require(t.Country, true); Require(t.Category); if (t.City != null) Require(t.City); if (refs) { ValidateReference(t.Photo, false); ValidateReference(t.Video, true); } }
        foreach (var c in p.Cities) { Require(c.Name, true); Require(c.Country, true); Require(c.Description); if (c.DependencyOnly && (c.Description != "" || c.Photo != null)) throw new InvalidDataException("Некоректна залежність населеного пункту."); if (refs) ValidateReference(c.Photo, false); }
        foreach (var a in p.Landmarks) { Require(a.Name, true); Require(a.Address); if (!cities.Contains(a.CityId) || !Enum.IsDefined(typeof(AttractionCategory), a.Category) || a.Price < 0 || a.Rating is < 1 or > 5) throw new InvalidDataException("Некоректна пам’ятка."); }
        long positions = 0;
        foreach (var r in p.Routes) { Require(r.Name, true); if (r.CityIds == null || r.CityIds.Any(id => !cities.Contains(id))) throw new InvalidDataException("Некоректний маршрут."); positions += r.CityIds.Count; if (positions > 50000) throw new InvalidDataException("Забагато пунктів маршрутів."); }
        if (p.Budget < 0) throw new InvalidDataException("Некоректний бюджет.");
        foreach (var e in p.Expenses) { Require(e.Title, true); if (e.Amount < 0 || !Enum.IsDefined(typeof(ExpenseCategory), e.Category)) throw new InvalidDataException("Некоректна витрата."); }
    }

    private static void ValidateReference(string? name, bool video)
    {
        if (name == null) return;
        var ext = Path.GetExtension(name);
        CheckExtension(ext, video);
        if (!name.StartsWith("media/", StringComparison.Ordinal) || name.Length != 6 + 64 + ext.Length || !name.AsSpan(6, 64).ToString().All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f')) throw new InvalidDataException("Небезпечний шлях у пакеті.");
    }
    private static void CheckExtension(string ext, bool video) { if (!(video ? Videos : Images).Contains(ext)) throw new InvalidDataException("Непідтримуваний формат медіа: " + ext); }
    private static void CheckLength(long length, bool video) { if (length <= 0 || length > (video ? MediaImportService.MaxVideoBytes : MediaImportService.MaxImageBytes)) throw new InvalidDataException("Некоректний розмір медіа."); }
    private static void CopyExact(Stream input, Stream output, long length)
    {
        var buffer = new byte[81920]; long total = 0; int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0) { total += read; if (total > length) throw new InvalidDataException("Розмір файлу не відповідає архіву."); output.Write(buffer, 0, read); }
        if (total != length) throw new InvalidDataException("Пошкоджений файл у пакеті.");
    }
    private static void CheckHeader(Stream stream, string extension)
    {
        Span<byte> b = stackalloc byte[12]; b.Clear(); int count = stream.ReadAtLeast(b, 12, false); stream.Position = 0;
        // Only recognized native formats; never unpack executables or arbitrary paths.
        bool valid = extension switch
        {
            ".jpg" or ".jpeg" => count >= 3 && b[0] == 0xff && b[1] == 0xd8 && b[2] == 0xff,
            ".png" => count >= 8 && b[..8].SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }),
            ".bmp" => count >= 2 && b[0] == 'B' && b[1] == 'M',
            ".gif" => count >= 6 && (b[..6].SequenceEqual("GIF87a"u8) || b[..6].SequenceEqual("GIF89a"u8)),
            ".tif" or ".tiff" => count >= 4 && (b[..4].SequenceEqual(new byte[] { 73,73,42,0 }) || b[..4].SequenceEqual(new byte[] { 77,77,0,42 })),
            ".ico" => count >= 4 && b[..4].SequenceEqual(new byte[] { 0,0,1,0 }),
            ".mp4" or ".m4v" => count >= 12 && b[4..8].SequenceEqual("ftyp"u8),
            _ => false
        };
        if (!valid) throw new InvalidDataException("Вміст медіафайлу не відповідає формату.");
    }
}
