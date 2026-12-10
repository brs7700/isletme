using System.Reflection;
using System.Text.Json;

namespace IsletmeBulucuPro.Services;

public static class TurkeyRegions
{
    private static readonly Lazy<IReadOnlyDictionary<string, string[]>> Data = new(() =>
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("IsletmeBulucuPro.Resources.turkiye-il-ilce.json")
            ?? throw new InvalidOperationException("İl ve ilçe verisi bulunamadı.");
        return JsonSerializer.Deserialize<Dictionary<string, string[]>>(stream)
            ?? throw new InvalidOperationException("İl ve ilçe verisi okunamadı.");
    });
    public static IReadOnlyList<string> Cities => Data.Value.Keys.ToArray();
    public static IReadOnlyList<string> Districts(string city) => Data.Value.TryGetValue(city, out var districts) ? districts : [];
}
