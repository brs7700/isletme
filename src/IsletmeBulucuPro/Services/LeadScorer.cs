using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// 0-100 sales potential for selling web/marketing services: no website, reachable by phone, well-regarded and active.
public static class LeadScorer
{
    public static int Score(Business b)
    {
        var score = 0;
        if (string.IsNullOrWhiteSpace(b.Website)) score += 40;
        if (!string.IsNullOrWhiteSpace(b.Phone)) score += 20;
        if (b.Rating is >= 4.5) score += 20; else if (b.Rating is >= 4.0) score += 15; else if (b.Rating is >= 3.5) score += 8;
        if (b.ReviewCount is >= 50) score += 15; else if (b.ReviewCount is >= 10) score += 8; else if (b.ReviewCount is >= 1) score += 3;
        if (!string.IsNullOrWhiteSpace(b.Address)) score += 5;
        return Math.Min(100, score);
    }
}
