using InformadoRSS.Sources;

namespace InformadoRSS.Tests.Sources;

public sealed class HtmlImagesTests
{
    private static readonly Uri Base = new("https://example.org/posts/hello/");

    [Fact]
    public void ReturnsImagesInDocumentOrderWithoutDuplicates()
    {
        const string html = """
            <p><img src="https://cdn.example.org/a.jpg" alt="A"></p>
            <IMG ALT='b' SRC='https://cdn.example.org/b.webp?w=1&amp;h=2' />
            <img src="https://cdn.example.org/a.jpg">
            """;

        Assert.Equal(
            ["https://cdn.example.org/a.jpg", "https://cdn.example.org/b.webp?w=1&h=2"],
            HtmlImages.Extract(html, Base));
    }

    [Theory]
    [InlineData("""<img src="https://t.example.org/o/abc/ho.gif" width="1" height="1">""")]
    [InlineData("""<img width="16" height="16" alt="logo" src="https://cdn.example.org/icon.png">""")]
    [InlineData("""<img src="https://cdn.example.org/icon.png" height="20px">""")]
    [InlineData("""<img src="data:image/gif;base64,R0lGODlhAQABAAAAACw=">""")]
    [InlineData("""<img src="https://mail.example.org/wf/open?upn=abc">""")]
    [InlineData("""<img src="https://example.org/images/spacer.gif">""")]
    [InlineData("""<img src="https://example.org/pixel.png?id=1">""")]
    [InlineData("""<img style="display: none" src="https://cdn.example.org/hidden.jpg">""")]
    [InlineData("""<img alt="no source">""")]
    [InlineData("""<img src="ftp://example.org/a.jpg">""")]
    [InlineData("""<script>document.write('<img src="https://cdn.example.org/a.jpg">')</script>""")]
    [InlineData("""<!-- <img src="https://cdn.example.org/a.jpg"> -->""")]
    [InlineData("""<p title="<img src='https://cdn.example.org/a.jpg'>">text</p>""")]
    public void SkipsTrackingPixelsIconsAndNonImages(string html)
    {
        Assert.Empty(HtmlImages.Extract(html, Base));
    }

    [Theory]
    [InlineData("""<img src="https://cdn.example.org/wide.jpg" width="596" height="auto">""", "https://cdn.example.org/wide.jpg")]
    [InlineData("""<img src="https://cdn.example.org/full.jpg" width="100%">""", "https://cdn.example.org/full.jpg")]
    [InlineData("""<img src="https://example.org/open-source.png">""", "https://example.org/open-source.png")]
    [InlineData("""<img src="https://example.org/pixel.jpg">""", "https://example.org/pixel.jpg")]
    [InlineData("""<img src=cover.png>""", "https://example.org/posts/hello/cover.png")]
    [InlineData("""<img src="/media/cover.png">""", "https://example.org/media/cover.png")]
    [InlineData("""<img src="//cdn.example.org/cover.png">""", "https://cdn.example.org/cover.png")]
    [InlineData("""<img src="data:image/gif;base64,R0l=" data-src="https://cdn.example.org/lazy.jpg">""", "https://cdn.example.org/lazy.jpg")]
    public void KeepsContentImages(string html, string expected)
    {
        Assert.Equal([expected], HtmlImages.Extract(html, Base));
    }

    [Fact]
    public void LeavesRelativeImagesOutWithoutBase()
    {
        Assert.Empty(HtmlImages.Extract("""<img src="cover.png">""", null));
    }

    [Fact]
    public void StopsAtTheLimit()
    {
        var html = string.Concat(Enumerable.Range(1, 15).Select(i => $"<img src=\"https://cdn.example.org/{i}.jpg\">"));

        var images = HtmlImages.Extract(html, Base);

        Assert.Equal(HtmlImages.MaxImages, images.Count);
        Assert.Equal("https://cdn.example.org/10.jpg", images[^1]);
    }
}
