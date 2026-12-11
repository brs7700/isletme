using Microsoft.EntityFrameworkCore;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record CustomerFilter(DateTime? FromUtc = null, DateTime? ToUtc = null, string? Sector = null, string? District = null, CustomerStatus? Status = null, string? Tag = null);

public sealed record CrmSummary(int Overdue, int DueToday, IReadOnlyDictionary<CustomerStatus, int> ByStatus);

public sealed record ImportResult(int Added, int Duplicates, int Invalid);

public sealed class CrmService(IDbContextFactory<CrmDbContext> factory)
{
    public async Task<IReadOnlyList<Customer>> ListAsync(CustomerFilter filter, CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        IQueryable<Customer> query = db.Customers.AsNoTracking();
        if (filter.FromUtc is DateTime from) query = query.Where(x => x.CreatedUtc >= from);
        if (filter.ToUtc is DateTime to) query = query.Where(x => x.CreatedUtc < to.AddDays(1));
        if (!string.IsNullOrWhiteSpace(filter.Sector)) query = query.Where(x => x.Sector == filter.Sector);
        if (!string.IsNullOrWhiteSpace(filter.District)) query = query.Where(x => x.District == filter.District);
        if (filter.Status is CustomerStatus status) query = query.Where(x => x.Status == status);
        var list = await query.OrderByDescending(x => x.CreatedUtc).ToListAsync(token);
        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var wanted = CrmSchema.NormalizeTags(filter.Tag);
            list = list.Where(x => wanted.All(tag => CrmSchema.NormalizeTags(x.Tags).Contains(tag, StringComparer.OrdinalIgnoreCase))).ToList();
        }
        return list;
    }

    public async Task<Customer> SaveAsync(Customer customer, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(customer.Name)) throw new ArgumentException("İşletme adı gerekli.");
        if (customer.SourceId == "google-places" || !customer.CanExport)
            throw new InvalidOperationException("Bu kaynaktan kalıcı müşteri kaydına izin verilmiyor.");
        customer.Tags = string.Join(", ", CrmSchema.NormalizeTags(customer.Tags));
        await using var db = await factory.CreateDbContextAsync(token);
        var phone = new string(customer.Phone.Where(char.IsDigit).ToArray());
        var normalizedName = customer.Name.Trim().ToUpperInvariant();
        var normalizedAddress = customer.Address.Trim().ToUpperInvariant();
        customer.DuplicateKey = phone.Length >= 10 ? $"phone:{phone[^10..]}" : $"name:{normalizedName}:{normalizedAddress}";
        if (await db.Customers.AnyAsync(x => x.Id != customer.Id && x.DuplicateKey == customer.DuplicateKey, token))
            throw new InvalidOperationException("Bu müşteri zaten kayıtlı.");
        if (customer.Id == 0) db.Customers.Add(customer);
        else
        {
            var existing = await db.Customers.FindAsync([customer.Id], token) ?? throw new InvalidOperationException("Müşteri bulunamadı.");
            db.Entry(existing).CurrentValues.SetValues(customer);
        }
        await db.SaveChangesAsync(token);
        return customer;
    }

    public async Task DeleteAsync(int id, CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        var customer = await db.Customers.FindAsync([id], token) ?? throw new InvalidOperationException("Müşteri bulunamadı.");
        db.Customers.Remove(customer);
        await db.SaveChangesAsync(token);
    }

    public async Task AddContactAsync(int customerId, string note, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(note)) throw new ArgumentException("Görüşme notu boş olamaz.");
        await using var db = await factory.CreateDbContextAsync(token);
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, token)) throw new InvalidOperationException("Müşteri bulunamadı.");
        db.ContactEvents.Add(new ContactEvent { CustomerId = customerId, Note = note.Trim() });
        await db.SaveChangesAsync(token);
    }

    public async Task<IReadOnlyList<ContactEvent>> HistoryAsync(int customerId, CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        return await db.ContactEvents.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.OccurredUtc).ToListAsync(token);
    }

    public async Task<WebsiteAudit?> LatestAuditAsync(int customerId, CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        return await db.WebsiteAudits.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.CheckedUtc).FirstOrDefaultAsync(token);
    }

    public async Task AddAuditAsync(WebsiteAudit audit, CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        if (!await db.Customers.AnyAsync(x => x.Id == audit.CustomerId, token)) throw new InvalidOperationException("Müşteri bulunamadı.");
        db.WebsiteAudits.Add(audit);
        await db.SaveChangesAsync(token);
    }

    // Reminder dates are picked as local dates, so they are compared with the local calendar day.
    public async Task<CrmSummary> SummaryAsync(DateTime? today = null, CancellationToken token = default)
    {
        var day = (today ?? DateTime.Today).Date;
        await using var db = await factory.CreateDbContextAsync(token);
        var open = db.Customers.AsNoTracking().Where(x => x.ReminderUtc != null &&
            x.Status != CustomerStatus.Kazanıldı && x.Status != CustomerStatus.Reddedildi);
        var overdue = await open.CountAsync(x => x.ReminderUtc < day, token);
        var dueToday = await open.CountAsync(x => x.ReminderUtc >= day && x.ReminderUtc < day.AddDays(1), token);
        var groups = await db.Customers.AsNoTracking().GroupBy(x => x.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(token);
        return new CrmSummary(overdue, dueToday, groups.ToDictionary(x => x.Key, x => x.Count));
    }

    public async Task<int> BulkUpdateAsync(IReadOnlyCollection<int> ids, CustomerStatus? status, string? addTags, CancellationToken token = default)
    {
        if (ids.Count == 0) return 0;
        var extra = CrmSchema.NormalizeTags(addTags);
        if (status is null && extra.Length == 0) return 0;
        await using var db = await factory.CreateDbContextAsync(token);
        var customers = await db.Customers.Where(x => ids.Contains(x.Id)).ToListAsync(token);
        foreach (var customer in customers)
        {
            if (status is CustomerStatus value) customer.Status = value;
            if (extra.Length > 0)
                customer.Tags = string.Join(", ", CrmSchema.NormalizeTags(customer.Tags).Concat(extra).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        await db.SaveChangesAsync(token);
        return customers.Count;
    }

    public async Task<ImportResult> ImportRowsAsync(IEnumerable<Customer> rows, CancellationToken token = default)
    {
        int added = 0, duplicates = 0, invalid = 0;
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            try { await SaveAsync(row, token); added++; }
            catch (ArgumentException) { invalid++; }
            catch (InvalidOperationException) { duplicates++; }
        }
        return new ImportResult(added, duplicates, invalid);
    }
}
