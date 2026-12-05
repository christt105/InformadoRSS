using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using InformadoRSS.Api;
using InformadoRSS.Core;
using InformadoRSS.Scheduling;
using InformadoRSS.Storage;
using InformadoRSS.Templates;
using InformadoRSS.Tests.Scheduling;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static InformadoRSS.Tests.Api.ApiTestClient;

namespace InformadoRSS.Tests.Api;

public sealed class RoutePreviewEndpointsTests : IAsyncDisposable
{
    private const string TitleFilter = """{"type":"condition","field":"title","operator":"contains","value":"godot"}""";

    private const string EmbedTemplate =
        """{"content":"New: {{title}}","embed":{"title":"{{title}}","url":"{{link}}","description":"{{description}}","color":5793266,"image":"{{image}}","footer":"{{author}}","timestamp":true}}""";

    private readonly AppFactory _factory = new();
    private readonly FakeSource _source = new();
    private readonly List<RenderedMessage> _sent = [];
    private readonly HttpClient _http;
    private readonly IServiceProvider _services;

    public RoutePreviewEndpointsTests()
    {
        var discord = new FakeSink("discord")
        {
            Handler = (_, message) =>
            {
                lock (_sent)
                {
                    _sent.Add(message);
                }

                return DeliveryResult.Delivered;
            },
        };
        var app = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ISource>().AddSingleton<ISource>(_source);
                services.RemoveAll<ISink>().AddSingleton<ISink>(discord);
            }));
        _http = app.CreateClient();
        _services = app.Services;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _factory.DisposeAsync();
    }

    private static FeedItem Item(string id, string title, DateTimeOffset published, string? description = null, string? image = null) =>
        new(id, title, $"https://example.com/{id}", null, description, "Ana", published, [], image);

    private async Task<long> AddFeedAsync()
    {
        var feed = await _services.GetRequiredService<IFeedStore>()
            .AddAsync(new FeedSettings(new Uri("https://example.com/feed.xml"), "Feed", TimeSpan.FromMinutes(10)), Cancel);
        return feed.Id;
    }

    private Task<HttpResponseMessage> PreviewAsync(string json) =>
        _http.PostAsync("/api/routes/preview", new StringContent(json, Encoding.UTF8, "application/json"), Cancel);

    [Fact]
    public async Task PreviewsTheNewestItemsWithFilterVerdictsAndRenderedMessages()
    {
        var feedId = await AddFeedAsync();
        var now = DateTimeOffset.UtcNow;
        _source.ReturnsItems(
            Item("a", "Godot 4.7 released", now.AddHours(-1), "Big release", "https://example.com/a.png"),
            Item("b", "Unity news", now.AddHours(-2)),
            Item("c", "Old Godot post", now.AddDays(-30)));

        using var response = await PreviewAsync($$"""{"feedId":{{feedId}},"filter":{{TitleFilter}},"template":{{EmbedTemplate}}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(feedId, body.GetProperty("feedId").GetInt64());
        Assert.Equal(7 * 24 * 3600, body.GetProperty("maxItemAgeSeconds").GetInt64());
        Assert.Empty(body.GetProperty("filterErrors").EnumerateArray());
        Assert.Empty(body.GetProperty("templateErrors").EnumerateArray());
        var items = body.GetProperty("items");
        Assert.Equal(["a", "b", "c"], items.EnumerateArray().Select(item => item.GetProperty("id").GetString()));
        Assert.Equal([true, false, true], items.EnumerateArray().Select(item => item.GetProperty("passes").GetBoolean()));
        Assert.Equal([false, false, true], items.EnumerateArray().Select(item => item.GetProperty("tooOld").GetBoolean()));

        var message = items[0].GetProperty("message");
        Assert.Equal("New: Godot 4.7 released", message.GetProperty("content").GetString());
        var embed = message.GetProperty("embed");
        Assert.Equal("Godot 4.7 released", embed.GetProperty("title").GetString());
        Assert.Equal("https://example.com/a", embed.GetProperty("url").GetString());
        Assert.Equal("Big release", embed.GetProperty("description").GetString());
        Assert.Equal(5793266, embed.GetProperty("color").GetInt32());
        Assert.Equal("https://example.com/a.png", embed.GetProperty("imageUrl").GetString());
        Assert.Equal("Ana", embed.GetProperty("footer").GetString());
        Assert.Equal(JsonValueKind.String, embed.GetProperty("timestamp").ValueKind);
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("renderError").ValueKind);
    }

    [Fact]
    public async Task WithoutFilterOrTemplateEveryItemPassesWithTheDefaultMessage()
    {
        var feedId = await AddFeedAsync();
        _source.ReturnsItems(Item("a", "Hello", DateTimeOffset.UtcNow));

        using var response = await PreviewAsync($$"""{"feedId":{{feedId}}}""");

        var item = (await ReadAsync(response)).GetProperty("items")[0];
        Assert.True(item.GetProperty("passes").GetBoolean());
        Assert.Equal("**Hello**\nhttps://example.com/a", item.GetProperty("message").GetProperty("content").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("message").GetProperty("embed").ValueKind);
    }

    [Fact]
    public async Task MessagesAreCutToDiscordLimits()
    {
        var feedId = await AddFeedAsync();
        _source.ReturnsItems(Item("a", new string('t', 400), DateTimeOffset.UtcNow, new string('d', 5000)));

        using var response = await PreviewAsync(
            $$$"""{"feedId":{{{feedId}}},"template":""" + """{"content":"{{description}}","embed":{"title":"{{title}}","description":"{{description}}"}}}""");

        var message = (await ReadAsync(response)).GetProperty("items")[0].GetProperty("message");
        Assert.Equal(MessageLimits.Content, message.GetProperty("content").GetString()!.Length);
        Assert.Equal(MessageLimits.EmbedTitle, message.GetProperty("embed").GetProperty("title").GetString()!.Length);
        Assert.Equal(MessageLimits.EmbedDescription, message.GetProperty("embed").GetProperty("description").GetString()!.Length);
        Assert.EndsWith(MessageLimits.Ellipsis.ToString(), message.GetProperty("content").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CountLimitsTheItemsAndDefaultsToFive()
    {
        var feedId = await AddFeedAsync();
        var now = DateTimeOffset.UtcNow;
        _source.ReturnsItems([.. Enumerable.Range(0, 8).Select(i => Item($"i{i}", $"Item {i}", now.AddMinutes(-i)))]);

        using var byDefault = await PreviewAsync($$"""{"feedId":{{feedId}}}""");
        using var two = await PreviewAsync($$"""{"feedId":{{feedId}},"count":2}""");

        Assert.Equal(RoutePreviewEndpoints.DefaultCount, (await ReadAsync(byDefault)).GetProperty("items").GetArrayLength());
        var items = (await ReadAsync(two)).GetProperty("items");
        Assert.Equal(["i0", "i1"], items.EnumerateArray().Select(item => item.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task InvalidFilterAndTemplateAreReportedWithoutVerdictsOrMessages()
    {
        var feedId = await AddFeedAsync();
        _source.ReturnsItems(Item("a", "Hello", DateTimeOffset.UtcNow));

        using var response = await PreviewAsync(
            $$$"""{"feedId":{{{feedId}}},"filter":{"type":"condition","field":"title","operator":"regex","value":"("},"template":""" + """{"content":"{{nope}}"}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal("$.value", body.GetProperty("filterErrors")[0].GetProperty("path").GetString());
        Assert.Equal("$.content", body.GetProperty("templateErrors")[0].GetProperty("path").GetString());
        var item = body.GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, item.GetProperty("passes").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("message").ValueKind);
    }

    [Theory]
    [InlineData("""{}""", HttpStatusCode.BadRequest, "invalid_request")]
    [InlineData("""{"feedId":1,"count":0}""", HttpStatusCode.BadRequest, "invalid_request")]
    [InlineData("""{"feedId":1,"count":26}""", HttpStatusCode.BadRequest, "invalid_request")]
    [InlineData("""{"feedId":999}""", HttpStatusCode.NotFound, "not_found")]
    [InlineData("""[]""", HttpStatusCode.BadRequest, "invalid_body")]
    public async Task InvalidRequestsAreRejected(string json, HttpStatusCode expected, string error)
    {
        await AddFeedAsync();

        using var response = await PreviewAsync(json);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(error, (await ReadAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task FetchFailureIsReported()
    {
        var feedId = await AddFeedAsync();
        _source.Returns(new FeedFetchFailed(new FetchError(FetchErrorKind.Network, "boom")));

        using var response = await PreviewAsync($$"""{"feedId":{{feedId}}}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal("fetch_failed", body.GetProperty("error").GetString());
        Assert.Contains("boom", body.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ItemsAreReusedUntilARefreshIsAsked()
    {
        var feedId = await AddFeedAsync();
        _source.ReturnsItems(Item("a", "First", DateTimeOffset.UtcNow));

        using var first = await PreviewAsync($$"""{"feedId":{{feedId}}}""");
        _source.ReturnsItems(Item("b", "Second", DateTimeOffset.UtcNow));
        using var cached = await PreviewAsync($$$"""{"feedId":{{{feedId}}},"template":{"content":"{{title}}!"}}""");
        using var refreshed = await PreviewAsync($$"""{"feedId":{{feedId}},"refresh":true}""");

        Assert.Equal(2, _source.Requests.Count);
        Assert.All(_source.Requests, request => Assert.Null(request.Validators));
        var cachedItem = (await ReadAsync(cached)).GetProperty("items")[0];
        Assert.Equal("a", cachedItem.GetProperty("id").GetString());
        Assert.Equal("First!", cachedItem.GetProperty("message").GetProperty("content").GetString());
        Assert.Equal("b", (await ReadAsync(refreshed)).GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task PreviewDoesNotTouchFeedHealthOrSeenItems()
    {
        var feedId = await AddFeedAsync();
        var route = await _services.GetRequiredService<IRouteStore>()
            .AddAsync(feedId, new RouteSettings("Route", null, null, true, [PipelineHarness.DiscordChannel("1")]), Cancel);
        _source.ReturnsItems(Item("a", "Hello", DateTimeOffset.UtcNow));

        using var response = await PreviewAsync($$"""{"feedId":{{feedId}}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var feed = await _services.GetRequiredService<IFeedStore>().GetAsync(feedId, Cancel);
        Assert.Null(feed!.Health.LastSuccessAt);
        Assert.False(await _services.GetRequiredService<ISeenItemStore>().IsSeededAsync(route!.Id, Cancel));
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task PreviewMatchesWhatTheSchedulerSends()
    {
        var feedId = await AddFeedAsync();
        using var created = await _http.PostAsync(
            $"/api/feeds/{feedId}/routes",
            new StringContent(
                $$$"""{"name":"Godot","filter":{{{TitleFilter}}},"template":{{{EmbedTemplate}}},"destinations":[{"sink":"discord","parameters":{"channelId":"1"}}]}""",
                Encoding.UTF8,
                "application/json"),
            Cancel);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var processor = _services.GetRequiredService<FeedProcessor>();
        var feeds = _services.GetRequiredService<IFeedStore>();
        _source.ReturnsItems();
        await processor.ProcessAsync((await feeds.GetAsync(feedId, Cancel))!, Cancel);

        var now = DateTimeOffset.UtcNow;
        _source.ReturnsItems(
            Item("a", "Godot 4.7 released", now.AddHours(-1), new string('d', 7000), "https://example.com/a.png"),
            Item("b", "Unity news", now.AddHours(-2), "Nope"),
            Item("c", "godot weekly", now.AddHours(-3), "Short <b>text</b> *bold*"));
        await processor.ProcessAsync((await feeds.GetAsync(feedId, Cancel))!, Cancel);

        using var response = await PreviewAsync(
            $$"""{"feedId":{{feedId}},"filter":{{TitleFilter}},"template":{{EmbedTemplate}},"refresh":true}""");
        var previewed = (await ReadAsync(response)).GetProperty("items").EnumerateArray()
            .Where(item => item.GetProperty("passes").GetBoolean())
            .Reverse()
            .Select(item => JsonNode.Parse(item.GetProperty("message").GetRawText()))
            .ToList();

        Assert.Equal(2, _sent.Count);
        Assert.Equal(_sent.Count, previewed.Count);
        for (var i = 0; i < _sent.Count; i++)
        {
            var sent = JsonNode.Parse(JsonSerializer.Serialize(_sent[i], JsonSerializerOptions.Web));
            Assert.True(JsonNode.DeepEquals(sent, previewed[i]), $"message {i}: sent {sent} but previewed {previewed[i]}");
        }
    }
}
