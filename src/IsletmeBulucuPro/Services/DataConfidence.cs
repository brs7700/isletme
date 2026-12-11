using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// 0-100 reliability of a found record. It measures how complete and corroborated the data is;
// it cannot prove the business still exists, so callers should still verify by phone or on the map.
public static class DataConfidence
{
    public static int Score(Business b)
    {
        var score = 0;
        if (!string.IsNullOrWhiteSpace(b.Phone)) score += 25;
        if (!string.IsNullOrWhiteSpace(b.Address)) score += 15;
        if (!string.IsNullOrWhiteSpace(b.Website)) score += 10;
        if (b.Latitude is not null && b.Longitude is not null) score += 10;
        if (b.Rating is not null) score += 5;
        if (b.ReviewCount is >= 10) score += 10; else if (b.ReviewCount is >= 1) score += 5;
        if (!string.IsNullOrWhiteSpace(b.SourceUrl)) score += 5;
        if (b.SourceCount >= 2) score += 20;
        return Math.Min(100, score);
    }

    public static string Label(int score) => score >= 70 ? "Yüksek" : score >= 45 ? "Orta" : "Düşük";
}
