using System.IO;
using System.Net;
using System.Net.Http;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class ApiAndQuotaTests
{
    [Fact]
    public void Monthly_limit_blocks_the_first_request_on_day_31()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var clock = new AdjustableClock(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
            var quota = new RequestQuota(path, clock);
            for (var day = 0; day < 30; day++)
            {
                clock.Now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero).AddDays(day);
                for (var request = 0; request < 30; request++) quota.Reserve();
            }
            clock.Now = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
            Assert.Throws<InvalidOperationException>(() => quota.Reserve());
            clock.Now = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
            quota.Reserve();
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Places_http_error_does_not_reveal_key_or_retry()
    {
        const string key = "sensitive-test-key";
        var calls = 0;
        var client = new HttpClient(new FakeHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        }));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var service = new GooglePlacesSearchService(client, () => key, new RequestQuota(path));
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => service.SearchAsync(new("İSTANBUL", "", "kafe", ""), CancellationToken.None));
            Assert.DoesNotContain(key, error.ToString());
            Assert.Equal(1, calls);
            Assert.Contains("\"Daily\":1", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    private sealed class AdjustableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
