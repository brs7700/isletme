using Xunit;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.Tests;
public class DemoSearchTests
{
    [Fact]
    public async Task Search_marks_sample_results_as_demo()
    {
        var service = new DemoBusinessSearchService();
        var results = await service.SearchAsync(new("Ankara", "Çankaya", "kuaför", ""), CancellationToken.None);
        Assert.Equal(2, results.Businesses.Count);
        Assert.True(results.Businesses[0].IsDemo);
        Assert.Contains("kuaför", results.Businesses[0].Name);
    }
}
