using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed class OverpassSearchService(HttpClient client) : IBusinessSearchService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    public string ProviderId => "openstreetmap";
    public string DisplayName => "OpenStreetMap";
    public string Attribution => "© OpenStreetMap katkıda bulunanlar · ODbL";
    public bool CanExport => true;

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://overpass-api.de/api/status");
            using var response = await client.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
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
        var filter = tag is null ? "[\"name\"]" : $"[\"{tag.Value.Key}\"=\"{tag.Value.Value}\"]";
        var overpassQuery = $"[out:json][timeout:25];{area}(nwr(area.searchArea){filter};);out center 100;";
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var delay = _lastRequest.AddSeconds(3) - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellationToken);
            _lastRequest = DateTimeOffset.UtcNow;
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://overpass-api.de/api/interpreter")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["data"] = overpassQuery })
            };
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Overpass yanıtı: {(int)response.StatusCode}.");
            using var payload = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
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
                        Latitude = latitude, Longitude = longitude, SourceId = ProviderId, SourceName = DisplayName
                    });
                }
            }
            return new BusinessSearchPage(list, null);
        }
        finally { Gate.Release(); }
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
