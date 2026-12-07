using InformadoRSS.Core;
using InformadoRSS.Scheduling;

namespace InformadoRSS.Tests.Scheduling;

public sealed class PlainTextMessageRendererTests
{
    private readonly PlainTextMessageRenderer _renderer = new();

    [Fact]
    public async Task RendersBoldTitleAndLink()
    {
        var message = await _renderer.RenderAsync(null, PipelineHarness.Item("a", title: " Hello "), CancellationToken.None);

        Assert.Equal("**Hello**\nhttps://example.com/a", message.Content);
    }

    [Fact]
    public async Task FallsBackToTheIdWhenThereIsNothingElse()
    {
        var item = new FeedItem("urn:1", null, null, null, null, null, null, [], null);

        Assert.Equal("urn:1", (await _renderer.RenderAsync(null, item, CancellationToken.None)).Content);
    }
}
