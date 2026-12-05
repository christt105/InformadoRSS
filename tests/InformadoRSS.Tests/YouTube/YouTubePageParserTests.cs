using InformadoRSS.YouTube;

namespace InformadoRSS.Tests.YouTube;

public sealed class YouTubePageParserTests
{
    private const string Id = "UCmaEoq1zaakpdudbzgll-zw";

    [Fact]
    public void ChannelPageUsesTheCanonicalLink()
    {
        var html = $"""
            <html><head><title>Alva - YouTube</title>
            <link rel="canonical" href="https://www.youtube.com/channel/{Id}">
            <meta property="og:title" content="Alva &amp; Co"></head>
            <body>"channelId":"UC0000000000000000000000"</body></html>
            """;

        var channel = YouTubePageParser.Parse(html);

        Assert.Equal(new YouTubeChannel(Id, "Alva & Co"), channel);
    }

    [Fact]
    public void ItempropIdentifierIsUsedWhenThereIsNoCanonicalChannel()
    {
        var html = $"""<meta itemprop="identifier" content="{Id}"><meta property="og:title" content="Name">""";

        Assert.Equal(new YouTubeChannel(Id, "Name"), YouTubePageParser.Parse(html));
    }

    [Fact]
    public void WatchPageUsesTheOwnerNotTheVideoTitle()
    {
        var html = $$"""
            <link rel="canonical" href="https://www.youtube.com/watch?v=abcdefghijk">
            <meta property="og:title" content="A video title">
            <script>var d = {"channelId":"{{Id}}","ownerChannelName":"Café \"Uno\""};</script>
            """;

        var channel = YouTubePageParser.Parse(html);

        Assert.Equal(new YouTubeChannel(Id, "Café \"Uno\""), channel);
    }

    [Fact]
    public void ExternalIdWinsOverOtherChannelIds()
    {
        var html = $$"""<script>{"channelId":"UC1111111111111111111111","externalId":"{{Id}}"}</script>""";

        Assert.Equal(Id, YouTubePageParser.Parse(html)?.ChannelId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html><body>nothing here</body></html>")]
    [InlineData("""<link rel="canonical" href="https://www.youtube.com/channel/UCshort">""")]
    [InlineData("<meta <meta <link <link")]
    public void PagesWithoutAChannelReturnNull(string html) => Assert.Null(YouTubePageParser.Parse(html));

    [Fact]
    public void ConsentInterstitialIsDetected()
    {
        Assert.True(YouTubePageParser.IsConsentPage("""<form action="https://consent.youtube.com/save" method="POST">"""));
        Assert.False(YouTubePageParser.IsConsentPage("<html></html>"));
    }

    [Fact]
    public void LargeHostileInputIsLinear()
    {
        var html = string.Concat(Enumerable.Repeat("<meta a=\"", 50_000));

        Assert.Null(YouTubePageParser.Parse(html));
    }
}
