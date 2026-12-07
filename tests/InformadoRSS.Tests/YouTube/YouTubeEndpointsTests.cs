using System.Net;
using System.Net.Http.Json;
using InformadoRSS.YouTube;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InformadoRSS.Tests.YouTube;

public sealed class YouTubeEndpointsTests : IAsyncDisposable
{
    private const string Id = "UCmaEoq1zaakpdudbzgll-zw";

    private readonly AppFactory _factory = new();

    private sealed class FakeResolver : IYouTubeResolver
    {
        public Task<YouTubeChannel> ResolveAsync(string input, CancellationToken cancellationToken) => input switch
        {
            "@ok" => Task.FromResult(new YouTubeChannel(Id, "Alva Majo")),
            "@missing" => throw new YouTubeResolveException("gone", notFound: true),
            _ => throw new YouTubeResolveException("not a YouTube channel"),
        };
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private async Task<HttpResponseMessage> PostAsync(object body)
    {
        using var client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.RemoveAll<IYouTubeResolver>().AddSingleton<IYouTubeResolver, FakeResolver>()))
            .CreateClient();
        return await client.PostAsJsonAsync("/api/youtube/resolve", body, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResolvedChannelReturnsItsFeedUrl()
    {
        using var response = await PostAsync(new { input = "@ok" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await Api.ApiTestClient.ReadAsync(response);
        Assert.Equal(Id, json.GetProperty("channelId").GetString());
        Assert.Equal("Alva Majo", json.GetProperty("title").GetString());
        Assert.Equal($"https://www.youtube.com/feeds/videos.xml?channel_id={Id}", json.GetProperty("feedUrl").GetString());
    }

    [Fact]
    public async Task UnknownChannelIs404AndUnknownInputIs422()
    {
        using var missing = await PostAsync(new { input = "@missing" });
        using var unknown = await PostAsync(new { input = "hello" });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("youtube_unresolved", (await Api.ApiTestClient.ReadAsync(unknown)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task MissingInputIsRejected()
    {
        using var response = await PostAsync(new { });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
