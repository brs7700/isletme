using System.Net.Http;
using System.Text.Json;

namespace IsletmeBulucuPro.Services;

public sealed record UpdateInfo(string Tag, Version Version, string PageUrl, string DownloadUrl);

public static class UpdateChecker
{
    public const string ReleasesUrl = "https://api.github.com/repos/brs7700/isletme/releases?per_page=10";

    public static Version CurrentVersion =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);

    public static UpdateInfo? FindNewer(string json, Version current)
    {
        using var document = JsonDocument.Parse(json);
        UpdateInfo? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!TryParseTag(tag, out var version) || version <= current) continue;
            var page = release.GetProperty("html_url").GetString() ?? "";
            var download = "";
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                if (name.Contains("Portable", StringComparison.OrdinalIgnoreCase)) download = asset.GetProperty("browser_download_url").GetString() ?? "";
            }
            if (!page.StartsWith("https://github.com/", StringComparison.Ordinal)) continue;
            if (download.Length > 0 && !download.StartsWith("https://github.com/", StringComparison.Ordinal)) download = "";
            if (best is null || version > best.Version) best = new UpdateInfo(tag, version, page, download.Length > 0 ? download : page);
        }
        return best;
    }

    public static bool TryParseTag(string tag, out Version version)
    {
        var text = tag.TrimStart('v', 'V');
        var dash = text.IndexOf('-');
        if (dash >= 0) text = text[..dash];
        return Version.TryParse(text, out version!);
    }

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken token = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("IsletmeBulucuPro/0.6 (contact: GitHub brs7700/isletme)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return FindNewer(await client.GetStringAsync(ReleasesUrl, token), CurrentVersion);
    }
}
