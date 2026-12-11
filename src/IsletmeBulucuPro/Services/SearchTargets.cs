namespace IsletmeBulucuPro.Services;

public static class SearchTargets
{
    // Selected district plus valid extra districts of the same city; unknown names are ignored.
    public static List<string> Build(string city, string district, string? extraDistricts)
    {
        var list = new List<string>();
        if (!string.IsNullOrWhiteSpace(district)) list.Add(district);
        var valid = TurkeyRegions.Districts(city);
        foreach (var raw in (extraDistricts ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = valid.FirstOrDefault(d => CrmSchema.TagComparer.Equals(d, raw));
            if (match is not null && !list.Contains(match, CrmSchema.TagComparer)) list.Add(match);
        }
        if (list.Count == 0) list.Add("");
        return list;
    }
}
