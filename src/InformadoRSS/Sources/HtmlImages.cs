using System.Buffers;
using System.Globalization;
using System.Net;

namespace InformadoRSS.Sources;

/// <summary>Dependency-free extraction of the images shown by feed HTML.</summary>
public static class HtmlImages
{
    /// <summary>Most images returned for one document.</summary>
    public const int MaxImages = 10;

    /// <summary>Images declaring a width or height below this many pixels are treated as icons or tracking pixels.</summary>
    public const int MinSize = 48;

    private static readonly HashSet<string> TrackerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "1x1", "beacon", "blank", "clear", "open", "pixel", "spacer", "track", "tracking", "transparent",
    };

    private static readonly HashSet<string> TrackerExtensions = new(StringComparer.OrdinalIgnoreCase) { "", ".gif", ".png" };

    private static readonly SearchValues<char> AttributeNameEnd = SearchValues.Create(" \t\r\n\f=/");

    /// <summary>
    /// Returns the absolute http(s) URLs of the <c>img</c> elements of <paramref name="html"/>, in document order and
    /// without duplicates, up to <see cref="MaxImages"/>. Leaves out inline <c>data:</c> images, images hidden with
    /// <c>display:none</c>, images declaring a width or height below <see cref="MinSize"/>, and files named like
    /// tracking pixels (<c>pixel.gif</c>, <c>spacer.gif</c>, <c>open</c>...). Uses <c>data-src</c> when <c>src</c> is
    /// missing or inline, as lazy-loading pages do.
    /// </summary>
    /// <param name="baseUri">Address relative image URLs are resolved against.</param>
    public static IReadOnlyList<string> Extract(string html, Uri? baseUri)
    {
        ArgumentNullException.ThrowIfNull(html);

        List<string> images = [];
        var i = 0;
        while (images.Count < MaxImages)
        {
            var start = html.IndexOf('<', i);
            if (start < 0 || start + 1 >= html.Length)
            {
                break;
            }

            if (!HtmlText.IsMarkupStart(html[start + 1]))
            {
                i = start + 1;
                continue;
            }

            if (string.CompareOrdinal(html, start, "<!--", 0, 4) == 0)
            {
                var commentEnd = html.IndexOf("-->", start + 4, StringComparison.Ordinal);
                i = commentEnd < 0 ? html.Length : commentEnd + 3;
                continue;
            }

            var tagEnd = HtmlText.FindTagEnd(html, start + 1);
            if (tagEnd < 0)
            {
                break;
            }

            var (name, closing) = HtmlText.ReadTagName(html, start + 1, tagEnd);
            i = tagEnd + 1;
            if (closing || name.Length == 0)
            {
                continue;
            }

            if (HtmlText.HidesContent(name))
            {
                i = HtmlText.SkipElementContent(html, i, name);
                continue;
            }

            if (name.Equals("img", StringComparison.OrdinalIgnoreCase)
                && ImageUrl(ReadAttributes(html, start + 1 + name.Length, tagEnd), baseUri) is { } url
                && !images.Contains(url, StringComparer.Ordinal))
            {
                images.Add(url);
            }
        }

        return images;
    }

    private static string? ImageUrl(Dictionary<string, string> attributes, Uri? baseUri)
    {
        if (IsSmall(attributes, "width") || IsSmall(attributes, "height") || IsHidden(attributes))
        {
            return null;
        }

        var source = attributes.GetValueOrDefault("src")?.Trim();
        if (string.IsNullOrEmpty(source) || source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            source = attributes.GetValueOrDefault("data-src")?.Trim();
        }

        if (string.IsNullOrEmpty(source) || !TryResolve(source, baseUri, out var uri) || IsTrackerName(uri))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    private static bool IsSmall(Dictionary<string, string> attributes, string name)
    {
        if (!attributes.TryGetValue(name, out var value))
        {
            return false;
        }

        var text = value.Trim();
        if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^2].TrimEnd();
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size < MinSize;
    }

    private static bool IsHidden(Dictionary<string, string> attributes) =>
        attributes.TryGetValue("style", out var style)
        && style.Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.OrdinalIgnoreCase);

    private static bool TryResolve(string source, Uri? baseUri, out Uri uri)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out uri!) || uri.Scheme == Uri.UriSchemeFile)
        {
            if (baseUri is null || !Uri.TryCreate(baseUri, source, out uri!))
            {
                return false;
            }
        }

        return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
    }

    private static bool IsTrackerName(Uri uri)
    {
        var fileName = Path.GetFileName(uri.AbsolutePath);
        return TrackerNames.Contains(Path.GetFileNameWithoutExtension(fileName))
            && TrackerExtensions.Contains(Path.GetExtension(fileName));
    }

    private static Dictionary<string, string> ReadAttributes(string html, int start, int end)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var i = start;
        while (i < end)
        {
            if (char.IsWhiteSpace(html[i]) || html[i] == '/')
            {
                i++;
                continue;
            }

            var nameLength = html.AsSpan(i, end - i).IndexOfAny(AttributeNameEnd);
            var nameEnd = nameLength < 0 ? end : i + nameLength;
            if (nameEnd == i)
            {
                i++;
                continue;
            }

            var name = html[i..nameEnd];
            i = SkipWhitespace(html, nameEnd, end);

            var value = string.Empty;
            if (i < end && html[i] == '=')
            {
                i = SkipWhitespace(html, i + 1, end);
                if (i < end && html[i] is '"' or '\'')
                {
                    var close = html.IndexOf(html[i], i + 1, end - i - 1);
                    var valueEnd = close < 0 ? end : close;
                    value = html[(i + 1)..valueEnd];
                    i = valueEnd + 1;
                }
                else
                {
                    var valueStart = i;
                    while (i < end && !char.IsWhiteSpace(html[i]))
                    {
                        i++;
                    }

                    value = html[valueStart..i];
                }
            }

            attributes.TryAdd(name, WebUtility.HtmlDecode(value));
        }

        return attributes;
    }

    private static int SkipWhitespace(string html, int start, int end)
    {
        var i = start;
        while (i < end && char.IsWhiteSpace(html[i]))
        {
            i++;
        }

        return i;
    }
}
