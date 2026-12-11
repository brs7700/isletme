using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public static class BusinessMerger
{
    public static bool SameBusiness(Business left, Business right)
    {
        if (left.SourceId == right.SourceId && left.PlaceId == right.PlaceId) return true;
        var leftPhone = Digits(left.Phone);
        var rightPhone = Digits(right.Phone);
        if (leftPhone.Length >= 10 && rightPhone.Length >= 10 && leftPhone[^10..] == rightPhone[^10..]) return true;
        if (string.IsNullOrWhiteSpace(left.Name) || string.IsNullOrWhiteSpace(right.Name) ||
            !string.Equals(left.Name.Trim(), right.Name.Trim(), StringComparison.CurrentCultureIgnoreCase)) return false;
        if (left.Latitude is double a && left.Longitude is double b && right.Latitude is double c && right.Longitude is double d)
            return Math.Abs(a - c) < 0.001 && Math.Abs(b - d) < 0.001;
        return !string.IsNullOrWhiteSpace(left.Address) && !string.IsNullOrWhiteSpace(right.Address) &&
            string.Equals(left.Address.Trim(), right.Address.Trim(), StringComparison.CurrentCultureIgnoreCase);
    }

    public static Business Merge(Business first, Business second)
    {
        var primary = first.IsDemo && !second.IsDemo ? second : first;
        var other = ReferenceEquals(primary, first) ? second : first;
        return new Business
        {
            PlaceId = primary.PlaceId, Name = primary.Name, Category = Choose(primary.Category, other.Category) ?? "",
            Address = Choose(primary.Address, other.Address) ?? "", Phone = Choose(primary.Phone, other.Phone),
            Website = Choose(primary.Website, other.Website), Rating = primary.Rating ?? other.Rating,
            ReviewCount = primary.ReviewCount ?? other.ReviewCount, Latitude = primary.Latitude ?? other.Latitude,
            Longitude = primary.Longitude ?? other.Longitude, SourceId = primary.SourceId,
            SourceName = string.Join(", ", new[] { first.SourceName, second.SourceName }.Distinct()),
            SourceUrl = Choose(primary.SourceUrl, other.SourceUrl), IsDemo = primary.IsDemo,
            SourceCount = first.SourceId == second.SourceId ? Math.Max(first.SourceCount, second.SourceCount) : first.SourceCount + second.SourceCount
        };
    }
    private static string? Choose(string? first, string? second) => string.IsNullOrWhiteSpace(first) ? second : first;
    private static string Digits(string? value) => new((value ?? "").Where(char.IsDigit).ToArray());
}
