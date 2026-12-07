using InformadoRSS.Core;
using InformadoRSS.Templates;

namespace InformadoRSS.Tests.Templates;

public sealed class TemplatePlaceholdersTests
{
    private const string Description = "Preview text of the issue\n\nDate | Read online\n\nFirst paragraph of the body, long enough to cut.";

    private static FeedItem Item(string? description = Description, string? image = null, IReadOnlyList<string>? contentImages = null) =>
        new("id-1", "Hello", "https://example.org/hello", null, description, null, null, [], image)
        {
            ContentImageUrls = contentImages ?? [],
            FeedTitle = "Weekly Pixels",
        };

    [Theory]
    [InlineData("{{description:20}}", "Preview text of the…")]
    [InlineData("{{ Description : 1000 }}", Description)]
    [InlineData("{{intro}}", "Preview text of the issue")]
    [InlineData("{{intro:15}}", "Preview text…")]
    [InlineData("{{feed}}", "Weekly Pixels")]
    public void ExpandsTextPlaceholders(string template, string expected)
    {
        Assert.Equal(expected, TemplatePlaceholders.Expand(template, Item()));
    }

    [Fact]
    public void IntroIsTheWholeTextWithoutParagraphs()
    {
        Assert.Equal("Only one\nparagraph", TemplatePlaceholders.Expand("{{intro}}", Item("Only one\nparagraph")));
    }

    [Fact]
    public void MissingDescriptionExpandsToEmpty()
    {
        Assert.Equal("[][][]", TemplatePlaceholders.Expand("[{{description:10}}][{{intro}}][{{intro:5}}]", Item(description: null)));
    }

    [Fact]
    public void ImageNumbersTheContentImages()
    {
        var item = Item(contentImages: ["https://cdn.example.org/banner.jpg", "https://cdn.example.org/article.jpg"]);

        Assert.Equal(
            "https://cdn.example.org/banner.jpg|https://cdn.example.org/article.jpg|",
            TemplatePlaceholders.Expand("{{image:1}}|{{image:2}}|{{image:3}}", item));
    }

    [Fact]
    public void ImagePrefersTheDeclaredImageAndFallsBackToTheFirstContentImage()
    {
        string[] content = ["https://cdn.example.org/first.jpg", "https://cdn.example.org/second.jpg"];

        Assert.Equal("https://example.org/cover.png", TemplatePlaceholders.Expand("{{image}}", Item(image: "https://example.org/cover.png", contentImages: content)));
        Assert.Equal("https://cdn.example.org/first.jpg", TemplatePlaceholders.Expand("{{image}}", Item(contentImages: content)));
        Assert.Equal(string.Empty, TemplatePlaceholders.Expand("{{image}}", Item()));
    }

    [Theory]
    [InlineData("{{description:1}} {{description:4096}} {{intro:300}} {{image:1}} {{image:10}} {{feed}} {{category:type}}")]
    [InlineData("{{IMAGE: 2}} {{Intro}} {{FEED}}")]
    public void AcceptsArguments(string template)
    {
        Assert.Empty(TemplatePlaceholders.FindUnknown(template));
    }

    [Theory]
    [InlineData("{{description:0}}")]
    [InlineData("{{description:4097}}")]
    [InlineData("{{description:+5}}")]
    [InlineData("{{description:1.5}}")]
    [InlineData("{{intro:}}")]
    [InlineData("{{image:0}}")]
    [InlineData("{{image:11}}")]
    [InlineData("{{image:last}}")]
    [InlineData("{{feed:1}}")]
    [InlineData("{{link:2}}")]
    public void RejectsInvalidArguments(string template)
    {
        Assert.Equal([template], TemplatePlaceholders.FindUnknown(template));
    }

    [Fact]
    public void SupportedListsEveryPlaceholder()
    {
        Assert.Equal(
            [
                "{{title}}", "{{link}}", "{{author}}", "{{feed}}", "{{description}}", "{{description:<length>}}",
                "{{intro}}", "{{intro:<length>}}", "{{image}}", "{{image:<n>}}", "{{published}}", "{{category}}",
                "{{category:<domain>}}",
            ],
            TemplatePlaceholders.Supported);
    }
}
