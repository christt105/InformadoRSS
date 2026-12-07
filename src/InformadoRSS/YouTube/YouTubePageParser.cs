using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InformadoRSS.YouTube;

/// <summary>Extracts the channel id and name from a YouTube channel or watch page.</summary>
public static partial class YouTubePageParser
{
    private const int RegexTimeoutMs = 2000;

    /// <summary>Finds the channel in the HTML of a page, or returns <c>null</c> when no channel id is present.</summary>
    public static YouTubeChannel? Parse(string html)
    {
        var tags = Tags(html);
        var id = FromTags(tags) ?? FromJson(html);
        return id is null ? null : new YouTubeChannel(id, Title(html, tags));
    }

    /// <summary>True when the page is the EU consent interstitial instead of the requested page.</summary>
    public static bool IsConsentPage(string html) =>
        html.Contains("action=\"https://consent.youtube.com", StringComparison.Ordinal)
        || html.Contains("consent.youtube.com/save", StringComparison.Ordinal);

    private static string? FromTags(List<Dictionary<string, string>> tags)
    {
        foreach (var tag in tags)
        {
            if (tag.TryGetValue("rel", out var rel) && rel == "canonical" && tag.TryGetValue("href", out var href))
            {
                var match = CanonicalChannel().Match(href);
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
            }
        }

        foreach (var tag in tags)
        {
            if (tag.TryGetValue("itemprop", out var prop) && prop is "identifier" or "channelId"
                && tag.TryGetValue("content", out var content) && YouTubeInputParser.IsChannelId(content))
            {
                return content;
            }
        }

        return null;
    }

    private static string? FromJson(string html)
    {
        string[] keys = ["externalId", "externalChannelId", "channelId", "browseId"];
        foreach (var key in keys)
        {
            foreach (Match match in JsonId().Matches(html))
            {
                if (match.Groups[1].Value == key)
                {
                    return match.Groups[2].Value;
                }
            }
        }

        return null;
    }

    private static string? Title(string html, List<Dictionary<string, string>> tags)
    {
        var owner = OwnerName().Match(html);
        if (owner.Success && Unescape(owner.Groups[1].Value) is { Length: > 0 } name)
        {
            return name;
        }

        foreach (var tag in tags)
        {
            if (tag.TryGetValue("itemprop", out var prop) && prop == "name" && tag.TryGetValue("content", out var content)
                && tag.ContainsKey("__link") && content.Length > 0)
            {
                return content;
            }
        }

        foreach (var tag in tags)
        {
            if (tag.TryGetValue("property", out var prop) && prop == "og:title" && tag.TryGetValue("content", out var content)
                && content.Length > 0)
            {
                return content;
            }
        }

        return null;
    }

    private static List<Dictionary<string, string>> Tags(string html)
    {
        var list = new List<Dictionary<string, string>>();
        foreach (Match tag in MetaOrLink().Matches(html))
        {
            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match attribute in Attribute().Matches(tag.Value))
            {
                attributes.TryAdd(attribute.Groups[1].Value, WebUtility.HtmlDecode(attribute.Groups[2].Value));
            }

            if (tag.Value.StartsWith("<link", StringComparison.OrdinalIgnoreCase))
            {
                attributes["__link"] = string.Empty;
            }

            list.Add(attributes);
        }

        return list;
    }

    private static string? Unescape(string jsonString)
    {
        try
        {
            using var document = JsonDocument.Parse($"\"{jsonString}\"");
            return document.RootElement.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("""<(?:meta|link)\s[^<>]*>""", RegexOptions.IgnoreCase, RegexTimeoutMs)]
    private static partial Regex MetaOrLink();

    [GeneratedRegex(@"\b(itemprop|property|rel|content|href)\s*=\s*""([^""]*)""", RegexOptions.IgnoreCase, RegexTimeoutMs)]
    private static partial Regex Attribute();

    [GeneratedRegex("""/channel/(UC[0-9A-Za-z_-]{22})(?![0-9A-Za-z_-])""", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex CanonicalChannel();

    [GeneratedRegex(@"""(externalId|externalChannelId|channelId|browseId)""\s*:\s*""(UC[0-9A-Za-z_-]{22})""", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex JsonId();

    [GeneratedRegex(@"""ownerChannelName""\s*:\s*""((?:[^""\\]|\\.)*)""", RegexOptions.None, RegexTimeoutMs)]
    private static partial Regex OwnerName();
}
