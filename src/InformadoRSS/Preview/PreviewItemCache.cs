using System.Collections.Concurrent;
using InformadoRSS.Storage;

namespace InformadoRSS.Preview;

/// <summary>
/// Keeps the items last read for each feed for <see cref="Lifetime"/>, so editing a template or a filter does not fetch
/// the feed again on every change. An entry is ignored once the feed's URL or identity pattern changes.
/// </summary>
public sealed class PreviewItemCache(TimeProvider time)
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<long, Entry> _entries = new();

    public PreviewItems? Get(Feed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        return _entries.TryGetValue(feed.Id, out var entry) && Matches(entry, feed) && !IsExpired(entry)
            ? entry.Items
            : null;
    }

    public void Set(Feed feed, PreviewItems items)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(items);

        foreach (var (id, entry) in _entries)
        {
            if (IsExpired(entry))
            {
                _entries.TryRemove(id, out _);
            }
        }

        _entries[feed.Id] = new Entry(feed.Settings.Url, feed.Settings.IdentityPattern, items);
    }

    private static bool Matches(Entry entry, Feed feed) =>
        entry.Url == feed.Settings.Url && string.Equals(entry.IdentityPattern, feed.Settings.IdentityPattern, StringComparison.Ordinal);

    private bool IsExpired(Entry entry) => time.GetUtcNow() - entry.Items.FetchedAt >= Lifetime;

    private sealed record Entry(Uri Url, string? IdentityPattern, PreviewItems Items);
}
