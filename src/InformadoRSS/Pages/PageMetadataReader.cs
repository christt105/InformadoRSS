using System.Text;
using System.Text.RegularExpressions;
using InformadoRSS.Core;

namespace InformadoRSS.Pages;

/// <summary>
/// Reads <see cref="PageMetadata"/> over HTTP: follows redirects, reads only until the end of the head (or
/// <see cref="PageMetadataOptions.MaxBytes"/>) and gives up after <see cref="PageMetadataOptions.Timeout"/>. Reads are
/// shared through <see cref="PageMetadataCache"/> and are not cancelled when one caller stops waiting. A page that cannot
/// be read is logged as a warning and yields <see cref="PageMetadata.Empty"/>.
/// </summary>
public sealed partial class PageMetadataReader(
    HttpClient httpClient,
    PageMetadataOptions options,
    PageMetadataCache cache,
    ILogger<PageMetadataReader> logger) : IPageMetadataReader
{
    /// <summary>User-Agent sent with every request, shaped like a browser's so sites serve their regular page.</summary>
    public static string UserAgent { get; } =
        $"Mozilla/5.0 (compatible; InformadoRSS/{AppInfo.Version}; +https://github.com/christt105/InformadoRSS)";

    private const string AcceptHeader = "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5";
    private const int CharsetSniffBytes = 2048;

    public async Task<PageMetadata> ReadAsync(string url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return PageMetadata.Empty;
        }

        var metadata = await cache.GetOrAdd(uri.AbsoluteUri, _ => FetchAsync(uri)).WaitAsync(cancellationToken);
        return metadata ?? PageMetadata.Empty;
    }

    private async Task<PageMetadata?> FetchAsync(Uri uri)
    {
        using var timeout = new CancellationTokenSource(options.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", AcceptHeader);

            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return Fail(uri, $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}".TrimEnd());
            }

            var contentType = response.Content.Headers.ContentType;
            if (contentType?.MediaType is { } mediaType && !IsHtml(mediaType))
            {
                return PageMetadata.Empty;
            }

            byte[] head;
            await using (var stream = await response.Content.ReadAsStreamAsync(timeout.Token))
            {
                head = await ReadHeadAsync(stream, timeout.Token);
            }

            var html = ChooseEncoding(contentType?.CharSet, head).GetString(head);
            return PageHeadParser.Parse(html, response.RequestMessage?.RequestUri ?? uri);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            return Fail(uri, $"no response within {options.Timeout.TotalSeconds:0.###} s");
        }
        catch (Exception ex)
        {
            return Fail(uri, ex.Message);
        }
    }

    private PageMetadata? Fail(Uri uri, string error)
    {
        logger.ReadFailed(uri.AbsoluteUri, error);
        return null;
    }

    private static bool IsHtml(string mediaType) =>
        mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase);

    private static ReadOnlySpan<byte> HeadClose => "</head"u8;

    private async Task<byte[]> ReadHeadAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var body = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while (body.Length < options.MaxBytes
            && (read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, options.MaxBytes - body.Length)), cancellationToken)) > 0)
        {
            var searchFrom = (int)Math.Max(0, body.Length - HeadClose.Length + 1);
            await body.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            if (ClosesHead(body.GetBuffer().AsSpan(searchFrom, (int)body.Length - searchFrom)))
            {
                break;
            }
        }

        return body.ToArray();
    }

    private static bool ClosesHead(ReadOnlySpan<byte> data)
    {
        for (var i = 0; i + HeadClose.Length <= data.Length; i++)
        {
            if (Ascii.EqualsIgnoreCase(data.Slice(i, HeadClose.Length), HeadClose))
            {
                return true;
            }
        }

        return false;
    }

    private static Encoding ChooseEncoding(string? charset, byte[] head)
    {
        charset ??= MetaCharsetRegex().Match(Encoding.ASCII.GetString(head, 0, Math.Min(head.Length, CharsetSniffBytes)))
            is { Success: true } match ? match.Groups["charset"].Value : null;
        if (string.IsNullOrWhiteSpace(charset))
        {
            return Encoding.UTF8;
        }

        try
        {
            return Encoding.GetEncoding(charset.Trim().Trim('"', '\''));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }

    [GeneratedRegex("""<meta\b[^>]*?charset\s*=\s*["']?(?<charset>[-\w:.]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex MetaCharsetRegex();
}
