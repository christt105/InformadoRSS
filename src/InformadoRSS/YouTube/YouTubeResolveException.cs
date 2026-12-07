namespace InformadoRSS.YouTube;

/// <summary>The input could not be resolved to a channel. <see cref="Exception.Message"/> is safe to show to the user.</summary>
public sealed class YouTubeResolveException(string message, bool notFound = false) : Exception(message)
{
    /// <summary>True when YouTube answered but the channel or video does not exist.</summary>
    public bool NotFound { get; } = notFound;
}
