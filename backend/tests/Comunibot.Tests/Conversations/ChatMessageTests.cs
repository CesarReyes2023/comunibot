using Comunibot.Domain.Conversations;

namespace Comunibot.Tests.Conversations;

public class ChatMessageTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public void RejectsEmptyContent(string? content)
        => Assert.Throws<ArgumentException>(() => new ChatMessage(content));

    [Fact]
    public void EnforcesLengthBeforeTrimming()
    {
        Assert.Equal(4000, new ChatMessage(new string('a', 4000)).Content.Length);
        Assert.Throws<ArgumentException>(() => new ChatMessage(new string('a', 4000) + " "));
    }

    [Fact]
    public void NormalizesSurroundingWhitespace()
        => Assert.Equal("basura en Queens", new ChatMessage("  basura en Queens\r\n").Content);
}
