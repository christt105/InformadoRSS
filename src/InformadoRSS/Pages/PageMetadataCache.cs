using InformadoRSS.Core;

namespace InformadoRSS.Pages;

/// <summary>
/// In-memory cache of page reads by URL, shared by the scheduler and the API so a page is read once for every route and
/// preview that needs it. A read in progress is shared too. Metadata is kept for
/// <see cref="PageMetadataOptions.CacheDuration"/>, a failed read (<c>null</c>) for
/// <see cref="PageMetadataOptions.FailureCacheDuration"/>, and at most <see cref="PageMetadataOptions.MaxCacheEntries"/>
/// pages, dropping the oldest first.
/// </summary>
public sealed class PageMetadataCache(PageMetadataOptions options, TimeProvider timeProvider)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, (Task<PageMetadata?> Read, DateTimeOffset StartedAt)> _entries = new(StringComparer.Ordinal);

    /// <summary>Returns the cached read of <paramref name="url"/>, or starts <paramref name="read"/> and caches it.</summary>
    public Task<PageMetadata?> GetOrAdd(string url, Func<string, Task<PageMetadata?>> read)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(read);

        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_entries.TryGetValue(url, out var entry) && !IsExpired(entry, now))
            {
                return entry.Read;
            }

            var task = read(url);
            _entries[url] = (task, now);
            Trim(now);
            return task;
        }
    }

    private bool IsExpired((Task<PageMetadata?> Read, DateTimeOffset StartedAt) entry, DateTimeOffset now)
    {
        if (!entry.Read.IsCompleted)
        {
            return false;
        }

        var failed = !entry.Read.IsCompletedSuccessfully || entry.Read.Result is null;
        return now - entry.StartedAt >= (failed ? options.FailureCacheDuration : options.CacheDuration);
    }

    private void Trim(DateTimeOffset now)
    {
        if (_entries.Count <= options.MaxCacheEntries)
        {
            return;
        }

        foreach (var expired in _entries.Where(entry => IsExpired(entry.Value, now)).Select(entry => entry.Key).ToList())
        {
            _entries.Remove(expired);
        }

        var excess = _entries.Count - options.MaxCacheEntries;
        if (excess <= 0)
        {
            return;
        }

        foreach (var oldest in _entries.OrderBy(entry => entry.Value.StartedAt).Take(excess).Select(entry => entry.Key).ToList())
        {
            _entries.Remove(oldest);
        }
    }
}
