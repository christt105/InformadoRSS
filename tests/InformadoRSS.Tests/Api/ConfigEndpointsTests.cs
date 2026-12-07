using System.Net;
using System.Text.Json;
using static InformadoRSS.Tests.Api.ApiTestClient;

namespace InformadoRSS.Tests.Api;

public sealed class ConfigEndpointsTests : IAsyncDisposable
{
    private readonly ApiTestClient _api = new();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task ExportIsAnIndentedJsonDownloadWithFeedsAndSettings()
    {
        await _api.CreateFeedAsync("https://example.com/feed.xml", "Example");
        using var put = await _api.PutAsync("/api/settings", """{"custom.channelId":"42"}""");
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var response = await _api.GetAsync("/api/config/export");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.Equal("attachment", disposition?.DispositionType);
        Assert.Matches(@"^informadorss-config-\d{4}-\d{2}-\d{2}\.json$", disposition?.FileName);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("\n  ", text, StringComparison.Ordinal);
        var root = JsonDocument.Parse(text).RootElement;
        Assert.Equal("https://example.com/feed.xml", root.GetProperty("feeds")[0].GetProperty("url").GetString());
        Assert.Equal("42", root.GetProperty("settings").GetProperty("custom.channelId").GetString());
    }

    [Fact]
    public async Task ExportOmitsSecrets()
    {
        using var put = await _api.PutAsync(
            "/api/settings",
            """{"discord.botToken":"discord-secret","ntfy.token":"ntfy-secret","custom.apiKey":"key-secret","custom.password":"pw-secret","ntfy.url":"https://ntfy.example.com"}""");
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var response = await _api.GetAsync("/api/config/export");

        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("secret", text, StringComparison.Ordinal);
        var settings = JsonDocument.Parse(text).RootElement.GetProperty("settings");
        Assert.Equal("https://ntfy.example.com", settings.GetProperty("ntfy.url").GetString());
        Assert.False(settings.TryGetProperty("discord.botToken", out _));
        Assert.False(settings.TryGetProperty("ntfy.token", out _));
    }
}
