namespace InformadoRSS.Pages;

/// <summary>Limits applied by <see cref="PageMetadataReader"/> to every page it reads.</summary>
public sealed class PageMetadataOptions
{
    /// <summary>Maximum time for the whole request, including reading the head of the page.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Reading stops after this many bytes when the page has not closed its head yet.</summary>
    public int MaxBytes { get; init; } = 512 * 1024;

    /// <summary>How long the metadata of a page that was read is reused.</summary>
    public TimeSpan CacheDuration { get; init; } = TimeSpan.FromHours(1);

    /// <summary>How long a page that could not be read is not asked for again.</summary>
    public TimeSpan FailureCacheDuration { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Most pages kept in the cache; the oldest are dropped first.</summary>
    public int MaxCacheEntries { get; init; } = 512;
}
