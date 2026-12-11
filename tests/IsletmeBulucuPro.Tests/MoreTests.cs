using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class MoreTests
{
    [Fact]
    public void Duplicate_finder_groups_similar_names_and_same_phones()
    {
        var customers = new[]
        {
            new Customer { Id = 1, Name = "Ada Kuaför", District = "Tuzla", CreatedUtc = DateTime.UtcNow.AddDays(-3) },
            new Customer { Id = 2, Name = "ADA KUAFÖR ", District = "tuzla" },
            new Customer { Id = 3, Name = "Zeytin Cafe", Phone = "0216 111 22 33" },
            new Customer { Id = 4, Name = "Başka Ad", Phone = "+90 216 111 22 33" },
            new Customer { Id = 5, Name = "Tamamen Farklı Market", District = "Kadıköy" }
        };
        var groups = DuplicateFinder.Find(customers);
        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.Customers.Select(c => c.Id).OrderBy(x => x).SequenceEqual([1, 2]));
        Assert.Contains(groups, g => g.Customers.Select(c => c.Id).OrderBy(x => x).SequenceEqual([3, 4]));
        Assert.Equal(1, DuplicateFinder.Similarity("abc", "abc"));
    }

    [Fact]
    public async Task Merge_moves_history_and_fills_gaps_and_dashboard_counts()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var options = new DbContextOptionsBuilder<CrmDbContext>().UseSqlite($"Data Source={path}").Options;
            IDbContextFactory<CrmDbContext> factory = new LocalFactory(options);
            await using (var db = await factory.CreateDbContextAsync()) await CrmSchema.UpgradeAsync(db);
            var crm = new CrmService(factory);
            var keep = await crm.SaveAsync(new Customer { Name = "Ada", Tags = "sıcak" });
            var other = await crm.SaveAsync(new Customer { Name = "Ada Kuaför", Phone = "02121110077", Tags = "SICAK, yeni", Status = CustomerStatus.Arandı, ReminderUtc = DateTime.Today.AddDays(2) });
            await crm.AddContactAsync(other.Id, "görüşüldü");
            var merged = await crm.MergeAsync(keep.Id, [other.Id]);
            Assert.Equal("02121110077", merged.Phone);
            Assert.Equal(CustomerStatus.Arandı, merged.Status);
            Assert.Equal("sıcak, yeni", merged.Tags);
            Assert.Single(await crm.HistoryAsync(keep.Id));
            Assert.Single(await crm.ListAsync(new CustomerFilter()));
            Assert.Single(await crm.WithRemindersAsync());

            var stats = await crm.DashboardAsync();
            Assert.Equal(1, stats.Total);
            Assert.Equal(8, stats.Weekly.Count);
            Assert.Equal(1, stats.Weekly.Sum(w => w.Count));
            Assert.Null(stats.WinRate);
            Assert.Equal(1, stats.ContactsLast7Days);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Offer_html_escapes_names_and_reflects_audit()
    {
        var customer = new Customer { Name = "<script>x</script>", Website = "https://a.com" };
        var audit = new WebsiteAudit { Score = 40, Https = true, HasTitle = true };
        var html = OfferBuilder.BuildHtml(customer, audit, new DateTime(2026, 6, 1));
        Assert.DoesNotContain("<script>x", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("40/100", html);
        Assert.Contains("01.06.2026", html);
        Assert.Contains("web sitesi bulunamadı", OfferBuilder.BuildHtml(new Customer { Name = "A" }, null));
    }

    [Fact]
    public void Contact_extractor_finds_emails_and_social_links_only()
    {
        var html = "<body><a href='mailto:info@ada.com?subject=x'>m</a><p>Bize yazın: satis@ada.com ve logo@2x.png</p>" +
                   "<a href='https://www.instagram.com/ada'>ig</a><a href='https://evil.com/instagram.com'>x</a><a href='javascript:alert(1)'>j</a></body>";
        var result = ContactExtractor.Extract(html);
        Assert.Equal(["info@ada.com", "satis@ada.com"], result.Emails);
        Assert.Equal(["https://www.instagram.com/ada"], result.Socials);
    }

    [Fact]
    public void Update_checker_picks_newer_release_and_ignores_drafts_and_foreign_links()
    {
        var json = """
        [{"tag_name":"v0.7.0-preview","draft":true,"html_url":"https://github.com/brs7700/isletme/releases/tag/v0.7.0-preview","assets":[]},
         {"tag_name":"v0.6.5-preview","draft":false,"html_url":"https://github.com/brs7700/isletme/releases/tag/v0.6.5-preview",
          "assets":[{"name":"IsletmeBulucuPro-Portable-win-x64.exe","browser_download_url":"https://github.com/brs7700/isletme/releases/download/v0.6.5-preview/IsletmeBulucuPro-Portable-win-x64.exe"}]},
         {"tag_name":"v9.0.0","draft":false,"html_url":"https://evil.example/x","assets":[]}]
        """;
        var update = UpdateChecker.FindNewer(json, new Version(0, 6, 0));
        Assert.NotNull(update);
        Assert.Equal("v0.6.5-preview", update!.Tag);
        Assert.EndsWith("Portable-win-x64.exe", update.DownloadUrl);
        Assert.Null(UpdateChecker.FindNewer(json, new Version(0, 6, 5)));
        Assert.False(UpdateChecker.TryParseTag("sürüm", out _));
        Assert.NotEmpty(SectorPacks.All);
    }

    private sealed class LocalFactory(DbContextOptions<CrmDbContext> options) : IDbContextFactory<CrmDbContext>
    {
        public CrmDbContext CreateDbContext() => new(options);
    }
}
