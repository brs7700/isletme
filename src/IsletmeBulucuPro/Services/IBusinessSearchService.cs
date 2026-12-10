using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record BusinessSearchQuery(string City, string District, string Sector, string Keyword, bool WithoutWebsite = false, string? PageToken = null);
public sealed record BusinessSearchPage(IReadOnlyList<Business> Businesses, string? NextPageToken);
public interface IBusinessSearchService
{
    string ProviderId { get; }
    string DisplayName { get; }
    string Attribution { get; }
    bool CanExport { get; }
    Task<bool> TestConnectionAsync(CancellationToken cancellationToken);
    Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken);
}

public sealed class DemoBusinessSearchService : IBusinessSearchService
{
    public string ProviderId => "demo";
    public string DisplayName => "Örnek veri";
    public string Attribution => "Örnek veri";
    public bool CanExport => false;
    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    public Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = query.PageToken == "2" ? 2 : 0;
        IReadOnlyList<Business> results = Enumerable.Range(start, 2).Select(i => new Business
        {
            PlaceId = $"DEMO-{i}", Name = $"Örnek {query.Sector} {i + 1}", Category = query.Sector,
            Address = $"{query.District}, {query.City}", Phone = i % 2 == 0 ? "+90 212 000 00 00" : null,
            Website = i % 2 == 0 ? "https://example.com" : null, Rating = 4.2, ReviewCount = 12, IsDemo = true, SourceId = ProviderId, SourceName = DisplayName
        }).Where(x => !query.WithoutWebsite || x.Website is null).ToArray();
        return Task.FromResult(new BusinessSearchPage(results, start == 0 ? "2" : null));
    }
}

// Activation requires an explicit product/legal review of current Google Maps Platform terms.
public sealed class GooglePlacesSearchService(HttpClient client, Func<string?> getKey, RequestQuota quota) : IBusinessSearchService
{
    public string ProviderId => "google-places";
    public string DisplayName => "Google Places (devre dışı)";
    public string Attribution => "Google Maps";
    public bool CanExport => false;
    public Task<bool> TestConnectionAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    public async Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        var key = getKey();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("API anahtarı ayarlanmamış.");
        var phrase = string.Join(' ', new[] { query.Keyword, query.Sector, query.District, query.City }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (phrase.Length == 0) throw new InvalidOperationException("Arama ifadesi girin.");
        quota.Reserve();
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchText");
        request.Headers.Add("X-Goog-Api-Key", key);
        request.Headers.Add("X-Goog-FieldMask", "places.id,places.displayName,places.formattedAddress,places.nationalPhoneNumber,places.websiteUri,places.rating,places.userRatingCount,nextPageToken");
        request.Content = JsonContent.Create(new { textQuery = phrase, languageCode = "tr", regionCode = "TR", pageSize = 20, pageToken = query.PageToken });
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Places isteği başarısız ({(int)response.StatusCode}).");
        var payload = await response.Content.ReadFromJsonAsync<PlacesResponse>(cancellationToken: cancellationToken);
        var items = (payload?.Places ?? []).Select(place => new Business
        {
            PlaceId = place.Id ?? "", Name = place.DisplayName?.Text ?? "", Address = place.FormattedAddress ?? "",
            Phone = place.NationalPhoneNumber, Website = place.WebsiteUri, Rating = place.Rating,
            ReviewCount = place.UserRatingCount, SourceId = ProviderId, SourceName = DisplayName
        }).Where(x => x.PlaceId.Length > 0 && (!query.WithoutWebsite || string.IsNullOrWhiteSpace(x.Website))).ToArray();
        return new BusinessSearchPage(items, payload?.NextPageToken);
    }
    private sealed class PlacesResponse
    {
        public Place[]? Places { get; set; }
        public string? NextPageToken { get; set; }
    }
    private sealed class Place
    {
        public string? Id { get; set; }
        public Display? DisplayName { get; set; }
        public string? FormattedAddress { get; set; }
        public string? NationalPhoneNumber { get; set; }
        public string? WebsiteUri { get; set; }
        public double? Rating { get; set; }
        public int? UserRatingCount { get; set; }
    }
    private sealed class Display { public string? Text { get; set; } }
}
