using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using InformadoRSS.Core;
using InformadoRSS.Sources;

namespace InformadoRSS.Pages;

/// <summary>Dependency-free extraction of <see cref="PageMetadata"/> from the head of an HTML page.</summary>
public static partial class PageHeadParser
{
    private static readonly string[] TitleKeys = ["og:title", "twitter:title"];
    private static readonly string[] DescriptionKeys = ["og:description", "twitter:description", "description"];
    private static readonly string[] ImageKeys = ["og:image", "og:image:url", "og:image:secure_url", "twitter:image", "twitter:image:src"];
    private static readonly string[] SiteNameKeys = ["og:site_name"];

    /// <summary>
    /// Reads the meta tags and the title of <paramref name="html"/>, up to the end of its head. Values are HTML-decoded,
    /// without invisible characters and with whitespace collapsed; the image is resolved against
    /// <paramref name="pageUri"/> and kept only when it is an http(s) URL.
    /// </summary>
    /// <param name="pageUri">Address the page was finally read from, after redirects.</param>
    public static PageMetadata Parse(string html, Uri pageUri)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(pageUri);

        var headEnd = html.IndexOf("</head", StringComparison.OrdinalIgnoreCase);
        var head = headEnd < 0 ? html : html[..headEnd];
        head = IgnoredMarkupRegex().Replace(head, " ");

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match meta in MetaTagRegex().Matches(head))
        {
            string? key = null;
            string? content = null;
            foreach (Match attribute in AttributeRegex().Matches(meta.Value))
            {
                var name = attribute.Groups["name"].Value;
                var value = attribute.Groups["dq"].Success ? attribute.Groups["dq"].Value
                    : attribute.Groups["sq"].Success ? attribute.Groups["sq"].Value
                    : attribute.Groups["bare"].Value;
                if (name.Equals("content", StringComparison.OrdinalIgnoreCase))
                {
                    content = value;
                }
                else if (name.Equals("property", StringComparison.OrdinalIgnoreCase)
                    || (key is null && name.Equals("name", StringComparison.OrdinalIgnoreCase)))
                {
                    key = value.Trim();
                }
            }

            if (key is not null && Clean(content) is { } cleaned)
            {
                values.TryAdd(key, cleaned);
            }
        }

        var titleMatch = TitleRegex().Match(head);
        return new PageMetadata(
            First(values, TitleKeys) ?? (titleMatch.Success ? Clean(titleMatch.Groups["text"].Value) : null),
            First(values, DescriptionKeys),
            ImageKeys.Select(key => values.GetValueOrDefault(key)).Select(url => Resolve(url, pageUri)).FirstOrDefault(url => url is not null),
            First(values, SiteNameKeys));
    }

    private static string? First(Dictionary<string, string> values, string[] keys) =>
        keys.Select(key => values.GetValueOrDefault(key)).FirstOrDefault(value => value is not null);

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var decoded = HtmlText.RemoveInvisible(WebUtility.HtmlDecode(value));
        var builder = new StringBuilder(decoded.Length);
        foreach (var part in decoded.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(part);
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    private static string? Resolve(string? url, Uri pageUri)
    {
        if (url is null || !Uri.TryCreate(pageUri, url, out var uri))
        {
            return null;
        }

        return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp ? uri.AbsoluteUri : null;
    }

    [GeneratedRegex(@"<!--.*?-->|<script\b.*?</script\s*>|<style\b.*?</style\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex IgnoredMarkupRegex();

    [GeneratedRegex("""<meta\b(?:[^>"']|"[^"]*"|'[^']*')*>""", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTagRegex();

    [GeneratedRegex("""(?<name>[A-Za-z_:][-A-Za-z0-9_:.]*)\s*=\s*(?:"(?<dq>[^"]*)"|'(?<sq>[^']*)'|(?<bare>[^\s"'>]+))""")]
    private static partial Regex AttributeRegex();

    [GeneratedRegex(@"<title\b[^>]*>(?<text>.*?)</title\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
}
