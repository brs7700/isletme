using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class ProviderTests
{
    [Fact]
    public async Task Overpass_maps_source_and_coordinates_without_real_network()
    {
        const string json = """{"elements":[{"type":"node","id":123,"lat":41.1,"lon":29.2,"tags":{"name":"Kafe Test","phone":"0212 123","website":"https://example.org"}}]}""";
        var client = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(json) }));
        var page = await new OverpassSearchService(client).SearchAsync(new("İSTANBUL", "", "kafe", "Test"), CancellationToken.None);
        Assert.Single(page.Businesses);
        Assert.Equal("openstreetmap", page.Businesses[0].SourceId);
        Assert.Equal(41.1, page.Businesses[0].Latitude);
        Assert.Equal("osm:node:123", page.Businesses[0].PlaceId);
    }

    [Fact]
    public async Task Overpass_raises_http_errors()
    {
        var client = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)));
        await Assert.ThrowsAsync<HttpRequestException>(() => new OverpassSearchService(client,
            [new Uri("https://overpass.example/api/")], retryDelay: TimeSpan.Zero, rateInterval: TimeSpan.Zero)
            .SearchAsync(new("İSTANBUL", "", "kafe", ""), CancellationToken.None));
    }

    [Fact]
    public async Task Overpass_retries_on_another_server()
    {
        var hosts = new List<string>();
        var client = new HttpClient(new FakeHandler(request =>
        {
            hosts.Add(request.RequestUri!.Host);
            return hosts.Count < 3 ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) :
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"elements\":[]}") };
        }));
        var provider = new OverpassSearchService(client,
            [new Uri("https://first.example/api/"), new Uri("https://second.example/api/")],
            retryDelay: TimeSpan.Zero, rateInterval: TimeSpan.Zero);
        var page = await provider.SearchAsync(new("İSTANBUL", "", "kadın kuaförü", ""), CancellationToken.None);
        Assert.Empty(page.Businesses);
        Assert.Equal(["first.example", "first.example", "second.example"], hosts);
    }

    [Theory]
    [InlineData("text/html", "<html>Temporary error</html>")]
    [InlineData("application/xml", "<error>Temporary error</error>")]
    public async Task Overpass_retries_when_success_status_contains_non_json(string contentType, string body)
    {
        var hosts = new List<string>();
        var client = new HttpClient(new FakeHandler(request =>
        {
            hosts.Add(request.RequestUri!.Host);
            return hosts.Count < 3
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, contentType) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"elements\":[]}", Encoding.UTF8, "application/json") };
        }));
        var provider = new OverpassSearchService(client,
            [new Uri("https://first.example/api/"), new Uri("https://second.example/api/")],
            retryDelay: TimeSpan.Zero, rateInterval: TimeSpan.Zero);
        var page = await provider.SearchAsync(new("İSTANBUL", "TUZLA", "kuaför", ""), CancellationToken.None);
        Assert.Empty(page.Businesses);
        Assert.Equal(["first.example", "first.example", "second.example"], hosts);
        Assert.Equal("OpenStreetMap", provider.ToString());
    }

    [Fact]
    public async Task Overpass_reports_non_json_after_all_servers_fail()
    {
        var client = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("<html>Unavailable</html>", Encoding.UTF8, "text/html") }));
        var provider = new OverpassSearchService(client, [new Uri("https://first.example/api/")],
            retryDelay: TimeSpan.Zero, rateInterval: TimeSpan.Zero);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => provider.SearchAsync(
            new("İSTANBUL", "TUZLA", "kuaför", ""), CancellationToken.None));
        Assert.Contains("JSON yerine text/html", error.Message);
    }

    [Fact]
    public async Task Overpass_timeout_differs_from_user_cancellation()
    {
        var client = new HttpClient(new SlowHandler());
        var provider = new OverpassSearchService(client, [new Uri("https://overpass.example/api/")],
            requestTimeout: TimeSpan.FromMilliseconds(20), retryDelay: TimeSpan.Zero, rateInterval: TimeSpan.Zero);
        await Assert.ThrowsAsync<TimeoutException>(() => provider.SearchAsync(new("İSTANBUL", "", "kafe", ""), CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.SearchAsync(new("İSTANBUL", "", "kafe", ""), cancellation.Token));
    }

    [Fact]
    public void Merge_fills_missing_website_from_second_source()
    {
        var first = new Business { PlaceId = "a", Name = "Kafe", Phone = "0212 123 45 67", SourceId = "one", SourceName = "Bir" };
        var second = new Business { PlaceId = "b", Name = "Kafe", Phone = "+90 212 123 45 67", Website = "https://example.org", SourceId = "two", SourceName = "İki" };
        Assert.True(BusinessMerger.SameBusiness(first, second));
        var merged = BusinessMerger.Merge(first, second);
        Assert.Equal("https://example.org", merged.Website);
        Assert.Contains("İki", merged.SourceName);
    }

    [Fact]
    public void Cross_source_identity_matches_same_phone()
    {
        var first = new Business { Name = "Cafe", Phone = "+90 212 123 45 67", SourceId = "openstreetmap" };
        var second = new Business { Name = "Kafe", Phone = "0212 123 45 67", SourceId = "other" };
        Assert.Equal(BusinessIdentity.Key(first), BusinessIdentity.Key(second));
    }

    [Fact]
    public void Google_export_is_disabled()
    {
        var google = new GooglePlacesSearchService(new HttpClient(), () => null,
            new RequestQuota(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")));
        Assert.False(SourceExportPolicy.CanExport(google));
        Assert.True(SourceExportPolicy.CanExport(new OverpassSearchService(new HttpClient())));
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(response(request));
    }
    private sealed class SlowHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
