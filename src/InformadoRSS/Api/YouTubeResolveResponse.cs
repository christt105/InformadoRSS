namespace InformadoRSS.Api;

/// <summary>Result of <c>POST /api/youtube/resolve</c>.</summary>
/// <param name="ChannelId">The <c>UC...</c> channel id.</param>
/// <param name="Title">The channel name, or <c>null</c> when the input was a bare channel id.</param>
/// <param name="FeedUrl">The channel's Atom feed, ready to be added as a feed.</param>
public sealed record YouTubeResolveResponse(string ChannelId, string? Title, string FeedUrl);
