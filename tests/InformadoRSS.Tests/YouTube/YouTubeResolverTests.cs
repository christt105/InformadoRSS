using System.Net;
using System.Text;
using InformadoRSS.YouTube;

namespace InformadoRSS.Tests.YouTube;

public sealed class YouTubeResolverTests
{
    private const string Id = "UCmaEoq1zaakpdudbzgll-zw";

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static (YouTubeResolver Resolver, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        return (new YouTubeResolver(new HttpClient(handler)), handler);
    }

    private static HttpResponseMessage Html(string html, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(html, Encoding.UTF8, "text/html") };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ChannelUrlIsResolvedWithoutARequest()
    {
        var (resolver, handler) = Create(_ => throw new InvalidOperationException());

        var channel = await resolver.ResolveAsync($"https://www.youtube.com/channel/{Id}", Cancel);

        Assert.Equal(new YouTubeChannel(Id, null), channel);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task HandleFetchesThePageWithAConsentCookie()
    {
        var (resolver, handler) = Create(_ => Html($"""<link rel="canonical" href="https://www.youtube.com/channel/{Id}"><meta property="og:title" content="Alva Majo">"""));

        var channel = await resolver.ResolveAsync("@AlvaMajo", Cancel);

        Assert.Equal(new YouTubeChannel(Id, "Alva Majo"), channel);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://www.youtube.com/@AlvaMajo", request.RequestUri!.AbsoluteUri);
        Assert.Contains("SOCS=", Assert.Single(request.Headers.GetValues("Cookie")));
    }

    [Fact]
    public async Task ShortsLinkFetchesTheWatchPage()
    {
        var (resolver, handler) = Create(_ => Html($$"""{"externalChannelId":"{{Id}}","ownerChannelName":"Alva Majo"}"""));

        var channel = await resolver.ResolveAsync("https://www.youtube.com/shorts/abcdefghijk", Cancel);

        Assert.Equal("Alva Majo", channel.Title);
        Assert.Equal("https://www.youtube.com/watch?v=abcdefghijk", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task UnknownInputFailsWithoutARequest()
    {
        var (resolver, handler) = Create(_ => throw new InvalidOperationException());

        var error = await Assert.ThrowsAsync<YouTubeResolveException>(() => resolver.ResolveAsync("hello", Cancel));

        Assert.False(error.NotFound);
        Assert.Contains("@handle", error.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task MissingPageIsNotFound()
    {
        var (resolver, _) = Create(_ => Html("", HttpStatusCode.NotFound));

        var error = await Assert.ThrowsAsync<YouTubeResolveException>(() => resolver.ResolveAsync("@nobody", Cancel));

        Assert.True(error.NotFound);
    }

    [Fact]
    public async Task ConsentPageGivesAClearError()
    {
        var (resolver, _) = Create(_ => Html("""<form action="https://consent.youtube.com/save">"""));

        var error = await Assert.ThrowsAsync<YouTubeResolveException>(() => resolver.ResolveAsync("@AlvaMajo", Cancel));

        Assert.Contains("consent", error.Message);
    }

    [Fact]
    public async Task PageWithoutAChannelGivesAClearError()
    {
        var (resolver, _) = Create(_ => Html("<html></html>"));

        var error = await Assert.ThrowsAsync<YouTubeResolveException>(() => resolver.ResolveAsync("@AlvaMajo", Cancel));

        Assert.Contains("no channel", error.Message);
    }

    [Fact]
    public async Task ServerErrorAndNetworkFailureAreReported()
    {
        var (server, _) = Create(_ => Html("", HttpStatusCode.ServiceUnavailable));
        var (network, _) = Create(_ => throw new HttpRequestException("boom"));

        var status = await Assert.ThrowsAsync<YouTubeResolveException>(() => server.ResolveAsync("@a", Cancel));
        var failure = await Assert.ThrowsAsync<YouTubeResolveException>(() => network.ResolveAsync("@a", Cancel));

        Assert.Contains("503", status.Message);
        Assert.Contains("boom", failure.Message);
    }
}
