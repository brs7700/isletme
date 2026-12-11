using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class ConfidenceTests
{
    [Fact]
    public void Complete_and_corroborated_records_score_higher()
    {
        var bare = new Business { Name = "A", Address = "x" };
        var full = new Business { Name = "A", Address = "x", Phone = "0212", Website = "https://a.com", Latitude = 1, Longitude = 1, Rating = 4, ReviewCount = 30, SourceUrl = "https://g" };
        Assert.True(DataConfidence.Score(full) > DataConfidence.Score(bare));
        Assert.Equal("Düşük", DataConfidence.Label(DataConfidence.Score(bare)));
        Assert.Equal("Yüksek", DataConfidence.Label(DataConfidence.Score(full) + 20));
        Assert.Equal(100, new Business { Phone = "1", Address = "x", Website = "w", Latitude = 1, Longitude = 1, Rating = 5, ReviewCount = 99, SourceUrl = "u", SourceCount = 2 }.Confidence);
    }

    [Fact]
    public void Merging_two_different_sources_counts_both()
    {
        var osm = new Business { PlaceId = "1", Name = "Ada", Phone = "0212 111 22 33", SourceId = "osm", SourceName = "OSM" };
        var google = new Business { PlaceId = "g", Name = "Ada", Phone = "0212 111 22 33", SourceId = "gms", SourceName = "Google" };
        var merged = BusinessMerger.Merge(osm, google);
        Assert.Equal(2, merged.SourceCount);
        Assert.True(merged.Confidence > osm.Confidence);
    }
}
