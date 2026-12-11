using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed class OverpassSearchService(HttpClient client, IReadOnlyList<Uri>? endpoints = null,
    TimeSpan? requestTimeout = null, TimeSpan? retryDelay = null, TimeSpan? rateInterval = null) : IBusinessSearchService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    private readonly IReadOnlyList<Uri> _endpoints = endpoints ??
    [
        new Uri("https://overpass-api.de/api/"),
        new Uri("https://overpass.kumi.systems/api/"),
        new Uri("https://overpass.private.coffee/api/"),
        new Uri("https://overpass.osm.ch/api/"),
        new Uri("https://overpass.nchc.org.tw/api/")
    ];
    private readonly TimeSpan _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(45);
    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(1);
    private readonly TimeSpan _rateInterval = rateInterval ?? TimeSpan.FromSeconds(3);
    public string ProviderId => "openstreetmap";
    public string DisplayName => "OpenStreetMap";
    public override string ToString() => DisplayName;
    public string Attribution => "© OpenStreetMap katkıda bulunanlar · ODbL";
    public bool CanExport => true;

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken)
    {
        foreach (var endpoint in _endpoints)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, "status"));
                using var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode) return true;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        }
        return false;
    }

    public async Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.City)) throw new ArgumentException("İl seçin.");
        if (!string.IsNullOrEmpty(query.PageToken)) return new BusinessSearchPage([], null);
        var city = Escape(TurkishTitle(query.City));
        var district = Escape(TurkishTitle(query.District));
        var area = string.IsNullOrWhiteSpace(district)
            ? $"area[\"name\"=\"{city}\"][\"admin_level\"=\"4\"]->.searchArea;"
            : $"area[\"name\"=\"{district}\"][\"admin_level\"=\"6\"]->.searchArea;";
        var tag = SectorTag(query.Sector);
        var filter = tag is not null ? $"[\"{tag.Value.Key}\"=\"{tag.Value.Value}\"]" :
            string.IsNullOrWhiteSpace(query.Sector) ? "[\"name\"]" :
            $"[\"name\"~\"{Escape(Regex.Escape(query.Sector.Trim()))}\",i]";
        var overpassQuery = $"[out:json][timeout:25];{area}(nwr(area.searchArea){filter};);out center 100;";
        await Gate.WaitAsync(cancellationToken);
        try
        {
            using var payload = await SendWithFallbackAsync(overpassQuery, cancellationToken);
            var list = new List<Business>();
            if (payload?.RootElement.TryGetProperty("elements", out var elements) == true)
            {
                foreach (var element in elements.EnumerateArray())
                {
                    if (!element.TryGetProperty("tags", out var tags)) continue;
                    var name = Get(tags, "name");
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var term = query.Keyword.Trim();
                    if (term.Length > 0 && !name.Contains(term, StringComparison.CurrentCultureIgnoreCase)) continue;
                    var website = Get(tags, "website") ?? Get(tags, "contact:website");
                    if (query.WithoutWebsite && !string.IsNullOrWhiteSpace(website)) continue;
                    var latitude = Number(element, "lat") ?? (element.TryGetProperty("center", out var center) ? Number(center, "lat") : null);
                    var longitude = Number(element, "lon") ?? (element.TryGetProperty("center", out var center2) ? Number(center2, "lon") : null);
                    list.Add(new Business
                    {
                        PlaceId = $"osm:{GetElement(element, "type")}:{GetElement(element, "id")}",
                        Name = name, Category = query.Sector, Address = Address(tags, query),
                        Phone = Get(tags, "phone") ?? Get(tags, "contact:phone"), Website = website,
                        SourceUrl = $"https://www.openstreetmap.org/{GetElement(element, "type")}/{GetElement(element, "id")}",
                        Latitude = latitude, Longitude = longitude, SourceId = ProviderId, SourceName = DisplayName
                    });
                }
            }
            return new BusinessSearchPage(list, null);
        }
        finally { Gate.Release(); }
    }

    private async Task<JsonDocument> SendWithFallbackAsync(string query, CancellationToken cancellationToken)
    {
        using var totalTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        totalTimeout.CancelAfter(TimeSpan.FromSeconds(90));
        Exception? lastError = null;
        foreach (var endpoint in _endpoints)
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (totalTimeout.IsCancellationRequested) throw new TimeoutException("Overpass toplam zaman sınırı aşıldı.");
                var delay = _lastRequest.Add(_rateInterval) - DateTimeOffset.UtcNow;
                if (delay > TimeSpan.Zero)
                {
                    try { await Task.Delay(delay, totalTimeout.Token); }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    { throw new TimeoutException("Overpass toplam zaman sınırı aşıldı."); }
                }
                _lastRequest = DateTimeOffset.UtcNow;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(totalTimeout.Token);
                timeout.CancelAfter(_requestTimeout);
                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "interpreter"))
                {
                    Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["data"] = query })
                };
                try
                {
                    using var response = await client.SendAsync(request, timeout.Token);
                    if (response.IsSuccessStatusCode)
                    {
                        var body = await response.Content.ReadAsStringAsync(timeout.Token);
                        var mediaType = response.Content.Headers.ContentType?.MediaType;
                        if (!body.TrimStart().StartsWith('{') ||
                            (mediaType is not null && mediaType != "application/json" && mediaType != "text/plain"))
                        {
                            lastError = new HttpRequestException($"Overpass {endpoint.Host} JSON yerine {mediaType ?? "bilinmeyen türde"} yanıt döndürdü.");
                        }
                        else
                        {
                            try { return JsonDocument.Parse(body); }
                            catch (JsonException)
                            { lastError = new HttpRequestException($"Overpass {endpoint.Host} geçersiz JSON yanıtı döndürdü."); }
                        }
                        continue;
                    }
                    var status = (int)response.StatusCode;
                    if (status is not (403 or 408 or 429 or >= 500))
                        throw new HttpRequestException($"Overpass yanıtı: {status}.");
                    lastError = new HttpRequestException($"Overpass geçici yanıtı: {status}.");
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    if (totalTimeout.IsCancellationRequested) throw new TimeoutException("Overpass toplam zaman sınırı aşıldı.");
                    lastError = new TimeoutException("Overpass isteği zaman aşımına uğradı.");
                }
                catch (HttpRequestException error)
                {
                    lastError = error;
                    if (error.Message.StartsWith("Overpass yanıtı:", StringComparison.Ordinal)) throw;
                }
                if (attempt == 0)
                {
                    try { await Task.Delay(_retryDelay, totalTimeout.Token); }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    { throw new TimeoutException("Overpass toplam zaman sınırı aşıldı."); }
                }
            }
        }
        throw lastError ?? new HttpRequestException("Overpass sunucularına erişilemiyor.");
    }

    private static string TurkishTitle(string value)
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        return culture.TextInfo.ToTitleCase(value.Trim().ToLower(culture));
    }
    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    private static (string Key, string Value)? SectorTag(string sector) => sector.Trim().ToLowerInvariant() switch
    {
        "restoran" => ("amenity", "restaurant"), "kafe" => ("amenity", "cafe"),
        "kadın kuaförü" or "erkek kuaförü" or "berber" => ("shop", "hairdresser"),
        "güzellik salonu" or "güzellik merkezi" => ("shop", "beauty"),
        "düğün salonu" => ("amenity", "events_venue"),
        "oto yıkama" => ("amenity", "car_wash"),
        "mobilyacı" => ("shop", "furniture"),
        "spor salonu" => ("leisure", "fitness_centre"),
        "butik" => ("shop", "clothes"),
        "otel" => ("tourism", "hotel"), "eczane" => ("amenity", "pharmacy"),
        "kuaför" => ("shop", "hairdresser"), "diş kliniği" => ("amenity", "dentist"),
        "veteriner" => ("amenity", "veterinary"), "çiçekçi" => ("shop", "florist"),
        "oto servis" => ("shop", "car_repair"), "emlakçı" => ("office", "estate_agent"),
        _ => null
    };
    private static string? Get(JsonElement element, string key) => element.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    private static string GetElement(JsonElement element, string key) => element.TryGetProperty(key, out var property) ? property.ToString() : "";
    private static double? Number(JsonElement element, string key) => element.TryGetProperty(key, out var property) && property.TryGetDouble(out var number) ? number : null;
    private static string Address(JsonElement tags, BusinessSearchQuery query)
    {
        var parts = new[] { Get(tags, "addr:street"), Get(tags, "addr:housenumber"), Get(tags, "addr:suburb"), query.District, query.City };
        return string.Join(", ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));
    }
}
