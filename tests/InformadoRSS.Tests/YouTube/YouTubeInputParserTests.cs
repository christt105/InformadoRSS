using InformadoRSS.YouTube;

namespace InformadoRSS.Tests.YouTube;

public sealed class YouTubeInputParserTests
{
    private const string Id = "UCmaEoq1zaakpdudbzgll-zw";

    [Theory]
    [InlineData(Id)]
    [InlineData("  " + Id + "  ")]
    [InlineData("https://www.youtube.com/channel/" + Id)]
    [InlineData("youtube.com/channel/" + Id + "/videos")]
    [InlineData("https://m.youtube.com/channel/" + Id + "?si=x")]
    public void ChannelIdsNeedNoRequest(string input)
    {
        var target = YouTubeInputParser.Parse(input);

        Assert.Equal(new YouTubeTarget(YouTubeTargetKind.ChannelId, Id), target);
    }

    [Theory]
    [InlineData("@AlvaMajo", "https://www.youtube.com/@AlvaMajo")]
    [InlineData("youtube.com/@AlvaMajo", "https://www.youtube.com/@AlvaMajo")]
    [InlineData("https://www.youtube.com/@AlvaMajo/videos", "https://www.youtube.com/@AlvaMajo")]
    [InlineData("https://www.youtube.com/c/Veritasium", "https://www.youtube.com/c/Veritasium")]
    [InlineData("https://youtube.com/user/PewDiePie?x=1", "https://www.youtube.com/user/PewDiePie")]
    public void ChannelPagesAreNormalised(string input, string page)
    {
        var target = YouTubeInputParser.Parse(input);

        Assert.Equal(new YouTubeTarget(YouTubeTargetKind.ChannelPage, page), target);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=3")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abc")]
    [InlineData("youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/live/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
    public void VideoUrlsPointAtTheWatchPage(string input)
    {
        var target = YouTubeInputParser.Parse(input);

        Assert.Equal(new YouTubeTarget(YouTubeTargetKind.Video, "https://www.youtube.com/watch?v=dQw4w9WgXcQ"), target);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("two words")]
    [InlineData("@")]
    [InlineData("https://example.com/@AlvaMajo")]
    [InlineData("https://notyoutube.com/@AlvaMajo")]
    [InlineData("https://www.youtube.com/")]
    [InlineData("https://www.youtube.com/channel/short")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("ftp://youtube.com/@a")]
    public void UnknownInputIsRejected(string? input) => Assert.Null(YouTubeInputParser.Parse(input));

    [Fact]
    public void FeedUrlUsesTheChannelId() =>
        Assert.Equal($"https://www.youtube.com/feeds/videos.xml?channel_id={Id}", new YouTubeChannel(Id, null).FeedUrl);
}
