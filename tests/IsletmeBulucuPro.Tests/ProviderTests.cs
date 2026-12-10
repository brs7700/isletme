using System.IO;
using System.Net;
using System.Net.Http;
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
        await Assert.ThrowsAsync<HttpRequestException>(() => new OverpassSearchService(client)
            .SearchAsync(new("İSTANBUL", "", "kafe", ""), CancellationToken.None));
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
}
