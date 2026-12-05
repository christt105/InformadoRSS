namespace InformadoRSS.YouTube;

/// <summary>A resolved YouTube channel.</summary>
/// <param name="ChannelId">The <c>UC...</c> channel id.</param>
/// <param name="Title">The channel name, or <c>null</c> when it was not found (always for a bare channel id).</param>
public sealed record YouTubeChannel(string ChannelId, string? Title)
{
    /// <summary>The channel's Atom feed.</summary>
    public string FeedUrl => YouTubeInputParser.FeedUrl(ChannelId);
}
