namespace Comunibot.Application.Conversations;

public record StoredMessage(long Sequence, string Role, string Content, DateTime CreatedAt);
public record ConversationHistory(Guid Id, IReadOnlyList<StoredMessage> Messages);

public interface IConversationStore
{
    Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken);
    Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken);
}
