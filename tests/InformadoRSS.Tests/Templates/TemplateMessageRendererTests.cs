using InformadoRSS.Core;
using InformadoRSS.Pages;
using InformadoRSS.Sources;
using InformadoRSS.Templates;
using InformadoRSS.Tests.Pages;
using Microsoft.Extensions.Logging.Abstractions;

namespace InformadoRSS.Tests.Templates;

public sealed class TemplateMessageRendererTests
{
    private readonly StubPageMetadataReader _pages = new();

    private Task<RenderedMessage> RenderAsync(string? templateJson, FeedItem item) =>
        new TemplateMessageRenderer(_pages).RenderAsync(templateJson, item, CancellationToken.None);

    private static FeedItem Item(
        string? title = "Hello",
        string? link = "https://example.org/hello",
        string? description = null,
        string? author = null,
        DateTimeOffset? published = null,
        IReadOnlyList<FeedCategory>? categories = null,
        string? image = null) =>
        new("id-1", title, link, null, description, author, published, categories ?? [], image);

    private static FeedItem FixtureItem(string name, string baseUrl)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Sources", "Fixtures", name));
        return FeedParser.Parse(stream, new Uri(baseUrl)).Items[0];
    }

    [Fact]
    public async Task NullTemplateUsesMonitorRssDefault()
    {
        var message = await RenderAsync(null, Item());

        Assert.Equal("**Hello**\nhttps://example.org/hello", message.Content);
        Assert.Null(message.Embed);
    }

    [Fact]
    public async Task BoldTitleAndLinkTemplateOnBlogFixture()
    {
        var item = FixtureItem("christt105-blog.xml", "https://christt105.github.io/index.xml");

        var message = await RenderAsync("""{"content":"**{{title}}**\n{{link}}"}""", item);

        Assert.Equal(
            "**My relationship with mouth sores and vibecoding**\nhttps://christt105.github.io/blog/llagas-vibecoding/",
            message.Content);
    }

    [Fact]
    public async Task MyAnimeListTemplate()
    {
        var item = FixtureItem("mal-anime-oriorii.xml", "https://myanimelist.net/rss.php?type=rw&u=Oriorii");

        var message = await RenderAsync("""{"content":"Ori se ha visto **{{title}}**\n{{link}}"}""", item);

        Assert.Equal(
            "Ori se ha visto **Ranma ½ (2024) 3rd Season - TV**\nhttps://myanimelist.net/anime/63801/Ranma_½_2024_3rd_Season",
            message.Content);
    }

    [Fact]
    public async Task MediaTrackerEmbedWithThumbnailImageAndCategories()
    {
        var item = FixtureItem("media-tracker-finished.xml", "https://christt105.github.io/MediaTracker/finished.xml");
        const string Template = """
            {
              "content": "",
              "embed": {
                "title": "{{title}}",
                "url": "{{link}}",
                "description": "{{description}}",
                "color": 5793266,
                "image": "{{image}}",
                "footer": "{{category:type}} · {{category:status}}",
                "timestamp": true
              }
            }
            """;

        var message = await RenderAsync(Template, item);

        Assert.Equal(string.Empty, message.Content);
        var embed = Assert.IsType<RenderedEmbed>(message.Embed);
        Assert.Equal("Tetris", embed.Title);
        Assert.Equal("https://christt105.github.io/MediaTracker/movies/tetris-2023/", embed.Url);
        Assert.StartsWith("Sorprendentemente emocionante.", embed.Description, StringComparison.Ordinal);
        Assert.Equal(0x5865F2, embed.Color);
        Assert.Equal(
            "https://christt105.github.io/MediaTracker/movies/tetris-2023/tmdb_4F2QwCOYHJJjecSvdOjStuVLkpu_hu_3f763a9f4e8281c9.webp",
            embed.ImageUrl);
        Assert.Null(embed.ThumbnailUrl);
        Assert.Equal("movie · finished", embed.Footer);
        Assert.Equal(item.Published, embed.Timestamp);
    }

    [Fact]
    public async Task NewsletterEmbedUsesPreviewTextAndFirstArticleImage()
    {
        const string Template = """
            {"embed":{"title":"{{title}}","url":"{{link}}","description":"{{intro:300}}","image":"{{image:2}}",
            "footer":"{{feed}}","color":3612126,"timestamp":true}}
            """;
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Sources", "Fixtures", "newsletter-email.xml"));
        var items = FeedParser.Parse(stream, new Uri("https://newsletters.example.com/feeds/demo.xml")).Items;

        var embed = Assert.IsType<RenderedEmbed>((await RenderAsync(Template, items[0])).Embed);
        var textOnly = Assert.IsType<RenderedEmbed>((await RenderAsync(Template, items[1])).Embed);

        Assert.Equal("Reglas nuevas en la tienda", embed.Title);
        Assert.Equal("https://newsletters.example.com/feeds/demo/entries/entry-2.html", embed.Url);
        Assert.Equal(
            "Steam cambia sus reglas, un estudio indie anuncia secuela y llegan los lanzamientos de la semana",
            embed.Description);
        Assert.Equal("https://cdn.example.net/uploads/asset/file/0002/store-rules.jpg?t=1700000100", embed.ImageUrl);
        Assert.Equal("Weekly Pixels", embed.Footer);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero), embed.Timestamp);
        Assert.Equal("Un número corto sin imágenes", textOnly.Description);
        Assert.Null(textOnly.ImageUrl);
    }

    [Fact]
    public async Task BlogEmbedFallsBackToContentImageAndDropsMissingFields()
    {
        const string Template = """
            {"embed":{"author":"{{author}}","title":"{{title}}","url":"{{link}}","description":"{{description:280}}",
            "image":"{{image}}","footer":"{{feed}}","color":5793266,"timestamp":true}}
            """;
        var withContentImage = Item(description: new string('w', 10) + " " + string.Join(' ', Enumerable.Repeat("word", 100))) with
        {
            ContentImageUrls = ["https://example.org/inline.png"],
        };

        var embed = Assert.IsType<RenderedEmbed>((await RenderAsync(Template, withContentImage)).Embed);
        var bare = Assert.IsType<RenderedEmbed>((await RenderAsync(Template, Item())).Embed);

        Assert.Equal("https://example.org/inline.png", embed.ImageUrl);
        Assert.True(embed.Description!.Length <= 280);
        Assert.EndsWith("word…", embed.Description, StringComparison.Ordinal);
        Assert.Equal("Hello", bare.Title);
        Assert.Null(bare.Description);
        Assert.Null(bare.ImageUrl);
        Assert.Null(bare.Author);
        Assert.Null(bare.Footer);
    }

    [Fact]
    public async Task ExpandsEveryPlaceholder()
    {
        var item = Item(
            description: "Plain text",
            author: "Ori",
            published: new DateTimeOffset(2026, 10, 16, 7, 29, 0, TimeSpan.FromHours(-7)),
            categories: [new FeedCategory("type", "movie"), new FeedCategory(null, "misc")],
            image: "https://example.org/cover.webp");

        var message = await RenderAsync(
            """{"content":"{{ TITLE }}|{{link}}|{{author}}|{{description}}|{{image}}|{{published}}|{{category}}|{{category:TYPE}}"}""",
            item);

        Assert.Equal(
            "Hello|https://example.org/hello|Ori|Plain text|https://example.org/cover.webp|2026-10-16 14:29 UTC|movie, misc|movie",
            message.Content);
    }

    [Fact]
    public async Task UnknownAndMissingPlaceholdersBecomeEmpty()
    {
        var message = await RenderAsync("""{"content":"[{{nope}}][{{author}}][{{category:nope}}][{{feed}}][{{image:2}}] {{ unclosed"}""", Item());

        Assert.Equal("[][][][][] {{ unclosed", message.Content);
    }

    [Fact]
    public async Task TruncatesContentWithEllipsis()
    {
        var message = await RenderAsync("""{"content":"{{description}}"}""", Item(description: new string('a', 5000)));

        Assert.Equal(MessageLimits.Content, message.Content.Length);
        Assert.EndsWith("a…", message.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TruncatesEmbedFieldsAndTotal()
    {
        var item = Item(title: new string('t', 400), description: new string('d', 5000), author: new string('a', 400));
        const string Template = """
            {"embed":{"title":"{{title}}","description":"{{description}}","author":"{{author}}","footer":"{{description}}"}}
            """;

        var embed = Assert.IsType<RenderedEmbed>((await RenderAsync(Template, item)).Embed);

        Assert.Equal(MessageLimits.EmbedTitle, embed.Title!.Length);
        Assert.Equal(MessageLimits.EmbedAuthor, embed.Author!.Length);
        Assert.Equal(MessageLimits.EmbedFooter, embed.Footer!.Length);
        Assert.EndsWith("…", embed.Description, StringComparison.Ordinal);
        Assert.Equal(
            MessageLimits.EmbedTotal,
            embed.Title.Length + embed.Description!.Length + embed.Footer.Length + embed.Author.Length);
    }

    [Fact]
    public void TruncationDoesNotSplitSurrogatePairs()
    {
        var text = new string('a', 9) + "\U0001F600" + "tail";

        var truncated = MessageLimits.Truncate(text, 11);

        Assert.Equal(new string('a', 9) + "…", truncated);
    }

    [Fact]
    public async Task DropsInvalidUrlsAndEmptyEmbed()
    {
        var message = await RenderAsync("""{"content":"{{title}}","embed":{"image":"{{image}}","url":"{{link}}"}}""", Item(link: "not a url"));

        Assert.Equal("Hello", message.Content);
        Assert.Null(message.Embed);
    }

    [Fact]
    public async Task EmptyResultFallsBackToDefault()
    {
        var message = await RenderAsync("""{"content":"{{author}}"}""", Item());

        Assert.Equal("**Hello**\nhttps://example.org/hello", message.Content);
    }

    [Fact]
    public async Task InvalidStoredTemplateFallsBackToDefault()
    {
        var message = await RenderAsync("{not json", Item());

        Assert.Equal("**Hello**\nhttps://example.org/hello", message.Content);
    }

    private const string PageTemplate = """
        {"embed":{"title":"{{title}}","description":"{{page:description|description:20}}","image":"{{page:image|image}}","footer":"{{page:site}}"}}
        """;

    [Fact]
    public async Task PagePlaceholdersReadTheLinkedPage()
    {
        _pages.Metadata = new PageMetadata("Page title", "Page summary", "https://example.org/cover.png", "Example blog");

        var embed = Assert.IsType<RenderedEmbed>((await RenderAsync(PageTemplate, Item(description: "Long body of the post"))).Embed);

        Assert.Equal(["https://example.org/hello"], _pages.Urls);
        Assert.Equal("Page summary", embed.Description);
        Assert.Equal("https://example.org/cover.png", embed.ImageUrl);
        Assert.Equal("Example blog", embed.Footer);
    }

    [Fact]
    public async Task PageWithoutMetadataFallsBackToTheAlternativesAndDropsEmptyFields()
    {
        var embed = Assert.IsType<RenderedEmbed>(
            (await RenderAsync(PageTemplate, Item(description: "Long body of the post", image: "https://example.org/feed.png"))).Embed);

        Assert.Equal("Hello", embed.Title);
        Assert.Equal("Long body of the…", embed.Description);
        Assert.Equal("https://example.org/feed.png", embed.ImageUrl);
        Assert.Null(embed.Footer);
    }

    [Fact]
    public async Task TemplatesWithoutPagePlaceholdersDoNotReadThePage()
    {
        await RenderAsync("""{"content":"{{title}} {{description:280}}","embed":{"image":"{{image}}"}}""", Item());
        await RenderAsync(null, Item());

        Assert.Empty(_pages.Urls);
    }

    [Fact]
    public async Task ItemWithoutLinkDoesNotReadAPage()
    {
        var message = await RenderAsync("""{"content":"{{title}} {{page:description}}"}""", Item(link: null));

        Assert.Empty(_pages.Urls);
        Assert.Equal("Hello", message.Content);
    }

    [Fact]
    public async Task PageAlreadyReadIsNotReadAgain()
    {
        var item = Item() with { Page = new PageMetadata(null, "Known", null, null) };

        var message = await RenderAsync("""{"content":"{{page:description}}"}""", item);

        Assert.Empty(_pages.Urls);
        Assert.Equal("Known", message.Content);
    }

    [Fact]
    public async Task UnreachablePageStillRendersTheMessage()
    {
        var options = new PageMetadataOptions();
        var reader = new PageMetadataReader(
            new HttpClient(new StubPageHandler(_ => throw new HttpRequestException("Connection refused"))),
            options,
            new PageMetadataCache(options, TimeProvider.System),
            NullLogger<PageMetadataReader>.Instance);

        var message = await new TemplateMessageRenderer(reader).RenderAsync(
            """{"content":"**{{title}}**\n{{page:description|intro}}"}""", Item(description: "Intro\n\nRest"), CancellationToken.None);

        Assert.Equal("**Hello**\nIntro", message.Content);
    }
}
