using InformadoRSS.Core;

namespace InformadoRSS.Api;

/// <summary>One feed item of a route preview.</summary>
/// <param name="TooOld">Whether the item is older than the scheduler's maximum item age, so it would be skipped.</param>
/// <param name="Passes">
/// Whether the filter lets the item through; <see langword="null"/> when the filter is not valid or timed out on the item.
/// </param>
/// <param name="FilterError">Why <paramref name="Passes"/> is unknown for this item, when the filter itself is valid.</param>
/// <param name="Message">The message as the route would send it, after limits and truncation; <see langword="null"/> when it could not be rendered.</param>
/// <param name="RenderError">Why the message could not be rendered, when the template itself is valid.</param>
public sealed record RoutePreviewItem(
    string Id,
    string? Title,
    string? Link,
    DateTimeOffset? Published,
    bool TooOld,
    bool? Passes,
    string? FilterError,
    RenderedMessage? Message,
    string? RenderError);
