using InformadoRSS.Core;
using InformadoRSS.Pages;
using InformadoRSS.Tests.Scheduling;

namespace InformadoRSS.Tests.Pages;

public sealed class PageMetadataCacheTests
{
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task DropsTheOldestPagesBeyondTheLimit()
    {
        var cache = new PageMetadataCache(new PageMetadataOptions { MaxCacheEntries = 2 }, _time);
        var reads = 0;
        Task<PageMetadata?> Read(string url)
        {
            reads++;
            return Task.FromResult<PageMetadata?>(new PageMetadata(url, null, null, null));
        }

        foreach (var url in new[] { "a", "b", "c" })
        {
            await cache.GetOrAdd(url, Read);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        await cache.GetOrAdd("c", Read);
        await cache.GetOrAdd("b", Read);
        await cache.GetOrAdd("a", Read);

        Assert.Equal(4, reads);
    }

    [Fact]
    public async Task FaultedReadIsKeptOnlyForTheFailureDuration()
    {
        var cache = new PageMetadataCache(new PageMetadataOptions(), _time);
        var reads = 0;
        Task<PageMetadata?> Read(string url)
        {
            reads++;
            return Task.FromException<PageMetadata?>(new InvalidOperationException("broken"));
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetOrAdd("a", Read));
        _time.Advance(TimeSpan.FromMinutes(10));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetOrAdd("a", Read));

        Assert.Equal(2, reads);
    }
}
