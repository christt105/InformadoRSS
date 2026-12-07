using InformadoRSS.Core;

namespace InformadoRSS.Preview;

/// <summary>The items of a feed as read for a preview.</summary>
/// <param name="Items">The items, newest first, with the feed's identity pattern applied to their ids.</param>
/// <param name="FetchedAt">When the feed was read.</param>
public sealed record PreviewItems(IReadOnlyList<FeedItem> Items, DateTimeOffset FetchedAt);
