namespace InformadoRSS.Templates;

/// <summary>Discord's message limits, applied to every rendered message so it can be sent as is.</summary>
public static class MessageLimits
{
    public const int Content = 2000;
    public const int EmbedTitle = 256;
    public const int EmbedDescription = 4096;
    public const int EmbedFooter = 2048;
    public const int EmbedAuthor = 256;

    /// <summary>Combined length of the embed title, description, footer and author.</summary>
    public const int EmbedTotal = 6000;

    public const char Ellipsis = '…';

    private const string TrailingPunctuation = ",;:-";
    private const string SentenceEnd = ".!?…";

    /// <summary>
    /// Cuts <paramref name="text"/> to at most <paramref name="maxLength"/> UTF-16 units, ending in an ellipsis,
    /// without splitting a surrogate pair. Counting UTF-16 units is never more lenient than Discord's own count.
    /// </summary>
    public static string Truncate(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);

        if (text.Length <= maxLength)
        {
            return text;
        }

        var keep = maxLength - 1;
        if (keep > 0 && char.IsHighSurrogate(text[keep - 1]))
        {
            keep--;
        }

        return string.Concat(text.AsSpan(0, keep).TrimEnd(), Ellipsis.ToString());
    }

    /// <summary>
    /// Like <see cref="Truncate"/>, but ends at the last whole word that fits: after a full sentence as is, otherwise
    /// with an ellipsis and without the comma or colon before it. Falls back to <see cref="Truncate"/> when that would
    /// keep less than half of <paramref name="maxLength"/>, as with a very long word or URL.
    /// </summary>
    public static string TruncateAtWord(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);

        if (text.Length <= maxLength)
        {
            return text;
        }

        var keep = maxLength - 1;
        var cut = keep;
        while (cut > 0 && !char.IsWhiteSpace(text[cut]))
        {
            cut--;
        }

        var kept = text.AsSpan(0, cut).TrimEnd();
        if (kept.Length > 0 && kept.Length >= keep / 2 && SentenceEnd.Contains(kept[^1]))
        {
            return kept.ToString();
        }

        kept = kept.TrimEnd(TrailingPunctuation).TrimEnd();
        return kept.Length == 0 || kept.Length < keep / 2
            ? Truncate(text, maxLength)
            : string.Concat(kept, Ellipsis.ToString());
    }
}
