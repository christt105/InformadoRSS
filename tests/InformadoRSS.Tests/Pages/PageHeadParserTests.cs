using InformadoRSS.Core;
using InformadoRSS.Pages;

namespace InformadoRSS.Tests.Pages;

public sealed class PageHeadParserTests
{
    private static readonly Uri PageUri = new("https://blog.example.org/es/blog/post/");

    [Fact]
    public void ReadsOpenGraphTags()
    {
        const string html = """
            <!doctype html><html><head>
            <title>Post | Blog</title>
            <meta name="description" content="Plain description">
            <meta property="og:title" content="Simpromana">
            <meta property="og:description" content="Un plugin de Obsidian con grafo de tareas &amp; m&#225;s.">
            <meta property="og:image" content="https://cdn.example.org/cover.png">
            <meta property="og:site_name" content="Blog">
            </head><body><p>Body</p></body></html>
            """;

        var metadata = PageHeadParser.Parse(html, PageUri);

        Assert.Equal(
            new PageMetadata("Simpromana", "Un plugin de Obsidian con grafo de tareas & más.", "https://cdn.example.org/cover.png", "Blog"),
            metadata);
    }

    [Fact]
    public void FallsBackToTwitterAndPlainTags()
    {
        const string html = """
            <head>
            <title>
              Plain   title
            </title>
            <meta content='Twitter description' name='twitter:description'>
            <meta name="description" content="Plain description">
            <meta name="twitter:image:src" content="/images/banner.png">
            </head>
            """;

        var metadata = PageHeadParser.Parse(html, PageUri);

        Assert.Equal(new PageMetadata("Plain title", "Twitter description", "https://blog.example.org/images/banner.png", null), metadata);
    }

    [Fact]
    public void UsesMetaDescriptionWhenThereIsNoOpenGraph()
    {
        var metadata = PageHeadParser.Parse("""<head><meta name="description" content="Only this"></head>""", PageUri);

        Assert.Equal(new PageMetadata(null, "Only this", null, null), metadata);
    }

    [Fact]
    public void ResolvesRelativeAndProtocolRelativeImages()
    {
        Assert.Equal(
            "https://blog.example.org/es/blog/post/cover.jpg",
            PageHeadParser.Parse("""<meta property="og:image" content="cover.jpg">""", PageUri).ImageUrl);
        Assert.Equal(
            "https://cdn.example.org/a.jpg",
            PageHeadParser.Parse("""<meta property="og:image" content="//cdn.example.org/a.jpg">""", PageUri).ImageUrl);
    }

    [Fact]
    public void SkipsImagesThatAreNotWebUrls()
    {
        const string html = """
            <meta property="og:image" content="data:image/png;base64,AAAA">
            <meta name="twitter:image" content="https://example.org/fallback.png">
            """;

        Assert.Equal("https://example.org/fallback.png", PageHeadParser.Parse(html, PageUri).ImageUrl);
    }

    [Fact]
    public void IgnoresTagsAfterTheHeadAndInsideCommentsAndScripts()
    {
        const string html = """
            <head>
            <!-- <meta property="og:description" content="commented out"> -->
            <script>document.write('<meta property="og:description" content="scripted">');</script>
            <meta property="og:title" content="Real">
            </head>
            <body><meta property="og:description" content="in the body"></body>
            """;

        Assert.Equal(new PageMetadata("Real", null, null, null), PageHeadParser.Parse(html, PageUri));
    }

    [Fact]
    public void KeepsTheFirstValueAndSkipsEmptyOnes()
    {
        const string html = """
            <meta property="og:description" content="  ">
            <meta property="og:description" content="First">
            <meta property="og:description" content="Second">
            """;

        Assert.Equal("First", PageHeadParser.Parse(html, PageUri).Description);
    }

    [Fact]
    public void ReadsAttributesContainingAngleBrackets()
    {
        const string html = """<meta property="og:description" content="a > b, and c < d">""";

        Assert.Equal("a > b, and c < d", PageHeadParser.Parse(html, PageUri).Description);
    }

    [Fact]
    public void RemovesInvisibleCharactersAndCollapsesWhitespace()
    {
        const string html = "<meta property=\"og:description\" content=\"Line one\n\t line​ two\">";

        Assert.Equal("Line one line two", PageHeadParser.Parse(html, PageUri).Description);
    }

    [Fact]
    public void PageWithoutMetadataIsEmpty()
    {
        Assert.Equal(PageMetadata.Empty, PageHeadParser.Parse("<html><body>Hi</body></html>", PageUri));
    }
}
