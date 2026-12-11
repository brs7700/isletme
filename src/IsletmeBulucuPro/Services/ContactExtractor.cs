using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace IsletmeBulucuPro.Services;

public sealed record ExtractedContacts(IReadOnlyList<string> Emails, IReadOnlyList<string> Socials);

public static partial class ContactExtractor
{
    private static readonly string[] SocialHosts = ["instagram.com", "facebook.com", "linkedin.com", "twitter.com", "x.com", "youtube.com", "tiktok.com", "wa.me"];
    private static readonly string[] FileLike = [".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".css", ".js"];

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();

    public static ExtractedContacts Extract(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var emails = new List<string>();
        foreach (var anchor in document.QuerySelectorAll("a[href^='mailto:']"))
        {
            var value = (anchor.GetAttribute("href") ?? "")[7..].Split('?')[0].Trim();
            if (EmailPattern().IsMatch(value)) emails.Add(value);
        }
        foreach (Match match in EmailPattern().Matches(document.Body?.TextContent ?? ""))
            if (!FileLike.Any(ext => match.Value.EndsWith(ext, StringComparison.OrdinalIgnoreCase))) emails.Add(match.Value);
        var socials = new List<string>();
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            if (!Uri.TryCreate(anchor.GetAttribute("href"), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) continue;
            var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
            if (SocialHosts.Any(h => host.Equals(h, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase)))
                socials.Add(uri.GetLeftPart(UriPartial.Path));
        }
        return new ExtractedContacts(emails.Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray(), socials.Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray());
    }
}
