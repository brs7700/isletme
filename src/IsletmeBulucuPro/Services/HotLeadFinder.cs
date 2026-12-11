using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record HotLead(Customer Customer, int Score, string Reason)
{
    public override string ToString() => $"{Score,3} · {Customer.Name} · {Customer.Phone} · {Reason}";
}

// Builds the "call today" list: due reminders first, then fresh leads ranked by sales potential.
public static class HotLeadFinder
{
    public static IReadOnlyList<HotLead> Find(IReadOnlyList<Customer> customers, DateTime? today = null, int take = 30)
    {
        var day = (today ?? DateTime.Today).Date;
        var leads = new List<(HotLead Lead, bool Due)>();
        foreach (var c in customers)
        {
            if (c.Status is CustomerStatus.Kazanıldı or CustomerStatus.Reddedildi) continue;
            var tags = CrmSchema.NormalizeTags(c.Tags);
            if (tags.Contains("kapanmış", CrmSchema.TagComparer)) continue;
            if (ContactLinks.NormalizePhone(c.Phone).Length == 0) continue;
            var due = c.ReminderUtc is DateTime r && r.Date <= day;
            var fresh = c.Status is CustomerStatus.Yeni or CustomerStatus.Beklemede;
            if (!due && !fresh) continue;
            var score = 0;
            if (string.IsNullOrWhiteSpace(c.Website)) score += 40;
            score += 20; // reachable by phone
            if (!string.IsNullOrWhiteSpace(c.Address)) score += 5;
            if (tags.Contains("sıcak", CrmSchema.TagComparer)) score += 20;
            if (tags.Contains("teyitli", CrmSchema.TagComparer)) score += 10;
            if (due) score += 15;
            var reason = due ? (c.ReminderUtc!.Value.Date < day ? "gecikmiş hatırlatma" : "bugün hatırlatma")
                : string.IsNullOrWhiteSpace(c.Website) ? "web sitesi yok" : "yeni aday";
            leads.Add((new HotLead(c, Math.Min(100, score), reason), due));
        }
        return leads.OrderByDescending(x => x.Due).ThenByDescending(x => x.Lead.Score).ThenBy(x => x.Lead.Customer.Name)
            .Take(take).Select(x => x.Lead).ToArray();
    }
}
