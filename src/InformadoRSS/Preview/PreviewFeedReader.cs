using InformadoRSS.Core;
using InformadoRSS.Scheduling;
using InformadoRSS.Sources;
using InformadoRSS.Storage;

namespace InformadoRSS.Preview;

/// <summary>
/// Reads the current items of a feed for previews and test messages. Items are fetched live, without cache validators
/// and without touching the feed's health or seen items, and kept in <see cref="PreviewItemCache"/> for a few minutes.
/// </summary>
public sealed class PreviewFeedReader(ISource source, PreviewItemCache cache, TimeProvider time)
{
    /// <param name="refresh">Whether to fetch the feed even when it was read a moment ago.</param>
    /// <returns>The items, or why the feed could not be read.</returns>
    public async Task<(PreviewItems? Items, string? Error)> ReadAsync(Feed feed, bool refresh, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(feed);

        if (!refresh && cache.Get(feed) is { } cached)
        {
            return (cached, null);
        }

        var result = await source.FetchAsync(new FeedDefinition(feed.Settings.Url), cancellationToken);
        if (result is not FeedFetched fetched)
        {
            return (null, result is FeedFetchFailed failed ? failed.Error.Message : "the server did not return the feed");
        }

        var items = ItemIdentity.Apply(fetched.Items, feed.Settings.IdentityPattern);
        var preview = new PreviewItems([.. FeedProcessor.OldestFirst(items).AsEnumerable().Reverse()], time.GetUtcNow());
        cache.Set(feed, preview);
        return (preview, null);
    }
}
