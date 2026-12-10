using Xunit;
using System.IO;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.Tests;

public class SearchBehaviorTests
{
    [Fact]
    public async Task Pages_have_distinct_place_ids_and_last_page_has_no_token()
    {
        var service = new DemoBusinessSearchService();
        var query = new BusinessSearchQuery("İstanbul", "Kadıköy", "kafe", "kahve");
        var first = await service.SearchAsync(query, CancellationToken.None);
        var second = await service.SearchAsync(query with { PageToken = first.NextPageToken }, CancellationToken.None);
        Assert.Equal("2", first.NextPageToken);
        Assert.Null(second.NextPageToken);
        Assert.Equal(4, first.Businesses.Concat(second.Businesses).Select(x => x.PlaceId).Distinct().Count());
    }

    [Fact]
    public async Task Website_filter_returns_only_missing_websites()
    {
        var page = await new DemoBusinessSearchService().SearchAsync(
            new("İstanbul", "", "kafe", "", true), CancellationToken.None);
        Assert.Single(page.Businesses);
        Assert.Null(page.Businesses[0].Website);
    }

    [Fact]
    public async Task Cancelled_search_throws()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new DemoBusinessSearchService().SearchAsync(new("İstanbul", "", "kafe", ""), cancellation.Token));
    }

    [Fact]
    public void Daily_limit_rejects_thirty_first_request()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var quota = new RequestQuota(path);
            for (var i = 0; i < 30; i++) quota.Reserve();
            Assert.Throws<InvalidOperationException>(() => quota.Reserve());
        }
        finally { File.Delete(path); }
    }
}
