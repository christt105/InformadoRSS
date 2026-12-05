using InformadoRSS.Filters;
using InformadoRSS.Templates;

namespace InformadoRSS.Api;

/// <summary>Result of <c>POST /api/routes/preview</c>.</summary>
/// <param name="FetchedAt">When the feed was read; the items may come from a read a few minutes old.</param>
/// <param name="MaxItemAgeSeconds">Items published longer ago than this are skipped by the scheduler.</param>
/// <param name="FilterErrors">Every problem found in the filter; when not empty no item has a filter verdict.</param>
/// <param name="TemplateErrors">Every problem found in the template; when not empty no item has a message.</param>
/// <param name="Items">The newest items of the feed, newest first.</param>
public sealed record RoutePreviewResponse(
    long FeedId,
    DateTimeOffset FetchedAt,
    long MaxItemAgeSeconds,
    IReadOnlyList<FilterError> FilterErrors,
    IReadOnlyList<TemplateError> TemplateErrors,
    IReadOnlyList<RoutePreviewItem> Items);
