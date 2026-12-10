using System.IO;
using System.Net.Http;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class RegionTests
{
    [Fact]
    public void All_provinces_have_districts()
    {
        Assert.Equal(81, TurkeyRegions.Cities.Count);
        Assert.All(TurkeyRegions.Cities, city => Assert.NotEmpty(TurkeyRegions.Districts(city)));
        Assert.Contains("KADIKÖY", TurkeyRegions.Districts("İSTANBUL"));
    }

    [Fact]
    public void Providers_have_distinct_ids()
    {
        Assert.Equal("demo", new DemoBusinessSearchService().ProviderId);
        var quota = new RequestQuota(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        var google = new GooglePlacesSearchService(new HttpClient(), () => null, quota);
        Assert.Equal("google-places", google.ProviderId);
    }
}
