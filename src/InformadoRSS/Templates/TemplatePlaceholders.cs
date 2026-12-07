using System.Globalization;
using System.Text;
using InformadoRSS.Core;
using InformadoRSS.Sources;

namespace InformadoRSS.Templates;

/// <summary>
/// Expands <c>{{name}}</c> and <c>{{name:argument}}</c> tokens with values from a <see cref="FeedItem"/>. Names are
/// case-insensitive and may be surrounded by spaces. Unknown or missing values expand to an empty string; an unclosed
/// <c>{{</c> is kept as text.
/// </summary>
/// <remarks>
/// <c>{{description:N}}</c> and <c>{{intro:N}}</c> cut the text to at most N characters at a word boundary, ending in
/// an ellipsis. <c>{{intro}}</c> is the first paragraph of the description. <c>{{image}}</c> is the image the feed
/// declares for the item, or else the first image of its content; <c>{{image:N}}</c> is the N-th image of the content
/// (see <see cref="FeedItem.ContentImageUrls"/>). <c>{{feed}}</c> is the title of the feed. <c>{{page:description}}</c>,
/// <c>{{page:image}}</c>, <c>{{page:title}}</c> and <c>{{page:site}}</c> come from <see cref="FeedItem.Page"/>.
/// A token may list alternatives separated by <c>|</c>, such as <c>{{page:description|description:280}}</c>: it expands
/// to the first one that is not blank.
/// </remarks>
public static class TemplatePlaceholders
{
    private const string Open = "{{";
    private const string Close = "}}";
    private const string CategoryName = "category";
    private const string DescriptionName = "description";
    private const string IntroName = "intro";
    private const string ImageName = "image";
    private const string PageName = "page";
    private const char AlternativeSeparator = '|';
    private const string ParagraphBreak = "\n\n";

    /// <summary>Every supported token, for help texts and error messages.</summary>
    public static IReadOnlyList<string> Supported { get; } =
    [
        "{{title}}", "{{link}}", "{{author}}", "{{feed}}", "{{description}}", "{{description:<length>}}",
        "{{intro}}", "{{intro:<length>}}", "{{image}}", "{{image:<n>}}", "{{published}}", "{{category}}",
        "{{category:<domain>}}", "{{page:description}}", "{{page:image}}", "{{page:title}}", "{{page:site}}",
    ];

    private static readonly HashSet<string> PageFields = new(StringComparer.OrdinalIgnoreCase) { "description", "image", "title", "site" };

    private static readonly HashSet<string> SimpleNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "title", "link", "author", "feed", DescriptionName, IntroName, ImageName, "published", CategoryName,
    };

    public static string Expand(string template, FeedItem item)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(item);

        if (!template.Contains(Open, StringComparison.Ordinal))
        {
            return template;
        }

        var builder = new StringBuilder(template.Length + 64);
        var position = 0;
        foreach (var token in Tokens(template))
        {
            builder.Append(template, position, token.Start - position);
            builder.Append(Value(token, item));
            position = token.End;
        }

        builder.Append(template, position, template.Length - position);
        return builder.ToString();
    }

    /// <summary>Returns the tokens of <paramref name="template"/> that are not supported, as written.</summary>
    public static IReadOnlyList<string> FindUnknown(string template)
    {
        ArgumentNullException.ThrowIfNull(template);

        List<string> unknown = [];
        foreach (var token in Tokens(template))
        {
            if (!token.Alternatives.All(alternative => IsKnown(alternative.Name, alternative.Argument)))
            {
                unknown.Add(template[token.Start..token.End]);
            }
        }

        return unknown;
    }

    /// <summary>Whether <paramref name="text"/> contains at least one token, known or not.</summary>
    public static bool ContainsToken(string text) => Tokens(text).Any();

    /// <summary>Whether <paramref name="text"/> uses a <c>{{page:...}}</c> placeholder, so the item's page must be read.</summary>
    public static bool UsesPage(string? text) =>
        text is not null
        && Tokens(text).Any(token => token.Alternatives.Any(alternative =>
            string.Equals(alternative.Name, PageName, StringComparison.OrdinalIgnoreCase)));

    private static bool IsKnown(string name, string? argument)
    {
        if (argument is null)
        {
            return SimpleNames.Contains(name);
        }

        return name.ToLowerInvariant() switch
        {
            CategoryName => argument.Length > 0,
            DescriptionName or IntroName => TryParseCount(argument, MessageLimits.EmbedDescription, out _),
            ImageName => TryParseCount(argument, HtmlImages.MaxImages, out _),
            PageName => PageFields.Contains(argument),
            _ => false,
        };
    }

    private static bool TryParseCount(string argument, int max, out int count) =>
        int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1 && count <= max;

    private static string Shorten(string? text, string? argument)
    {
        if (text is null)
        {
            return string.Empty;
        }

        return argument is not null && TryParseCount(argument, MessageLimits.EmbedDescription, out var length)
            ? MessageLimits.TruncateAtWord(text, length)
            : text;
    }

    private static string? FirstParagraph(string? text)
    {
        var end = text?.IndexOf(ParagraphBreak, StringComparison.Ordinal) ?? -1;
        return end < 0 ? text : text![..end];
    }

    private static string Image(FeedItem item, string? argument)
    {
        if (argument is null)
        {
            return item.ImageUrl ?? (item.ContentImageUrls.Count > 0 ? item.ContentImageUrls[0] : string.Empty);
        }

        return TryParseCount(argument, HtmlImages.MaxImages, out var position) && position <= item.ContentImageUrls.Count
            ? item.ContentImageUrls[position - 1]
            : string.Empty;
    }

    private static string Page(PageMetadata? page, string field) =>
        field.ToLowerInvariant() switch
        {
            "description" => page?.Description,
            "image" => page?.ImageUrl,
            "title" => page?.Title,
            "site" => page?.SiteName,
            _ => null,
        } ?? string.Empty;

    private static string Value(Token token, FeedItem item)
    {
        var value = string.Empty;
        foreach (var (name, argument) in token.Alternatives)
        {
            value = Value(name, argument, item);
            if (!string.IsNullOrWhiteSpace(value))
            {
                break;
            }
        }

        return value;
    }

    private static string Value(string name, string? argument, FeedItem item)
    {
        if (!IsKnown(name, argument))
        {
            return string.Empty;
        }

        return name.ToLowerInvariant() switch
        {
            "title" => item.Title ?? string.Empty,
            "link" => item.Link ?? string.Empty,
            "author" => item.Author ?? string.Empty,
            "feed" => item.FeedTitle ?? string.Empty,
            DescriptionName => Shorten(item.DescriptionText, argument),
            IntroName => Shorten(FirstParagraph(item.DescriptionText), argument),
            ImageName => Image(item, argument),
            "published" => item.Published?.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)
                ?? string.Empty,
            CategoryName => string.Join(", ", item.Categories
                .Where(category => argument is null || string.Equals(category.Domain, argument, StringComparison.OrdinalIgnoreCase))
                .Select(category => category.Value)),
            PageName => Page(item.Page, argument!),
            _ => string.Empty,
        };
    }

    private static IEnumerable<Token> Tokens(string template)
    {
        var index = 0;
        while (true)
        {
            var start = template.IndexOf(Open, index, StringComparison.Ordinal);
            if (start < 0)
            {
                yield break;
            }

            var close = template.IndexOf(Close, start + Open.Length, StringComparison.Ordinal);
            if (close < 0)
            {
                yield break;
            }

            var nested = template.IndexOf(Open, start + Open.Length, close - start - Open.Length, StringComparison.Ordinal);
            if (nested >= 0)
            {
                index = nested;
                continue;
            }

            var alternatives = template[(start + Open.Length)..close]
                .Split(AlternativeSeparator)
                .Select(Alternative)
                .ToList();
            var end = close + Close.Length;
            yield return new Token(start, end, alternatives);
            index = end;
        }
    }

    private static (string Name, string? Argument) Alternative(string text)
    {
        var inner = text.Trim();
        var colon = inner.IndexOf(':', StringComparison.Ordinal);
        var name = colon < 0 ? inner : inner[..colon].TrimEnd();
        var argument = colon < 0 ? null : inner[(colon + 1)..].TrimStart();
        return (name, argument);
    }

    private readonly record struct Token(int Start, int End, IReadOnlyList<(string Name, string? Argument)> Alternatives);
}
