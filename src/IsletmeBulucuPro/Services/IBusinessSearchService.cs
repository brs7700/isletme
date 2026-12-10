using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record BusinessSearchQuery(string Text, string? Region = null);
public interface IBusinessSearchService
{
    Task<IReadOnlyList<Business>> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken);
}

public sealed class DemoBusinessSearchService : IBusinessSearchService
{
    public Task<IReadOnlyList<Business>> SearchAsync(BusinessSearchQuery query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<Business> results = string.IsNullOrWhiteSpace(query.Text) ? [] :
        [new Business { PlaceId = "DEMO-" + Guid.NewGuid().ToString("N"), Name = $"Örnek {query.Text}", Category = "Demo sonuç", Address = query.Region ?? "Türkiye", IsDemo = true }];
        return Task.FromResult(results);
    }
}
