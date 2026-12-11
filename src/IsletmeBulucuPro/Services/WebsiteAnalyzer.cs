using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using AngleSharp.Html.Parser;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed class PublicUrlGuard(Func<string, CancellationToken, Task<IPAddress[]>>? resolver = null)
{
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolver = resolver ?? Dns.GetHostAddressesAsync;
    public async Task<IPAddress[]> ResolveAsync(Uri uri, CancellationToken token)
    {
        if (uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns)
            throw new InvalidOperationException("Yalnızca genel HTTP(S) alan adları analiz edilebilir.");
        var addresses = await _resolver(uri.Host, token);
        if (addresses.Length == 0 || addresses.Any(address => !IsPublic(address)))
            throw new InvalidOperationException("Yerel veya özel ağ adresine erişim engellendi.");
        return addresses;
    }

    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !address.IsIPv6LinkLocal && !address.IsIPv6SiteLocal && !address.IsIPv6Multicast && !address.IsIPv6UniqueLocal;
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] is not (0 or 10 or 127 or >= 224) &&
               !(bytes[0] == 169 && bytes[1] == 254) &&
               !(bytes[0] == 172 && bytes[1] is >= 16 and <= 31) &&
               !(bytes[0] == 192 && bytes[1] == 168) &&
               !(bytes[0] == 100 && bytes[1] is >= 64 and <= 127) &&
               !(bytes[0] == 198 && bytes[1] is 18 or 19);
    }
}

public sealed class WebsiteAnalyzer(HttpClient client, PublicUrlGuard guard)
{
    private static readonly SemaphoreSlim Gate = new(2, 2);
    private static readonly Dictionary<string, DateTimeOffset> LastRequest = [];
    private static readonly object Sync = new();

    public async Task<WebsiteAudit> AnalyzeAsync(int customerId, string website, CancellationToken token = default)
    {
        if (!Uri.TryCreate(website, UriKind.Absolute, out var uri)) throw new ArgumentException("Geçerli bir web adresi girin.");
        await guard.ResolveAsync(uri, token);
        await Gate.WaitAsync(token);
        try
        {
            TimeSpan delay;
            lock (Sync)
            {
                delay = LastRequest.TryGetValue(uri.Host, out var last) ? last.AddSeconds(5) - DateTimeOffset.UtcNow : TimeSpan.Zero;
                var now = DateTimeOffset.UtcNow;
                foreach (var stale in LastRequest.Where(x => x.Value < now.AddMinutes(-10)).Select(x => x.Key).ToArray())
                    LastRequest.Remove(stale);
                LastRequest[uri.Host] = now + (delay > TimeSpan.Zero ? delay : TimeSpan.Zero);
            }
            if (delay > TimeSpan.Zero) await Task.Delay(delay, token);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is >= 300 and < 400)
                throw new InvalidOperationException("Yönlendirme güvenlik nedeniyle otomatik izlenmedi.");
            var audit = new WebsiteAudit { CustomerId = customerId, HttpStatus = (int)response.StatusCode, Https = uri.Scheme == "https" };
            if (!response.IsSuccessStatusCode) { audit.Summary = $"HTTP {(int)response.StatusCode}"; return audit; }
            if (response.Content.Headers.ContentLength is > 2_000_000) throw new InvalidOperationException("Sayfa boyutu sınırı aşıldı.");
            var html = await response.Content.ReadAsStringAsync(token);
            if (html.Length > 2_000_000) throw new InvalidOperationException("Sayfa boyutu sınırı aşıldı.");
            var document = new HtmlParser().ParseDocument(html);
            audit.HasTitle = !string.IsNullOrWhiteSpace(document.Title);
            audit.HasDescription = !string.IsNullOrWhiteSpace(document.QuerySelector("meta[name='description']")?.GetAttribute("content"));
            audit.HasH1 = document.QuerySelector("h1") is not null;
            audit.HasViewport = !string.IsNullOrWhiteSpace(document.QuerySelector("meta[name='viewport']")?.GetAttribute("content"));
            audit.Score = (audit.Https ? 20 : 0) + (audit.HasTitle ? 20 : 0) + (audit.HasDescription ? 20 : 0) +
                          (audit.HasH1 ? 20 : 0) + (audit.HasViewport ? 20 : 0);
            audit.Summary = $"Temel teknik puan {audit.Score}/100";
            return audit;
        }
        finally { Gate.Release(); }
    }

    public async Task<ExtractedContacts> FindContactsAsync(string website, CancellationToken token = default)
    {
        if (!Uri.TryCreate(website, UriKind.Absolute, out var uri)) throw new ArgumentException("Geçerli bir web adresi girin.");
        await guard.ResolveAsync(uri, token);
        await Gate.WaitAsync(token);
        try
        {
            TimeSpan delay;
            lock (Sync)
            {
                delay = LastRequest.TryGetValue(uri.Host, out var last) ? last.AddSeconds(5) - DateTimeOffset.UtcNow : TimeSpan.Zero;
                LastRequest[uri.Host] = DateTimeOffset.UtcNow + (delay > TimeSpan.Zero ? delay : TimeSpan.Zero);
            }
            if (delay > TimeSpan.Zero) await Task.Delay(delay, token);
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"HTTP {(int)response.StatusCode}");
            if (response.Content.Headers.ContentLength is > 2_000_000) throw new InvalidOperationException("Sayfa boyutu sınırı aşıldı.");
            var html = await response.Content.ReadAsStringAsync(token);
            if (html.Length > 2_000_000) throw new InvalidOperationException("Sayfa boyutu sınırı aşıldı.");
            return ContactExtractor.Extract(html);
        }
        finally { Gate.Release(); }
    }

    public static HttpClient CreateProtectedClient(PublicUrlGuard guard)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        handler.ConnectCallback = async (context, token) =>
        {
            var uri = new Uri($"https://{context.DnsEndPoint.Host}");
            var addresses = await guard.ResolveAsync(uri, token);
            var socket = new Socket(addresses[0].AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(addresses[0], context.DnsEndPoint.Port, token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch { socket.Dispose(); throw; }
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
    }
}
