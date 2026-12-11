using System.IO;
using System.Net;
using System.Net.Http;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class CrmTests
{
    [Fact]
    public async Task Tags_filter_and_legacy_database_upgrade_keep_existing_rows()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            await using (var legacy = new SqliteConnection($"Data Source={path}"))
            {
                await legacy.OpenAsync();
                var create = legacy.CreateCommand();
                create.CommandText = @"CREATE TABLE ""Customers"" (""Id"" INTEGER PRIMARY KEY AUTOINCREMENT, ""Name"" TEXT NOT NULL, ""Phone"" TEXT NOT NULL, ""Sector"" TEXT NOT NULL, ""Address"" TEXT NOT NULL, ""District"" TEXT NOT NULL, ""Website"" TEXT NOT NULL, ""Notes"" TEXT NOT NULL, ""Status"" TEXT NOT NULL, ""CreatedUtc"" TEXT NOT NULL, ""ReminderUtc"" TEXT NULL, ""SourceId"" TEXT NOT NULL, ""DuplicateKey"" TEXT NOT NULL, ""CanExport"" INTEGER NOT NULL);
INSERT INTO ""Customers"" VALUES (1,'Eski Kayıt','','','','','','','Yeni','2026-01-01 00:00:00',NULL,'manual','name:ESKI KAYIT:',1);";
                await create.ExecuteNonQueryAsync();
            }
            var factory = Factory(path);
            for (var i = 0; i < 2; i++) // upgrade must be idempotent
                await using (var db = await factory.CreateDbContextAsync()) await CrmSchema.UpgradeAsync(db);
            var crm = new CrmService(factory);
            var all = await crm.ListAsync(new CustomerFilter());
            Assert.Equal("Eski Kayıt", Assert.Single(all).Name);
            Assert.Equal("", all[0].Tags);
            await crm.SaveAsync(new Customer { Name = "Yeni", Phone = "02121110009", Tags = "Sıcak, web sitesi yok, sıcak" });
            Assert.Equal("Sıcak, web sitesi yok", (await crm.ListAsync(new CustomerFilter(Tag: "sıcak")))[0].Tags);
            Assert.Single(await crm.ListAsync(new CustomerFilter(Tag: "web sitesi yok, sıcak")));
            Assert.Empty(await crm.ListAsync(new CustomerFilter(Tag: "soğuk")));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public async Task Bulk_update_and_csv_xlsx_import_round_trip()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        var csv = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        var xlsx = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
        try
        {
            var factory = Factory(path);
            await using (var db = await factory.CreateDbContextAsync()) await db.Database.EnsureCreatedAsync();
            var crm = new CrmService(factory);
            var a = await crm.SaveAsync(new Customer { Name = "Alfa", Phone = "02121110011", Tags = "sıcak" });
            var b = await crm.SaveAsync(new Customer { Name = "Beta", Phone = "02121110012" });
            Assert.Equal(2, await crm.BulkUpdateAsync([a.Id, b.Id], CustomerStatus.Arandı, "Önemli, SICAK"));
            var updated = await crm.ListAsync(new CustomerFilter(Status: CustomerStatus.Arandı));
            Assert.Equal(2, updated.Count);
            Assert.Equal("sıcak, Önemli", updated.Single(x => x.Id == a.Id).Tags);
            Assert.Equal(0, await crm.BulkUpdateAsync([], CustomerStatus.Kazanıldı, null));

            var exporter = new CustomerExportService(crm);
            await exporter.ExportCsvAsync(csv, new CustomerFilter());
            await exporter.ExportXlsxAsync(xlsx, new CustomerFilter());
            foreach (var file in new[] { csv, xlsx })
            {
                var rows = CustomerImportReader.Read(file);
                Assert.Equal(2, rows.Count);
                Assert.Contains(rows, x => x.Name == "Beta");
                var target = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
                try
                {
                    var f2 = Factory(target);
                    await using (var db = await f2.CreateDbContextAsync()) await db.Database.EnsureCreatedAsync();
                    var other = new CrmService(f2);
                    var first = await other.ImportRowsAsync(rows);
                    Assert.Equal(2, first.Added);
                    var second = await other.ImportRowsAsync(CustomerImportReader.Read(file));
                    Assert.Equal(2, second.Duplicates);
                    Assert.Equal(CustomerStatus.Arandı, (await other.ListAsync(new CustomerFilter())).First().Status);
                }
                finally { SqliteConnection.ClearAllPools(); File.Delete(target); }
            }
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); File.Delete(csv); File.Delete(xlsx); }
    }

    [Fact]
    public async Task Summary_counts_overdue_due_today_and_funnel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var factory = Factory(path);
            await using (var db = await factory.CreateDbContextAsync()) await db.Database.EnsureCreatedAsync();
            var crm = new CrmService(factory);
            var today = new DateTime(2026, 6, 10);
            await crm.SaveAsync(new Customer { Name = "A", Phone = "02121110001", ReminderUtc = today.AddDays(-2) });
            await crm.SaveAsync(new Customer { Name = "B", Phone = "02121110002", ReminderUtc = today });
            await crm.SaveAsync(new Customer { Name = "C", Phone = "02121110003", ReminderUtc = today.AddDays(3) });
            await crm.SaveAsync(new Customer { Name = "D", Phone = "02121110004", ReminderUtc = today.AddDays(-5), Status = CustomerStatus.Kazanıldı });
            var summary = await crm.SummaryAsync(today);
            Assert.Equal(1, summary.Overdue);
            Assert.Equal(1, summary.DueToday);
            Assert.Equal(3, summary.ByStatus[CustomerStatus.Yeni]);
            Assert.Equal(1, summary.ByStatus[CustomerStatus.Kazanıldı]);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public async Task Customer_crud_duplicate_history_and_filters_use_sqlite()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        try
        {
            var factory = Factory(path);
            await using (var db = await factory.CreateDbContextAsync()) await db.Database.EnsureCreatedAsync();
            var crm = new CrmService(factory);
            var customer = await crm.SaveAsync(new Customer { Name = "Çiçekçi", Phone = "+90 212 123 45 67", Sector = "Çiçekçi", District = "Kadıköy" });
            await Assert.ThrowsAsync<InvalidOperationException>(() => crm.SaveAsync(new Customer { Name = "Başka", Phone = "0212 123 45 67" }));
            customer.Status = CustomerStatus.Arandı;
            await crm.SaveAsync(customer);
            await crm.AddContactAsync(customer.Id, "Telefonla görüşüldü");
            var reopened = new CrmService(Factory(path));
            Assert.Single(await reopened.ListAsync(new CustomerFilter()));
            Assert.Equal(CustomerStatus.Arandı, (await reopened.ListAsync(new CustomerFilter()))[0].Status);
            Assert.Single(await crm.HistoryAsync(customer.Id));
            Assert.Single(await crm.ListAsync(new CustomerFilter(Sector: "Çiçekçi", District: "Kadıköy", Status: CustomerStatus.Arandı)));
            await crm.DeleteAsync(customer.Id);
            Assert.Empty(await crm.ListAsync(new CustomerFilter()));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public async Task Csv_and_xlsx_preserve_turkish_and_exclude_forbidden_source()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        var csvPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        var xlsxPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
        try
        {
            var factory = Factory(dbPath);
            await using (var db = await factory.CreateDbContextAsync()) await db.Database.EnsureCreatedAsync();
            var crm = new CrmService(factory);
            await crm.SaveAsync(new Customer { Name = "İzmir Çiçek", SourceId = "manual" });
            await Assert.ThrowsAsync<InvalidOperationException>(() => crm.SaveAsync(new Customer { Name = "Google", SourceId = "google-places" }));
            var export = new CustomerExportService(crm);
            await export.ExportCsvAsync(csvPath, new CustomerFilter());
            await export.ExportXlsxAsync(xlsxPath, new CustomerFilter());
            const string secret = "test-secret-never-export";
            var vaultPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".key");
            try
            {
                new ApiKeyVault(vaultPath).Save(secret);
                Assert.Equal(secret, new ApiKeyVault(vaultPath).Read());
                Assert.DoesNotContain(secret, File.ReadAllText(csvPath));
                Assert.DoesNotContain(secret, System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(xlsxPath)));
            }
            finally { File.Delete(vaultPath); }
            Assert.Contains("İzmir Çiçek", File.ReadAllText(csvPath));
            Assert.Equal(0xEF, File.ReadAllBytes(csvPath)[0]);
            using var workbook = new XLWorkbook(xlsxPath);
            Assert.Equal("İzmir Çiçek", workbook.Worksheet(1).Cell(2, 1).GetString());
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(dbPath); File.Delete(csvPath); File.Delete(xlsxPath); }
    }

    private static IDbContextFactory<CrmDbContext> Factory(string path)
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>().UseSqlite($"Data Source={path}").Options;
        return new TestFactory(options);
    }
    private sealed class TestFactory(DbContextOptions<CrmDbContext> options) : IDbContextFactory<CrmDbContext>
    {
        public CrmDbContext CreateDbContext() => new(options);
    }
}

public class WebsiteAnalyzerTests
{
    [Fact]
    public async Task Public_page_receives_explainable_score()
    {
        var guard = new PublicUrlGuard((_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.215.14") }));
        var client = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><head><title>İşletme</title><meta name='description' content='Açıklama'><meta name='viewport' content='width=device-width'></head><body><h1>Başlık</h1></body></html>")
        }));
        var audit = await new WebsiteAnalyzer(client, guard).AnalyzeAsync(12, "https://example.com");
        Assert.Equal(100, audit.Score);
        Assert.Equal(12, audit.CustomerId);
    }

    [Fact]
    public async Task Http_error_is_reported_without_fake_seo_score()
    {
        var guard = new PublicUrlGuard((_, _) => Task.FromResult(new[] { IPAddress.Parse("93.184.215.14") }));
        var client = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        var audit = await new WebsiteAnalyzer(client, guard).AnalyzeAsync(1, "https://example.com");
        Assert.Equal(404, audit.HttpStatus);
        Assert.Equal(0, audit.Score);
        Assert.Contains("404", audit.Summary);
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://localhost/")]
    [InlineData("http://192.168.1.2/")]
    public async Task Private_targets_are_blocked(string url)
    {
        var guard = new PublicUrlGuard((_, _) => Task.FromResult(new[] { IPAddress.Loopback }));
        var client = new HttpClient(new FakeHandler(_ => throw new Exception("Network must not be called")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new WebsiteAnalyzer(client, guard).AnalyzeAsync(1, url));
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
