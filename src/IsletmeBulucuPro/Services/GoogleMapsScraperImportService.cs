using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Reflection;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record RejectedResult(string Name, string Address, string Reason, string? Phone, string? SourceUrl);

// Runs the official Windows binary and reads its CSV/JSONL output. No API key is used.
public sealed class GoogleMapsScraperImportService : IBusinessSearchService
{
    public string ProviderId => "google-maps-scraper-import";
    public string DisplayName => "Google Maps Scraper";
    public string Attribution => "Kaynak: Google Maps (harici tarayıcı çıktısı)";
    public bool CanExport => true;
    public string ResultsPath { get; set; } = "";
    public string EnginePath { get; set; } = "";
    public IReadOnlyList<int> DepthOptions { get; } = Enumerable.Range(1, 10).ToArray();
    private int _searchDepth = 10;
    public int SearchDepth { get => _searchDepth; set => _searchDepth = Math.Clamp(value, 1, 10); }
    public int RawResultCount { get; private set; }
    public int SourceRejectedCount { get; private set; }
    public IReadOnlyList<RejectedResult> Rejected { get; private set; } = [];
    public event Action<string>? ProgressChanged;
    private const string EngineHash = "6d99f69cb8d38a35cba7addd5b791fd16585d938ffb8f4fe44c1ec79feb3e773";
    public string SuggestedQuery { get; private set; } = "";
    public override string ToString() => DisplayName;
    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken) => Task.FromResult(ResolveEnginePath() is not null);

    public async Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        RawResultCount = 0;
        SourceRejectedCount = 0;
        Rejected = [];
        SuggestedQuery = string.Join(' ', new[] { query.Keyword, query.Sector, query.District, query.City, "Türkiye" }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        if (query.PageToken is not null) return new BusinessSearchPage([], null);
        string resultsPath;
        string? temporaryDirectory = null;
        if (string.IsNullOrWhiteSpace(ResultsPath))
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), "IsletmeBulucuPro", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryDirectory);
            resultsPath = Path.Combine(temporaryDirectory, "results.csv");
            try { await RunEngineAsync(SuggestedQuery, temporaryDirectory, resultsPath, cancellationToken); }
            catch { TryDelete(temporaryDirectory); throw; }
        }
        else
        {
            resultsPath = ResultsPath;
            if (!File.Exists(resultsPath)) throw new FileNotFoundException("Harici sonuç dosyası bulunamadı.", resultsPath);
        }
        try
        {
        var extension = Path.GetExtension(resultsPath).ToLowerInvariant();
        if (extension is not (".csv" or ".jsonl"))
            throw new InvalidDataException("Yalnızca google-maps-scraper CSV veya JSONL çıktısı desteklenir.");
        var results = extension == ".csv" ? ReadCsv(resultsPath, cancellationToken) : await ReadJsonLinesAsync(resultsPath, cancellationToken);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<Business>();
        var rejected = new List<RejectedResult>();
        foreach (var item in results)
        {
            string? reason = null;
            if (query.WithoutWebsite && !string.IsNullOrWhiteSpace(item.Website)) reason = "Web sitesi var (\"web sitesi bilgisi olmayan\" filtresi)";
            else if (!RegionMatches(item.Address, query)) reason = "Başka il/ilçe adresi";
            else if (!MatchesSearchTerms(item, query)) reason = "Anahtar kelime/sektör uymuyor";
            else if (!seen.Add(item.PlaceId)) reason = "Mükerrer kayıt";
            if (reason is null) kept.Add(item);
            else rejected.Add(new RejectedResult(item.Name, item.Address, reason, item.Phone, item.SourceUrl));
        }
        Rejected = rejected;
        SourceRejectedCount = RawResultCount - kept.Count;
        return new BusinessSearchPage(kept.ToArray(), null);
        }
        finally { if (temporaryDirectory is not null) TryDelete(temporaryDirectory); }
    }

    private static void TryDelete(string directory)
    {
        try { Directory.Delete(directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string? ResolveEnginePath()
    {
        if (!string.IsNullOrWhiteSpace(EnginePath)) return File.Exists(EnginePath) ? EnginePath : null;
        var adjacent = Path.Combine(AppContext.BaseDirectory, "google-maps-scraper.exe");
        if (File.Exists(adjacent)) return adjacent;
        var resource = Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("google-maps-scraper.exe", StringComparison.OrdinalIgnoreCase));
        if (resource is null) return null;
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro", "engine");
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, "google-maps-scraper-1.30.1.exe");
        if (File.Exists(target) && Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))).Equals(EngineHash, StringComparison.OrdinalIgnoreCase)) return target;
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)!)
        using (var output = File.Create(target)) input.CopyTo(output);
        if (!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))).Equals(EngineHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Paketlenmiş scraper motorunun SHA-256 doğrulaması başarısız.");
        return target;
    }

    private async Task RunEngineAsync(string phrase, string directory, string outputPath, CancellationToken token)
    {
        var engine = ResolveEnginePath() ?? throw new FileNotFoundException("Google Maps Scraper Windows motoru bulunamadı. Motorun windows-amd64.exe dosyasını uygulama yanına koyun.");
        ProgressChanged?.Invoke("Paketlenmiş tarayıcı hazırlanıyor…");
        var runtimeDirectory = ResolveRuntimeDirectory();
        var inputPath = Path.Combine(directory, "queries.txt");
        await File.WriteAllTextAsync(inputPath, phrase + Environment.NewLine, token);
        ProgressChanged?.Invoke("Harici motor aranıyor · 0 sonuç");
        await StartProcessAsync(engine, ["-input", inputPath, "-results", outputPath, "-depth", SearchDepth.ToString(CultureInfo.InvariantCulture), "-exit-on-inactivity", "3m"], directory, token,
            runtimeDirectory, progressFile: outputPath);
        if (!File.Exists(outputPath)) throw new InvalidDataException("Harici motor sonuç dosyası üretmedi.");
    }

    private static string ResolveRuntimeDirectory()
    {
        var adjacent = Path.Combine(AppContext.BaseDirectory, "scraper-runtime");
        if (RuntimeReady(adjacent)) return adjacent;
        var resource = Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith("google-maps-scraper-runtime.zip", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException("Paketlenmiş Playwright driver ve Chromium bulunamadı.");
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsletmeBulucuPro", "scraper-runtime-1.64.1");
        if (RuntimeReady(target)) return target;
        Directory.CreateDirectory(target);
        using var archive = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)!;
        ZipFile.ExtractToDirectory(archive, target, overwriteFiles: true);
        if (!RuntimeReady(target)) throw new InvalidDataException("Paketlenmiş Playwright driver veya Chromium eksik.");
        return target;
    }

    private static bool RuntimeReady(string directory) =>
        File.Exists(Path.Combine(directory, "driver", "node.exe")) &&
        File.Exists(Path.Combine(directory, "driver", "package", "cli.js")) &&
        Directory.Exists(Path.Combine(directory, "browsers")) &&
        Directory.EnumerateFiles(Path.Combine(directory, "browsers"), "chrome.exe", System.IO.SearchOption.AllDirectories).Any();

    private async Task StartProcessAsync(string engine, IReadOnlyList<string> arguments, string directory, CancellationToken token,
        string runtimeDirectory, string? progressFile = null)
    {
        var start = new ProcessStartInfo(engine) { WorkingDirectory = directory, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["PLAYWRIGHT_DRIVER_PATH"] = Path.Combine(runtimeDirectory, "driver");
        start.Environment["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(runtimeDirectory, "browsers");
        if (OperatingSystem.IsWindows()) start.Environment["NODE_EXTRA_CA_CERTS"] = PrepareWindowsCaBundle();
        using var process = new Process { StartInfo = start };
        var blocked = false;
        var stderr = new Queue<string>();
        var stdout = new Queue<string>();
        var outputLock = new object();
        void HandleLine(string? line, Queue<string> destination)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            var clean = new string(line.Where(ch => !char.IsControl(ch) || ch == '\t').ToArray()).Trim();
            if (clean.Length > 240) clean = clean[..240];
            lock (outputLock)
            {
                destination.Enqueue(clean);
                if (destination.Count > 6) destination.Dequeue();
            }
            if (new[] { "captcha", "unusual traffic", "access denied", "verify you are human", "403 forbidden" }
                .Any(term => line.Contains(term, StringComparison.OrdinalIgnoreCase)))
            { blocked = true; if (!process.HasExited) process.Kill(entireProcessTree: true); }
        }
        process.OutputDataReceived += (_, e) => HandleLine(e.Data, stdout);
        process.ErrorDataReceived += (_, e) => HandleLine(e.Data, stderr);
        if (!process.Start()) throw new InvalidOperationException("Harici motor başlatılamadı.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var registration = token.Register(() => { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } });
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        while (!process.HasExited)
        {
            token.ThrowIfCancellationRequested();
            if (timeout.IsCancellationRequested) { process.Kill(entireProcessTree: true); throw new TimeoutException("Harici motor zaman aşımına uğradı."); }
            if (progressFile is not null && File.Exists(progressFile))
            {
                try
                {
                    using var file = new FileStream(progressFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(file);
                    var lines = 0;
                    while (await reader.ReadLineAsync(token) is not null) lines++;
                    ProgressChanged?.Invoke($"Harici motor aranıyor · yaklaşık {Math.Max(0, lines - 1)} sonuç");
                }
                catch (IOException) { }
            }
            await Task.Delay(1000, token);
        }
        await process.WaitForExitAsync(CancellationToken.None);
        process.WaitForExit(); // Drain asynchronous stdout/stderr event handlers.
        token.ThrowIfCancellationRequested();
        string detail;
        lock (outputLock) detail = string.Join(" | ", stderr.Count > 0 ? stderr : stdout);
        if (detail.Length > 900) detail = detail[^900..];
        if (blocked) throw new InvalidOperationException($"CAPTCHA veya erişim engeli algılandı; arama durduruldu. {detail}");
        if (process.ExitCode != 0) throw new InvalidOperationException($"Harici motor hata kodu {process.ExitCode}: {detail}");
    }

    private static string PrepareWindowsCaBundle()
    {
        var bundle = new StringBuilder();
        foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
        {
            using var store = new X509Store(StoreName.Root, location);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            foreach (var certificate in store.Certificates)
                bundle.AppendLine(certificate.ExportCertificatePem());
        }
        var existing = Environment.GetEnvironmentVariable("NODE_EXTRA_CA_CERTS");
        if (!string.IsNullOrWhiteSpace(existing))
        {
            if (!File.Exists(existing)) throw new FileNotFoundException("NODE_EXTRA_CA_CERTS sertifika dosyası bulunamadı.", existing);
            bundle.AppendLine(File.ReadAllText(existing));
        }
        if (bundle.Length == 0) throw new InvalidOperationException("Windows güvenilir kök sertifikaları okunamadı.");
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsletmeBulucuPro", "engine", "windows-trust-roots.pem");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, bundle.ToString(), new UTF8Encoding(false));
        return path;
    }

    private List<Business> ReadCsv(string path, CancellationToken token)
    {
        using var parser = new TextFieldParser(path);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        var headers = parser.ReadFields() ?? throw new InvalidDataException("CSV başlığı eksik.");
        var indexes = headers.Select((value, index) => (value, index)).ToDictionary(x => x.value.TrimStart('\uFEFF'), x => x.index);
        var results = new List<Business>();
        while (!parser.EndOfData)
        {
            token.ThrowIfCancellationRequested();
            var row = parser.ReadFields();
            if (row is null) continue;
            RawResultCount++;
            string? Get(string key) => indexes.TryGetValue(key, out var index) && index < row.Length ? row[index] : null;
            var item = Map(Get);
            if (item is not null) results.Add(item);
        }
        return results;
    }

    private async Task<List<Business>> ReadJsonLinesAsync(string path, CancellationToken token)
    {
        var results = new List<Business>();
        using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            RawResultCount++;
            using var json = JsonDocument.Parse(line);
            string? Get(string key) => json.RootElement.TryGetProperty(key, out var value) ? value.ToString() : null;
            var item = Map(key => Get(key == "website" ? "web_site" : key));
            if (item is not null) results.Add(item);
        }
        return results;
    }

    private static bool RegionMatches(string address, BusinessSearchQuery query)
    {
        if (string.IsNullOrWhiteSpace(address)) return true;
        var normalized = Normalize(address);
        var cityFound = ContainsWords(normalized, query.City);
        var districtFound = ContainsWords(normalized, query.District);
        if (!cityFound && TurkeyRegions.Cities.Any(city =>
            Normalize(city) != Normalize(query.City) && ContainsWords(normalized, city))) return false;
        var selectedCity = TurkeyRegions.Cities.FirstOrDefault(city => Normalize(city) == Normalize(query.City)) ?? query.City;
        if (!string.IsNullOrWhiteSpace(query.District) && !districtFound &&
            TurkeyRegions.Districts(selectedCity).Any(district =>
                Normalize(district) != Normalize(query.District) && ContainsWords(normalized, district))) return false;
        return true;
    }

    private static bool MatchesSearchTerms(Business item, BusinessSearchQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Keyword)) return true;
        var keyword = Normalize(query.Keyword);
        if (Normalize(item.Name).Contains(keyword, StringComparison.Ordinal) ||
            Normalize(item.Category).Contains(keyword, StringComparison.Ordinal) ||
            Normalize(item.Address).Contains(keyword, StringComparison.Ordinal)) return true;
        if (string.IsNullOrWhiteSpace(item.Category)) return true;
        var sector = Normalize(query.Sector);
        if (sector.Length == 0) return false;
        var category = Normalize(item.Category);
        if (category.Contains(sector, StringComparison.Ordinal)) return true;
        var aliases = sector switch
        {
            "kuafor" or "berber" => new[] { "hairdresser", "barber", "beauty salon" },
            "market" or "bakkal" => new[] { "supermarket", "grocery", "convenience store" },
            "kafe" => new[] { "cafe", "coffee shop" },
            "restoran" => new[] { "restaurant" },
            _ => Array.Empty<string>()
        };
        return aliases.Any(alias => category.Contains(alias, StringComparison.Ordinal));
    }

    private static bool ContainsWords(string normalizedText, string term)
    {
        var normalizedTerm = Normalize(term);
        return normalizedTerm.Length > 0 && $" {normalizedText} ".Contains($" {normalizedTerm} ", StringComparison.Ordinal);
    }

    private static string Normalize(string value)
    {
        var decomposed = value.Replace('ı', 'i').Normalize(NormalizationForm.FormD).ToLowerInvariant();
        var characters = decomposed.Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray();
        return string.Join(' ', new string(characters).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private Business? Map(Func<string, string?> get)
    {
        var name = get("title");
        if (string.IsNullOrWhiteSpace(name)) return null;
        var address = get("address") ?? "";
        var link = get("link");
        var identity = get("place_id") ?? get("cid") ?? link ?? $"{name}|{address}";
        double? Number(string key) => double.TryParse(get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
        return new Business
        {
            PlaceId = $"gms:{identity}", Name = name, Address = address, Category = get("category") ?? "",
            Phone = get("phone"), Website = get("website"), SourceUrl = link,
            Rating = Number("review_rating"), ReviewCount = int.TryParse(get("review_count"), out var count) ? count : null,
            Latitude = Number("latitude"), Longitude = Number("longitude") ?? Number("longtitude"),
            SourceId = ProviderId, SourceName = DisplayName
        };
    }
}
