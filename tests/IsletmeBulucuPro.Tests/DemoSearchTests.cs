using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.Tests;
public class DemoSearchTests
{
    [Fact]
    public async Task Search_marks_sample_results_as_demo()
    {
        var service = new DemoBusinessSearchService();
        var results = await service.SearchAsync(new("kuaför", "Ankara"), CancellationToken.None);
        Assert.Single(results);
        Assert.True(results[0].IsDemo);
        Assert.Contains("kuaför", results[0].Name);
    }
}
