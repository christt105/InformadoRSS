using InformadoRSS.Preview;
using InformadoRSS.Storage;
using InformadoRSS.Tests.Scheduling;

namespace InformadoRSS.Tests.Preview;

public sealed class PreviewItemCacheTests
{
    private static readonly ManualTimeProvider Time = new(PipelineHarness.Start);

    private static Feed Feed(long id = 1, string url = "https://example.com/feed.xml", string? pattern = null) =>
        new(id, new FeedSettings(new Uri(url), "Feed", TimeSpan.FromMinutes(10), pattern), new FeedHealth(0, null, null, null), new FeedValidators(null, null));

    [Fact]
    public void ItemsAreKeptForTheLifetime()
    {
        var time = new ManualTimeProvider(PipelineHarness.Start);
        var cache = new PreviewItemCache(time);
        var items = new PreviewItems([PipelineHarness.Item("a")], time.GetUtcNow());

        cache.Set(Feed(), items);
        time.Advance(PreviewItemCache.Lifetime - TimeSpan.FromSeconds(1));
        Assert.Same(items, cache.Get(Feed()));

        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(cache.Get(Feed()));
    }

    [Fact]
    public void ItemsAreIgnoredOnceTheFeedChanges()
    {
        var cache = new PreviewItemCache(Time);
        cache.Set(Feed(), new PreviewItems([PipelineHarness.Item("a")], Time.GetUtcNow()));

        Assert.Null(cache.Get(Feed(url: "https://example.com/other.xml")));
        Assert.Null(cache.Get(Feed(pattern: "\\d+")));
        Assert.Null(cache.Get(Feed(id: 2)));
        Assert.NotNull(cache.Get(Feed()));
    }
}
