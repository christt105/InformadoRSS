using System.Web;

namespace InformadoRSS.YouTube;

/// <summary>Recognises the forms in which a YouTube channel or video is pasted.</summary>
public static class YouTubeInputParser
{
    private const string Origin = "https://www.youtube.com";

    private static readonly string[] VideoPathPrefixes = ["shorts", "live", "embed", "v"];

    /// <summary>The Atom feed URL of a channel id.</summary>
    public static string FeedUrl(string channelId) => $"{Origin}/feeds/videos.xml?channel_id={channelId}";

    /// <summary>True when <paramref name="value"/> is a <c>UC</c> channel id: 24 characters, URL-safe base64.</summary>
    public static bool IsChannelId(string value) =>
        value.Length == 24 && value.StartsWith("UC", StringComparison.Ordinal) && value.All(IsIdChar);

    /// <summary>Parses pasted text. Returns <c>null</c> when it is not a recognisable YouTube channel, handle or video.</summary>
    public static YouTubeTarget? Parse(string? input)
    {
        var text = input?.Trim();
        if (string.IsNullOrEmpty(text) || text.Any(char.IsWhiteSpace))
        {
            return null;
        }

        if (IsChannelId(text))
        {
            return new YouTubeTarget(YouTubeTargetKind.ChannelId, text);
        }

        if (text[0] == '@')
        {
            return Handle(text[1..]);
        }

        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        if (host == "youtu.be")
        {
            return segments.Length > 0 && IsVideoId(segments[0]) ? Video(segments[0]) : null;
        }

        if (host != "youtube.com" && !host.EndsWith(".youtube.com", StringComparison.Ordinal))
        {
            return null;
        }

        return segments.Length == 0 ? null : FromPath(uri, segments);
    }

    private static YouTubeTarget? FromPath(Uri uri, string[] segments)
    {
        var first = segments[0];
        if (first.StartsWith('@'))
        {
            return Handle(first[1..]);
        }

        switch (first.ToLowerInvariant())
        {
            case "channel":
                return segments.Length > 1 && IsChannelId(segments[1])
                    ? new YouTubeTarget(YouTubeTargetKind.ChannelId, segments[1])
                    : null;
            case "c" or "user":
                return segments.Length > 1 && IsName(segments[1])
                    ? new YouTubeTarget(YouTubeTargetKind.ChannelPage, $"{Origin}/{first.ToLowerInvariant()}/{Uri.EscapeDataString(segments[1])}")
                    : null;
            case "watch":
                var v = HttpUtility.ParseQueryString(uri.Query)["v"];
                return v is not null && IsVideoId(v) ? Video(v) : null;
        }

        return VideoPathPrefixes.Contains(first.ToLowerInvariant()) && segments.Length > 1 && IsVideoId(segments[1])
            ? Video(segments[1])
            : null;
    }

    private static YouTubeTarget? Handle(string handle) =>
        IsName(handle) ? new YouTubeTarget(YouTubeTargetKind.ChannelPage, $"{Origin}/@{Uri.EscapeDataString(handle)}") : null;

    private static YouTubeTarget Video(string id) => new(YouTubeTargetKind.Video, $"{Origin}/watch?v={id}");

    private static bool IsVideoId(string value) => value.Length is >= 6 and <= 20 && value.All(IsIdChar);

    private static bool IsName(string value) => value.Length is > 0 and <= 100 && value.All(c => !char.IsControl(c) && c is not ('/' or '?' or '#'));

    private static bool IsIdChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
}
