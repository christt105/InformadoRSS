namespace InformadoRSS.Sinks.Discord;

/// <summary>Body of <c>POST /api/discord/channels/{channelId}/test-message</c>.</summary>
/// <param name="TemplateJson">A route template as stored (see <c>TemplateJson</c>); <see langword="null"/> for the default.</param>
/// <param name="FeedId">With <paramref name="ItemId"/>, renders that item of the feed instead of a fixed test item.</param>
/// <param name="ItemId">The id of a current item of the feed, as returned by the route preview.</param>
public sealed record DiscordTestMessageRequest(string? TemplateJson = null, long? FeedId = null, string? ItemId = null);
