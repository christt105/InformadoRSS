using InformadoRSS.Templates;

namespace InformadoRSS.Tests.Templates;

public sealed class MessageLimitsTests
{
    [Theory]
    [InlineData("Short enough", 20, "Short enough")]
    [InlineData("Exactly twelve", 14, "Exactly twelve")]
    [InlineData("The quick brown fox jumps", 18, "The quick brown…")]
    [InlineData("The quick brown fox jumps", 19, "The quick brown…")]
    [InlineData("The quick brown fox jumps", 20, "The quick brown fox…")]
    [InlineData("One, two, three, four", 15, "One, two…")]
    [InlineData("Sentence ends here. Next one", 22, "Sentence ends here.")]
    [InlineData("Sentence ends here. Next one", 25, "Sentence ends here. Next…")]
    [InlineData("Line one\nline two words", 14, "Line one\nline…")]
    [InlineData("Averyveryverylongword and more", 12, "Averyveryve…")]
    [InlineData("Hi https://example.org/a/very/long/url", 20, "Hi https://example.…")]
    public void TruncateAtWordCutsAtWordBoundaries(string text, int maxLength, string expected)
    {
        var truncated = MessageLimits.TruncateAtWord(text, maxLength);

        Assert.Equal(expected, truncated);
        Assert.True(truncated.Length <= maxLength);
    }

    [Fact]
    public void TruncateAtWordDoesNotSplitSurrogatePairs()
    {
        Assert.Equal("aaaaaaaaa…", MessageLimits.TruncateAtWord(new string('a', 9) + "\U0001F600tail", 11));
    }
}
