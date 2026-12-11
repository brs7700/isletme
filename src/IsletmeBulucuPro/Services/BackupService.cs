using System.IO;
using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace IsletmeBulucuPro.Services;

public sealed class BackupService(string dataDirectory)
{
    private const string Database = "crm.db";
    private const string Searches = "saved-searches.json";
    public string BackupDirectory => Path.Combine(dataDirectory, "backups");

    public async Task BackupAsync(string zipPath, CancellationToken token = default)
    {
        var temp = Path.Combine(Path.GetTempPath(), "isletme-backup-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var source = Path.Combine(dataDirectory, Database);
            if (File.Exists(source))
            {
                // SQLite online backup gives a consistent copy even while the app has the database open.
                await using (var from = new SqliteConnection($"Data Source={source};Mode=ReadOnly"))
                await using (var to = new SqliteConnection($"Data Source={temp}"))
                {
                    await from.OpenAsync(token); await to.OpenAsync(token);
                    from.BackupDatabase(to);
                }
                SqliteConnection.ClearAllPools();
            }
            if (File.Exists(zipPath)) File.Delete(zipPath);
            var searches = Path.Combine(dataDirectory, Searches);
            if (!File.Exists(temp) && !File.Exists(searches)) throw new InvalidOperationException("Yedeklenecek veri bulunamadı.");
            using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            if (File.Exists(temp)) archive.CreateEntryFromFile(temp, Database);
            if (File.Exists(searches)) archive.CreateEntryFromFile(searches, Searches);
        }
        finally { try { File.Delete(temp); } catch (IOException) { } }
    }

    // Replaces crm.db and saved searches. The old files are kept as *.before-restore; restart the app afterwards.
    public void Restore(string zipPath)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        var db = archive.GetEntry(Database) ?? throw new InvalidDataException("Yedek dosyasında crm.db bulunamadı.");
        var staging = Path.Combine(Path.GetTempPath(), "isletme-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var stagedDb = Path.Combine(staging, Database);
            db.ExtractToFile(stagedDb);
            using (var check = new SqliteConnection($"Data Source={stagedDb};Mode=ReadOnly"))
            {
                check.Open();
                using var command = check.CreateCommand();
                command.CommandText = "SELECT COUNT(*) FROM Customers";
                command.ExecuteScalar();
            }
            SqliteConnection.ClearAllPools();
            Replace(stagedDb, Path.Combine(dataDirectory, Database));
            if (archive.GetEntry(Searches) is { } searches)
            {
                var stagedSearches = Path.Combine(staging, Searches);
                searches.ExtractToFile(stagedSearches);
                Replace(stagedSearches, Path.Combine(dataDirectory, Searches));
            }
        }
        finally { try { Directory.Delete(staging, true); } catch (IOException) { } }
    }

    // One backup per day, last 7 kept. Never throws: a failed auto-backup must not block startup.
    public async Task AutoBackupAsync(DateTime? now = null)
    {
        try
        {
            var day = (now ?? DateTime.Now).ToString("yyyyMMdd");
            Directory.CreateDirectory(BackupDirectory);
            var target = Path.Combine(BackupDirectory, $"auto-{day}.zip");
            if (File.Exists(target) || !File.Exists(Path.Combine(dataDirectory, Database))) return;
            await BackupAsync(target);
            foreach (var old in Directory.GetFiles(BackupDirectory, "auto-*.zip").OrderByDescending(x => x).Skip(7)) File.Delete(old);
        }
        catch (Exception) { }
    }

    private static void Replace(string staged, string target)
    {
        if (File.Exists(target)) File.Copy(target, target + ".before-restore", overwrite: true);
        File.Copy(staged, target, overwrite: true);
    }
}
