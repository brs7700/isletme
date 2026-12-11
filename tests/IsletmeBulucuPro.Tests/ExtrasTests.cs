using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class ExtrasTests
{
    [Fact]
    public void Lead_score_prefers_phone_no_website_and_good_reviews()
    {
        var hot = new Business { Phone = "0212", Rating = 4.7, ReviewCount = 120, Address = "x" };
        var cold = new Business { Website = "https://a.com", Rating = 3.0, ReviewCount = 0 };
        Assert.Equal(100, LeadScorer.Score(hot));
        Assert.True(LeadScorer.Score(hot) > LeadScorer.Score(new Business { Phone = "0212", Website = "https://a.com", Rating = 4.7, ReviewCount = 120 }));
        Assert.True(LeadScorer.Score(cold) < 20);
        Assert.Equal(hot.LeadScore, LeadScorer.Score(hot));
    }

    [Theory]
    [InlineData("0532 123 45 67", "905321234567")]
    [InlineData("+90 532 123 45 67", "905321234567")]
    [InlineData("5321234567", "905321234567")]
    [InlineData("0090 532 123 45 67", "905321234567")]
    [InlineData("123", "")]
    [InlineData(null, "")]
    public void Phone_numbers_are_normalized(string? input, string expected) =>
        Assert.Equal(expected, ContactLinks.NormalizePhone(input));

    [Fact]
    public void Whatsapp_and_tel_links_are_built_and_escaped()
    {
        var url = ContactLinks.WhatsAppUrl("0532 123 45 67", ContactLinks.Fill("Merhaba {isletme} & ortak", "Ada Kuaför"))!;
        Assert.StartsWith("https://wa.me/905321234567?text=", url);
        Assert.DoesNotContain(" ", url);
        Assert.DoesNotContain("&ortak", url);
        Assert.Equal("tel:+905321234567", ContactLinks.TelUrl("0532 123 45 67"));
        Assert.Null(ContactLinks.WhatsAppUrl("abc", "x"));
    }

    [Fact]
    public async Task Backup_restore_and_auto_backup_round_trip()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var dbPath = Path.Combine(root, "crm.db");
            var options = new DbContextOptionsBuilder<CrmDbContext>().UseSqlite($"Data Source={dbPath}").Options;
            await using (var db = new CrmDbContext(options))
            {
                await CrmSchema.UpgradeAsync(db);
                db.Customers.Add(new Customer { Name = "Yedek Müşteri", DuplicateKey = "k1" });
                await db.SaveChangesAsync();
            }
            SqliteConnection.ClearAllPools();
            File.WriteAllText(Path.Combine(root, "saved-searches.json"), "[]");
            var service = new BackupService(root);
            var zip = Path.Combine(root, "b.zip");
            await service.BackupAsync(zip);
            Assert.True(File.Exists(zip));

            await using (var db = new CrmDbContext(options)) { db.Customers.RemoveRange(db.Customers); await db.SaveChangesAsync(); }
            SqliteConnection.ClearAllPools();
            service.Restore(zip);
            await using (var db = new CrmDbContext(options))
                Assert.Equal("Yedek Müşteri", (await db.Customers.SingleAsync()).Name);
            SqliteConnection.ClearAllPools();
            Assert.True(File.Exists(dbPath + ".before-restore"));

            await service.AutoBackupAsync(new DateTime(2026, 1, 5));
            await service.AutoBackupAsync(new DateTime(2026, 1, 5));
            Assert.Single(Directory.GetFiles(service.BackupDirectory, "auto-*.zip"));
            File.WriteAllText(Path.Combine(root, "bad.zip"), "not a zip");
            Assert.ThrowsAny<Exception>(() => service.Restore(Path.Combine(root, "bad.zip")));
        }
        finally { SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }
    }
}
