namespace Comunibot.Domain.Conversations;

public sealed record ChatMessage
{
    public const int MaxLength = 4000;

    public string Content { get; }

    public ChatMessage(string? content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > MaxLength)
            throw new ArgumentException($"The message must contain between 1 and {MaxLength} characters.", nameof(content));

        Content = content.Trim();
    }
}
