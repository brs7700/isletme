using System.IO;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class GoogleMapsScraperImportTests
{
    [Fact]
    public async Task Depth_and_region_filters_keep_relevant_results_with_missing_or_variant_addresses()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try
        {
            await File.WriteAllTextAsync(path, "place_id,title,category,address,website\n" +
                "1,Salon Yasemin,Hairdresser,\"Tuzla / Istanbul\",\n" +
                "2,Salon Eksik,Hairdresser,,\n" +
                "3,Salon Sokak,Hairdresser,İstasyon Caddesi,\n" +
                "4,Salon Pendik,Hairdresser,\"Pendik, İstanbul\",\n" +
                "5,Salon Gebze,Hairdresser,\"Gebze, Kocaeli\",\n" +
                "6,Restoran Ada,Restaurant,\"Tuzla, İstanbul\",\n" +
                "1,Salon Yasemin,Hairdresser,\"Tuzla / Istanbul\",\n");
            var provider = new GoogleMapsScraperImportService { ResultsPath = path };
            Assert.Equal(10, provider.SearchDepth);
            provider.SearchDepth = 20;
            Assert.Equal(10, provider.SearchDepth);
            provider.SearchDepth = 0;
            Assert.Equal(1, provider.SearchDepth);
            var page = await provider.SearchAsync(new("İSTANBUL", "TUZLA", "kuaför", "kuaför"), CancellationToken.None);
            Assert.Equal(3, page.Businesses.Count);
            Assert.Equal(7, provider.RawResultCount);
            Assert.Equal(4, provider.SourceRejectedCount);
            Assert.Contains(page.Businesses, item => item.Name == "Salon Eksik");
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(".csv", "place_id,title,category,address,website,phone,review_count,review_rating,link\np1,Kuaför Ada,Hairdresser,\"Tuzla, İstanbul\",https://example.org,0216 123,12,4.5,https://maps.google.com/?cid=1\np1,Kuaför Ada,Hairdresser,\"Tuzla, İstanbul\",https://example.org,0216 123,12,4.5,https://maps.google.com/?cid=1\n")]
    [InlineData(".jsonl", "{\"place_id\":\"p1\",\"title\":\"Kuaför Ada\",\"category\":\"Hairdresser\",\"address\":\"Tuzla, İstanbul\",\"web_site\":\"https://example.org\",\"phone\":\"0216 123\",\"review_count\":12,\"review_rating\":4.5,\"link\":\"https://maps.google.com/?cid=1\"}\n")]
    public async Task Maps_external_output_without_export_or_live_request(string extension, string content)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + extension);
        try
        {
            await File.WriteAllTextAsync(path, content);
            var provider = new GoogleMapsScraperImportService { ResultsPath = path };
            var result = await provider.SearchAsync(new("İstanbul", "Tuzla", "kuaför", "Ada"), CancellationToken.None);
            var item = Assert.Single(result.Businesses);
            Assert.Equal("Kuaför Ada", item.Name);
            Assert.Equal("https://example.org", item.Website);
            Assert.Equal("0216 123", item.Phone);
            Assert.Equal(12, item.ReviewCount);
            Assert.Equal(4.5, item.Rating);
            Assert.Equal("https://maps.google.com/?cid=1", item.SourceUrl);
            Assert.Contains("kuaför Tuzla İstanbul Türkiye", provider.SuggestedQuery);
            Assert.False(provider.CanExport);
            Assert.False(await provider.TestConnectionAsync(CancellationToken.None));
        }
        finally { File.Delete(path); }
    }
}
