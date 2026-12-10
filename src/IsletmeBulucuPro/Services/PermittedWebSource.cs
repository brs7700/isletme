using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// A source must be reviewed and configured before it can appear in the provider picker.
public sealed record WebSourcePolicy(string Id, string Name, Uri SearchEndpoint, string Attribution, bool CanExport);

public sealed class PermittedWebSource(HttpClient client, WebSourcePolicy policy) : IBusinessSearchService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    public string ProviderId => policy.Id;
    public string DisplayName => policy.Name;
    public string Attribution => policy.Attribution;
    public bool CanExport => policy.CanExport;

    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ValidateDestinationAsync(policy.SearchEndpoint, cancellationToken);
            using var response = await client.GetAsync(new Uri(policy.SearchEndpoint, "/robots.txt"), cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }

    public async Task<BusinessSearchPage> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(query.PageToken)) return new BusinessSearchPage([], null);
        await ValidateDestinationAsync(policy.SearchEndpoint, cancellationToken);
        using var robotsResponse = await client.GetAsync(new Uri(policy.SearchEndpoint, "/robots.txt"), cancellationToken);
        if (!robotsResponse.IsSuccessStatusCode) throw new InvalidOperationException("Kaynağın robots.txt kuralları doğrulanamadı.");
        var robots = await robotsResponse.Content.ReadAsStringAsync(cancellationToken);
        if (Regex.IsMatch(robots, @"(?im)^Disallow:\s*/\s*$")) throw new InvalidOperationException("Kaynak otomatik erişime izin vermiyor.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var delay = _lastRequest.AddSeconds(5) - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellationToken);
            _lastRequest = DateTimeOffset.UtcNow;
            using var response = await client.GetAsync(policy.SearchEndpoint, cancellationToken);
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var matches = Regex.Matches(html, @"<script[^>]*type=['""']application/ld\+json['""'][^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
            var businesses = new List<Business>();
            foreach (Match match in matches)
            {
                try
                {
                    using var document = JsonDocument.Parse(match.Groups[1].Value);
                    if (document.RootElement.ValueKind != JsonValueKind.Object) continue;
                    var root = document.RootElement;
                    if (!root.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String) continue;
                    var title = name.GetString() ?? "";
                    if (!title.Contains(query.Keyword, StringComparison.CurrentCultureIgnoreCase)) continue;
                    businesses.Add(new Business
                    {
                        PlaceId = $"{ProviderId}:{businesses.Count}", Name = title, SourceId = ProviderId, SourceName = DisplayName,
                        Website = root.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String ? url.GetString() : null,
                        Phone = root.TryGetProperty("telephone", out var phone) && phone.ValueKind == JsonValueKind.String ? phone.GetString() : null
                    });
                }
                catch (JsonException) { }
            }
            return new BusinessSearchPage(businesses.Where(x => !query.WithoutWebsite || string.IsNullOrWhiteSpace(x.Website)).ToArray(), null);
        }
        finally { _gate.Release(); }
    }

    private static async Task ValidateDestinationAsync(Uri endpoint, CancellationToken cancellationToken)
    {
        if (endpoint.Scheme != Uri.UriSchemeHttps || !endpoint.IsDefaultPort || endpoint.HostNameType != UriHostNameType.Dns)
            throw new InvalidOperationException("Yalnızca onaylı HTTPS kaynakları kullanılabilir.");
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, cancellationToken);
        if (addresses.Length == 0 || addresses.Any(x => !x.IsIPv6LinkLocal && (IPAddress.IsLoopback(x) || IsPrivate(x))))
            throw new InvalidOperationException("Özel ağ adresine erişim engellendi.");
    }
    private static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal;
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 || bytes[0] == 127 || bytes[0] == 0 || bytes[0] == 169 && bytes[1] == 254 ||
               bytes[0] == 172 && bytes[1] is >= 16 and <= 31 || bytes[0] == 192 && bytes[1] == 168;
    }
}
