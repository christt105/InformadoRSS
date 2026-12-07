namespace InformadoRSS.Core;

/// <summary>
/// What the page an item links to says about itself in its HTML head (Open Graph, Twitter card and plain meta tags),
/// the same data chat apps use to unfurl a link. Every value is optional.
/// </summary>
/// <param name="Title"><c>og:title</c>, else <c>twitter:title</c>, else the <c>title</c> element.</param>
/// <param name="Description"><c>og:description</c>, else <c>twitter:description</c>, else <c>meta name="description"</c>.</param>
/// <param name="ImageUrl">Absolute http(s) URL of <c>og:image</c>, else <c>twitter:image</c>.</param>
/// <param name="SiteName"><c>og:site_name</c>.</param>
public sealed record PageMetadata(string? Title, string? Description, string? ImageUrl, string? SiteName)
{
    /// <summary>A page without metadata, or one that could not be read.</summary>
    public static PageMetadata Empty { get; } = new(null, null, null, null);
}
