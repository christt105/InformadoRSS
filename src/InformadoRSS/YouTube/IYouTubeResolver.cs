namespace InformadoRSS.YouTube;

/// <summary>Turns what a user pastes (a handle, channel or video URL) into a channel and its feed URL.</summary>
public interface IYouTubeResolver
{
    /// <exception cref="YouTubeResolveException">The input is not recognised or the channel could not be found.</exception>
    Task<YouTubeChannel> ResolveAsync(string input, CancellationToken cancellationToken);
}
