using System.Buffers;
using System.Net;
using System.Text;

namespace InformadoRSS.Sources;

/// <summary>Dependency-free conversion of feed HTML into readable plain text.</summary>
public static class HtmlText
{
    private const char ZeroWidthJoiner = '\u200D';

    private static readonly SearchValues<char> InvisibleCharacters = SearchValues.Create(
        "\u00AD\u034F\u061C\u115F\u1160\u17B4\u17B5\u180E\u200B\u200C\u200D\u200E\u200F"
        + "\u202A\u202B\u202C\u202D\u202E\u2060\u2061\u2062\u2063\u2064\u2066\u2067\u2068\u2069"
        + "\u206A\u206B\u206C\u206D\u206E\u206F\u3164\uFEFF\uFFA0");

    private static readonly HashSet<string> LineBreakTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "article", "aside", "br", "dd", "div", "dl", "dt", "figcaption", "figure", "footer",
        "header", "li", "main", "nav", "section", "tbody", "td", "th", "thead", "tr",
    };

    private static readonly HashSet<string> ParagraphTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "blockquote", "h1", "h2", "h3", "h4", "h5", "h6", "hr", "ol", "p", "pre", "table", "ul",
    };

    private static readonly HashSet<string> SkippedContentTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "head", "noscript", "script", "style", "template", "title",
    };

    /// <summary>
    /// Removes tags, comments and the content of non-visible elements (<c>script</c>, <c>style</c>, <c>head</c>...),
    /// decodes entities, removes invisible characters (see <see cref="RemoveInvisible"/>), collapses whitespace, and
    /// turns block-level elements into line breaks.
    /// </summary>
    public static string ToPlainText(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var text = new StringBuilder(html.Length);
        var segment = new StringBuilder();
        var i = 0;

        while (i < html.Length)
        {
            var c = html[i];
            if (c != '<' || i + 1 >= html.Length || !IsMarkupStart(html[i + 1]))
            {
                segment.Append(c);
                i++;
                continue;
            }

            FlushSegment(text, segment);

            if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                var end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = end < 0 ? html.Length : end + 3;
                continue;
            }

            var tagEnd = FindTagEnd(html, i + 1);
            var (name, closing) = ReadTagName(html, i + 1, tagEnd);
            i = tagEnd < 0 ? html.Length : tagEnd + 1;

            if (name.Length == 0)
            {
                continue;
            }

            if (!closing && SkippedContentTags.Contains(name))
            {
                i = SkipElementContent(html, i, name);
                continue;
            }

            if (ParagraphTags.Contains(name))
            {
                EnsureTrailingNewlines(text, 2);
            }
            else if (LineBreakTags.Contains(name))
            {
                EnsureTrailingNewlines(text, 1);
            }
        }

        FlushSegment(text, segment);
        return NormalizeLines(text.ToString());
    }

    /// <summary>
    /// Removes invisible characters, collapses runs of spaces and tabs, trims every line and keeps at most one empty
    /// line in a row.
    /// </summary>
    public static string NormalizeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in RemoveInvisible(text).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'))
        {
            if (c == '\n')
            {
                builder.Append('\n');
                pendingSpace = false;
            }
            else if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
            }
            else
            {
                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }

                builder.Append(c);
            }
        }

        return NormalizeLines(builder.ToString());
    }

    /// <summary>
    /// Removes characters that take no space on screen: zero-width spaces, non-joiners and word joiners, soft hyphens,
    /// the combining grapheme joiner, byte order marks, bidirectional marks and Hangul fillers. A zero-width joiner is
    /// kept between two visible characters, where it builds emoji sequences.
    /// </summary>
    public static string RemoveInvisible(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!text.AsSpan().ContainsAny(InvisibleCharacters))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == ZeroWidthJoiner ? !JoinsVisibleCharacters(text, i) : InvisibleCharacters.Contains(c))
            {
                continue;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    /// <summary>Escapes plain text so it can be embedded in HTML, turning line breaks into <c>&lt;br&gt;</c>.</summary>
    public static string FromPlainText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var builder = new StringBuilder(text.Length + 16);
        foreach (var c in text.Replace("\r\n", "\n", StringComparison.Ordinal))
        {
            builder.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\n' => "<br>",
                _ => c.ToString(),
            });
        }

        return builder.ToString();
    }

    private static bool JoinsVisibleCharacters(string text, int index) =>
        index > 0 && index + 1 < text.Length && IsVisible(text[index - 1]) && IsVisible(text[index + 1]);

    private static bool IsVisible(char c) => !char.IsWhiteSpace(c) && c != ZeroWidthJoiner && !InvisibleCharacters.Contains(c);

    internal static bool HidesContent(string tagName) => SkippedContentTags.Contains(tagName);

    internal static bool IsMarkupStart(char c) => char.IsAsciiLetter(c) || c is '/' or '!' or '?';

    private static void FlushSegment(StringBuilder text, StringBuilder segment)
    {
        if (segment.Length == 0)
        {
            return;
        }

        var decoded = RemoveInvisible(WebUtility.HtmlDecode(segment.ToString()));
        segment.Clear();

        var pendingSpace = text.Length > 0 && text[^1] == ' ';
        foreach (var c in decoded)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace && text.Length > 0 && text[^1] is not (' ' or '\n'))
            {
                text.Append(' ');
            }

            pendingSpace = false;
            text.Append(c);
        }

        if (pendingSpace && text.Length > 0 && text[^1] is not (' ' or '\n'))
        {
            text.Append(' ');
        }
    }

    private static void EnsureTrailingNewlines(StringBuilder text, int count)
    {
        while (text.Length > 0 && text[^1] == ' ')
        {
            text.Length--;
        }

        var existing = 0;
        while (existing < text.Length && text[text.Length - 1 - existing] == '\n')
        {
            existing++;
        }

        text.Append('\n', Math.Max(0, count - existing));
    }

    internal static int FindTagEnd(string html, int start)
    {
        var quote = '\0';
        for (var i = start; i < html.Length; i++)
        {
            var c = html[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return i;
            }
        }

        return -1;
    }

    internal static (string Name, bool Closing) ReadTagName(string html, int start, int end)
    {
        var limit = end < 0 ? html.Length : end;
        var closing = start < limit && html[start] == '/';
        var i = closing ? start + 1 : start;
        var nameStart = i;
        while (i < limit && (char.IsAsciiLetterOrDigit(html[i]) || html[i] is '-' or ':'))
        {
            i++;
        }

        return (html[nameStart..i], closing);
    }

    internal static int SkipElementContent(string html, int start, string name)
    {
        var closingTag = "</" + name;
        var i = start;
        while (true)
        {
            var close = html.IndexOf(closingTag, i, StringComparison.OrdinalIgnoreCase);
            if (close < 0)
            {
                return html.Length;
            }

            var after = close + closingTag.Length;
            if (after >= html.Length || !char.IsAsciiLetterOrDigit(html[after]))
            {
                var end = html.IndexOf('>', after);
                return end < 0 ? html.Length : end + 1;
            }

            i = after;
        }
    }

    private static string NormalizeLines(string text)
    {
        var builder = new StringBuilder(text.Length);
        var emptyLines = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                emptyLines++;
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(emptyLines > 0 ? "\n\n" : "\n");
            }

            builder.Append(line);
            emptyLines = 0;
        }

        return LatinComposition.Compose(builder.ToString());
    }
}
