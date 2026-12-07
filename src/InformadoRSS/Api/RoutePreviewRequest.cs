using System.Text.Json;

namespace InformadoRSS.Api;

/// <summary>Body of <c>POST /api/routes/preview</c>: the parts of a route that shape its messages, as edited and not saved.</summary>
/// <param name="FeedId">The feed whose current items are previewed.</param>
/// <param name="Filter">A filter tree as described by <c>FilterJson</c>; <see langword="null"/> lets every item through.</param>
/// <param name="Template">A message template as described by <c>TemplateJson</c>; <see langword="null"/> uses the default.</param>
/// <param name="Count">How many of the newest items to preview; <see cref="RoutePreviewEndpoints.DefaultCount"/> when absent.</param>
/// <param name="Refresh">Whether to fetch the feed again instead of using the items read a few minutes ago.</param>
public sealed record RoutePreviewRequest(
    long? FeedId,
    JsonElement? Filter = null,
    JsonElement? Template = null,
    int? Count = null,
    bool? Refresh = null);
