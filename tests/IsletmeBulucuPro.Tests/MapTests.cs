using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class MapTests
{
    [Fact]
    public void Map_includes_only_located_results_and_escapes_markup()
    {
        var items = new[]
        {
            new Business { Name = "</script><b>X", Latitude = 41.0, Longitude = 29.0, Website = "javascript:alert(1)" },
            new Business { Name = "Konumsuz" },
            new Business { Name = "Geçersiz", Latitude = 120, Longitude = 10 }
        };
        Assert.Equal(1, ResultsMapBuilder.CountMappable(items));
        var html = ResultsMapBuilder.BuildHtml(items);
        Assert.DoesNotContain("</script><b>X", html);
        Assert.DoesNotContain("javascript:alert", html);
        Assert.DoesNotContain("Konumsuz", html);
        Assert.Contains("1 işletme haritada", html);
        Assert.Contains("tile.openstreetmap.org", html);
        var fallback = ResultsMapBuilder.BuildHtml(items, osmTiles: false);
        Assert.Contains("cartocdn.com", fallback);
        Assert.DoesNotContain("tile.openstreetmap.org", fallback);
    }
}
