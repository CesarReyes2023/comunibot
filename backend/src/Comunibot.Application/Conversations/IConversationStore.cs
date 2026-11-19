namespace Comunibot.Application.Conversations;

public record StoredMessage(long Sequence, string Role, string Content, DateTime CreatedAt);
public record ConversationHistory(Guid Id, IReadOnlyList<StoredMessage> Messages);

public record ConversationSummary(Guid Id, DateTime CreatedAt, DateTime? LastMessageAt, long MessageCount);

public interface IConversationStore
{
    Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid? after, int limit, CancellationToken ct);
    Task<ConversationReply?> AppendGuidedExchangeAsync(Guid id, bool create, string message,
        Func<Comunibot.Domain.Conversations.CollectionIntake, Comunibot.Application.Knowledge.KnowledgeEntry?, CollectionTurn> advance, CancellationToken ct);
    Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken);
    Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken);
}
