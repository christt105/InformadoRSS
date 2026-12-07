using System.Net;
using System.Text;
using InformadoRSS.Core;
using InformadoRSS.Pages;
using InformadoRSS.Tests.Scheduling;
using Microsoft.Extensions.Logging.Abstractions;

namespace InformadoRSS.Tests.Pages;

public sealed class PageMetadataReaderTests
{
    private const string PageUrl = "https://example.org/post";

    private const string Page = """
        <html><head><meta property="og:description" content="Summary"><meta property="og:image" content="/cover.png"></head>
        <body>Body</body></html>
        """;

    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    private PageMetadataReader CreateReader(StubPageHandler handler, PageMetadataOptions? options = null)
    {
        options ??= new PageMetadataOptions();
        return new PageMetadataReader(
            new HttpClient(handler), options, new PageMetadataCache(options, _time), NullLogger<PageMetadataReader>.Instance);
    }

    private static HttpResponseMessage Html(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "text/html") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    [Fact]
    public async Task ReadsTheHeadOfThePageWithABrowserLikeUserAgent()
    {
        var handler = new StubPageHandler(_ => Html(Page));

        var metadata = await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None);

        Assert.Equal(new PageMetadata(null, "Summary", "https://example.org/cover.png", null), metadata);
        Assert.StartsWith("Mozilla/5.0 (compatible; InformadoRSS/", Assert.Single(handler.UserAgents), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResolvesImagesAgainstTheAddressAfterRedirects()
    {
        var handler = new StubPageHandler(request =>
        {
            var response = Html("""<meta property="og:image" content="cover.png">""");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://www.example.org/posts/final/");
            return response;
        });

        var metadata = await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None);

        Assert.Equal("https://www.example.org/posts/final/cover.png", metadata.ImageUrl);
    }

    [Fact]
    public async Task ReadsAPageOnlyOnceWhileCached()
    {
        var handler = new StubPageHandler(_ => Html(Page));
        var reader = CreateReader(handler);

        await reader.ReadAsync(PageUrl, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(59));
        var cached = await reader.ReadAsync(PageUrl, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(2));
        await reader.ReadAsync(PageUrl, CancellationToken.None);

        Assert.Equal("Summary", cached.Description);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task ConcurrentReadersShareOneRequest()
    {
        var release = new TaskCompletionSource();
        var handler = new StubPageHandler(async (_, _) =>
        {
            await release.Task;
            return Html(Page);
        });
        var reader = CreateReader(handler);

        var first = reader.ReadAsync(PageUrl, CancellationToken.None);
        var second = reader.ReadAsync(PageUrl, CancellationToken.None);
        release.SetResult();

        Assert.Equal((await first).Description, (await second).Description);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task HttpErrorYieldsEmptyMetadataAndIsRetriedAfterTheFailureDuration()
    {
        var handler = new StubPageHandler(_ => Html("Not found", HttpStatusCode.NotFound));
        var reader = CreateReader(handler);

        var metadata = await reader.ReadAsync(PageUrl, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(9));
        await reader.ReadAsync(PageUrl, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        await reader.ReadAsync(PageUrl, CancellationToken.None);

        Assert.Equal(PageMetadata.Empty, metadata);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task NetworkErrorYieldsEmptyMetadata()
    {
        var handler = new StubPageHandler(_ => throw new HttpRequestException("Connection refused"));

        Assert.Equal(PageMetadata.Empty, await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None));
    }

    [Fact]
    public async Task UnexpectedErrorYieldsEmptyMetadata()
    {
        var handler = new StubPageHandler(_ => throw new InvalidOperationException("Unexpected"));

        Assert.Equal(PageMetadata.Empty, await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None));
    }

    [Fact]
    public async Task SlowPageTimesOutToEmptyMetadata()
    {
        var handler = new StubPageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Html(Page);
        });
        var reader = CreateReader(handler, new PageMetadataOptions { Timeout = TimeSpan.FromMilliseconds(50) });

        Assert.Equal(PageMetadata.Empty, await reader.ReadAsync(PageUrl, CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellationDoesNotCancelTheSharedRead()
    {
        var release = new TaskCompletionSource();
        var handler = new StubPageHandler(async (_, _) =>
        {
            await release.Task;
            return Html(Page);
        });
        var reader = CreateReader(handler);
        using var cancelled = new CancellationTokenSource();

        var abandoned = reader.ReadAsync(PageUrl, cancelled.Token);
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        release.SetResult();

        Assert.Equal("Summary", (await reader.ReadAsync(PageUrl, CancellationToken.None)).Description);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://example.org/post")]
    [InlineData("file:///etc/passwd")]
    public async Task OnlyReadsWebUrls(string url)
    {
        var handler = new StubPageHandler(_ => Html(Page));

        Assert.Equal(PageMetadata.Empty, await CreateReader(handler).ReadAsync(url, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task NonHtmlResponseYieldsEmptyMetadata()
    {
        var handler = new StubPageHandler(_ => Html(Page, mediaType: "application/pdf"));

        Assert.Equal(PageMetadata.Empty, await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None));
    }

    [Fact]
    public async Task StopsReadingAtTheSizeLimit()
    {
        var padding = new string('x', 4096);
        var handler = new StubPageHandler(_ => Html(
            $"""<html><head><meta property="og:title" content="Early"><!--{padding}--><meta property="og:description" content="Late"></head>"""));
        var reader = CreateReader(handler, new PageMetadataOptions { MaxBytes = 1024 });

        var metadata = await reader.ReadAsync(PageUrl, CancellationToken.None);

        Assert.Equal(new PageMetadata("Early", null, null, null), metadata);
    }

    [Fact]
    public async Task DecodesTheCharsetTheResponseDeclares()
    {
        var handler = new StubPageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.Latin1.GetBytes("""<meta property="og:title" content="Café">"""))
            {
                Headers = { { "Content-Type", "text/html; charset=iso-8859-1" } },
            },
        });

        Assert.Equal("Café", (await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None)).Title);
    }

    [Fact]
    public async Task DecodesTheCharsetThePageDeclaresInItsHead()
    {
        var handler = new StubPageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.Latin1.GetBytes("""<meta charset="iso-8859-1"><meta property="og:title" content="Café">"""))
            {
                Headers = { { "Content-Type", "text/html" } },
            },
        });

        Assert.Equal("Café", (await CreateReader(handler).ReadAsync(PageUrl, CancellationToken.None)).Title);
    }
}
