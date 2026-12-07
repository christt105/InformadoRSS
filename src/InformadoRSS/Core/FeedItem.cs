namespace InformadoRSS.Core;

/// <summary>A feed entry normalized from any source format. Filters and templates only work on this shape.</summary>
public sealed record FeedItem(
    string Id,
    string? Title,
    string? Link,
    string? DescriptionHtml,
    string? DescriptionText,
    string? Author,
    DateTimeOffset? Published,
    IReadOnlyList<FeedCategory> Categories,
    string? ImageUrl)
{
    /// <summary>
    /// Images of the item's HTML in document order, without duplicates, tracking pixels and icons. See
    /// <see cref="Sources.HtmlImages"/>.
    /// </summary>
    public IReadOnlyList<string> ContentImageUrls { get; init; } = [];

    /// <summary>Title the feed document declares for itself.</summary>
    public string? FeedTitle { get; init; }

    /// <summary>
    /// What the page at <see cref="Link"/> declares about itself, or <c>null</c> when it was not read. Only filled while
    /// rendering a template that uses it.
    /// </summary>
    public PageMetadata? Page { get; init; }
}
