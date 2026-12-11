using System.IO;
using System.Text.Json;

namespace IsletmeBulucuPro.Services;

public sealed record SavedSearch(string Name, string ProviderId, string Keyword, string City, string District, string Sector,
    bool WithPhone, bool WithWebsite, bool WithoutWebsite);

// Stores saved searches as a small JSON file; the CRM database is not touched.
public sealed class SavedSearchStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public IReadOnlyList<SavedSearch> Load()
    {
        try
        {
            if (!File.Exists(path)) return [];
            return JsonSerializer.Deserialize<List<SavedSearch>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    // Same name (case-insensitive) replaces the existing entry.
    public IReadOnlyList<SavedSearch> Save(SavedSearch search)
    {
        if (string.IsNullOrWhiteSpace(search.Name)) throw new ArgumentException("Arama adı gerekli.");
        var list = Load().Where(x => !string.Equals(x.Name, search.Name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        list.Add(search with { Name = search.Name.Trim() });
        return Write(list.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public IReadOnlyList<SavedSearch> Delete(string name) =>
        Write(Load().Where(x => !string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToList());

    private List<SavedSearch> Write(List<SavedSearch> list)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(list, Options));
        File.Move(temp, path, overwrite: true);
        return list;
    }
}
