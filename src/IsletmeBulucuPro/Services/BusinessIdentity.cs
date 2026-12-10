using System.Globalization;
using System.Text;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public static class BusinessIdentity
{
    public static string Key(Business business)
    {
        if (business.Latitude is double latitude && business.Longitude is double longitude)
            return $"{Normalize(business.Name)}:{Math.Round(latitude, 3)}:{Math.Round(longitude, 3)}";
        var phone = new string((business.Phone ?? "").Where(char.IsDigit).ToArray());
        if (phone.Length >= 10) return $"phone:{phone[^10..]}";
        return $"{Normalize(business.Name)}:{Normalize(business.Address)}";
    }

    private static string Normalize(string value)
    {
        var normalized = value.Trim().ToLower(CultureInfo.GetCultureInfo("tr-TR")).Normalize(NormalizationForm.FormD);
        return new string(normalized.Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(x)).ToArray());
    }
}
