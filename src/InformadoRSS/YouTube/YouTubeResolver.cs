using System.Net;

namespace InformadoRSS.YouTube;

/// <summary>Resolves YouTube inputs by reading the channel or video page, since the feed itself does not carry the channel name for a handle.</summary>
public sealed class YouTubeResolver(HttpClient httpClient) : IYouTubeResolver
{
    private const int MaxPageBytes = 4 * 1024 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private const string UserAgent =
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";

    public async Task<YouTubeChannel> ResolveAsync(string input, CancellationToken cancellationToken)
    {
        var target = YouTubeInputParser.Parse(input)
            ?? throw new YouTubeResolveException(
                "not a YouTube channel or video: use @handle, a channel URL (/channel/UC..., /@handle, /c/name, /user/name) or a video URL");

        if (target.Kind == YouTubeTargetKind.ChannelId)
        {
            return new YouTubeChannel(target.Value, null);
        }

        var html = await FetchPageAsync(target.Value, cancellationToken);
        if (YouTubePageParser.IsConsentPage(html))
        {
            throw new YouTubeResolveException("YouTube asked for cookie consent and the page could not be read; paste the /channel/UC... URL instead");
        }

        return YouTubePageParser.Parse(html)
            ?? throw new YouTubeResolveException("no channel was found on that page; paste the /channel/UC... URL instead");
    }

    private async Task<string> FetchPageAsync(string url, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        request.Headers.TryAddWithoutValidation("Cookie", "SOCS=CAI; CONSENT=YES+1");
        try
        {
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new YouTubeResolveException("YouTube has no channel or video at that address", notFound: true);
            }

            if (response.RequestMessage?.RequestUri?.Host == "consent.youtube.com")
            {
                throw new YouTubeResolveException("YouTube asked for cookie consent and the page could not be read; paste the /channel/UC... URL instead");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new YouTubeResolveException($"YouTube answered HTTP {(int)response.StatusCode}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while (buffer.Length < MaxPageBytes && (read = await stream.ReadAsync(chunk, timeout.Token)) > 0)
            {
                buffer.Write(chunk, 0, read);
            }

            return System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
        catch (HttpRequestException e)
        {
            throw new YouTubeResolveException($"could not reach YouTube: {e.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new YouTubeResolveException("YouTube did not answer in time");
        }
    }
}
