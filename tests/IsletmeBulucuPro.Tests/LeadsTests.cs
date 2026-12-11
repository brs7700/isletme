using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class LeadsTests
{
    [Fact]
    public void Search_targets_keep_valid_extra_districts_only()
    {
        var targets = SearchTargets.Build("İSTANBUL", "Tuzla", "pendik, Kartal; YOKBOYLEBIRYER, Tuzla");
        Assert.Equal("Tuzla", targets[0]);
        Assert.Contains("Pendik", targets);
        Assert.Contains("Kartal", targets);
        Assert.Equal(3, targets.Count);
        Assert.Equal([""], SearchTargets.Build("İSTANBUL", "", ""));
        Assert.Equal(["Pendik"], SearchTargets.Build("İSTANBUL", "", "Pendik"));
    }

    [Fact]
    public void Hot_leads_put_due_reminders_first_and_skip_closed_or_phoneless()
    {
        var today = new DateTime(2026, 6, 10);
        var customers = new[]
        {
            new Customer { Id = 1, Name = "Yeni sitesiz", Phone = "0532 111 22 33", Address = "x" },
            new Customer { Id = 2, Name = "Gecikmiş", Phone = "0532 111 22 34", Website = "https://a.com", Status = CustomerStatus.Arandı, ReminderUtc = today.AddDays(-1) },
            new Customer { Id = 3, Name = "Telefonsuz" },
            new Customer { Id = 4, Name = "Kapanmış", Phone = "0532 111 22 35", Tags = "kapanmış" },
            new Customer { Id = 5, Name = "Kazanıldı", Phone = "0532 111 22 36", Status = CustomerStatus.Kazanıldı },
            new Customer { Id = 6, Name = "Arandı ama hatırlatma yok", Phone = "0532 111 22 37", Status = CustomerStatus.Arandı }
        };
        var leads = HotLeadFinder.Find(customers, today);
        Assert.Equal([2, 1], leads.Select(l => l.Customer.Id).ToArray());
        Assert.Equal("gecikmiş hatırlatma", leads[0].Reason);
        Assert.Equal("web sitesi yok", leads[1].Reason);
        Assert.Single(HotLeadFinder.Find(customers, today, take: 1));
    }
}
