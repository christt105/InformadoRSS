namespace InformadoRSS.YouTube;

/// <summary>A parsed YouTube input: for <see cref="YouTubeTargetKind.ChannelId"/> the id itself, otherwise the page to fetch.</summary>
public sealed record YouTubeTarget(YouTubeTargetKind Kind, string Value);
