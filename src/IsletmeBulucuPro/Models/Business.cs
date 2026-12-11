using Microsoft.EntityFrameworkCore;
namespace IsletmeBulucuPro.Models;

public sealed class Business
{
    public int Id { get; set; }
    public string PlaceId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Address { get; set; } = "";
    public string? Phone { get; set; }
    public string? Website { get; set; }
    public double? Rating { get; set; }
    public int? ReviewCount { get; set; }
    public bool IsDemo { get; set; }
    public string SourceId { get; set; } = "";
    public string SourceName { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? SourceUrl { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string WebsiteInformation => string.IsNullOrWhiteSpace(Website) ? "Bilgi yok" : "Kayıtlı";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int LeadScore => IsletmeBulucuPro.Services.LeadScorer.Score(this);
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int SourceCount { get; set; } = 1;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int Confidence => IsletmeBulucuPro.Services.DataConfidence.Score(this);
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string ConfidenceText => $"{Confidence} · {IsletmeBulucuPro.Services.DataConfidence.Label(Confidence)}";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTime AddedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Business> Businesses => Set<Business>();
    protected override void OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Business>().HasIndex(x => x.PlaceId).IsUnique();
        modelBuilder.Entity<Business>().Property(x => x.Name).HasMaxLength(300);
    }
}
