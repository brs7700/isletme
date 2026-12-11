using Microsoft.EntityFrameworkCore;

namespace IsletmeBulucuPro.Models;

public enum CustomerStatus { Yeni, Arandı, TeklifVerildi, Beklemede, Kazanıldı, Reddedildi }

public sealed class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Sector { get; set; } = "";
    public string Address { get; set; } = "";
    public string District { get; set; } = "";
    public string Website { get; set; } = "";
    public string Notes { get; set; } = "";
    public CustomerStatus Status { get; set; } = CustomerStatus.Yeni;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReminderUtc { get; set; }
    public string SourceId { get; set; } = "manual";
    public string DuplicateKey { get; set; } = "";
    public bool CanExport { get; set; } = true;
    // Comma-separated tags, e.g. "sıcak, web sitesi yok".
    public string Tags { get; set; } = "";
    public List<ContactEvent> ContactHistory { get; set; } = [];
    public List<WebsiteAudit> WebsiteAudits { get; set; } = [];
}

public sealed class ContactEvent
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;
    public string Note { get; set; } = "";
}

public sealed class WebsiteAudit
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateTime CheckedUtc { get; set; } = DateTime.UtcNow;
    public int? HttpStatus { get; set; }
    public bool Https { get; set; }
    public bool HasTitle { get; set; }
    public bool HasDescription { get; set; }
    public bool HasH1 { get; set; }
    public bool HasViewport { get; set; }
    public int Score { get; set; }
    public string Summary { get; set; } = "";
}

public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<ContactEvent> ContactEvents => Set<ContactEvent>();
    public DbSet<WebsiteAudit> WebsiteAudits => Set<WebsiteAudit>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>().Property(x => x.Status).HasConversion<string>();
        modelBuilder.Entity<Customer>().HasIndex(x => x.CreatedUtc);
        modelBuilder.Entity<Customer>().HasIndex(x => x.DuplicateKey).IsUnique();
        modelBuilder.Entity<ContactEvent>().HasOne<Customer>().WithMany(x => x.ContactHistory).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<WebsiteAudit>().HasOne<Customer>().WithMany(x => x.WebsiteAudits).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
    }
}
