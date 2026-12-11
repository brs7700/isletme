using Microsoft.EntityFrameworkCore;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public static class CrmSchema
{
    // EnsureCreated never alters existing tables, so columns added after v0.3 are applied here.
    // Each step is idempotent and only adds nullable/defaulted columns, so existing data is untouched.
    public static async Task UpgradeAsync(CrmDbContext db, CancellationToken token = default)
    {
        await db.Database.EnsureCreatedAsync(token);
        if (!await HasColumnAsync(db, "Customers", "Tags", token))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Customers\" ADD COLUMN \"Tags\" TEXT NOT NULL DEFAULT ''", token);
    }

    // Turkish casing: "SICAK" must equal "sıcak" (dotless i).
    public static readonly StringComparer TagComparer = StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true);

    public static string[] NormalizeTags(string? tags) =>
        (tags ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(TagComparer).ToArray();

    private static async Task<bool> HasColumnAsync(CrmDbContext db, string table, string column, CancellationToken token)
    {
        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed) await connection.OpenAsync(token);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{table}\")";
            await using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        finally { if (wasClosed) await connection.CloseAsync(); }
    }
}
