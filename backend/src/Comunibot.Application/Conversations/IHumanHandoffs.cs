namespace Comunibot.Application.Conversations;

public sealed record HandoffEntry(Guid ConversationId, string Reason, string State, long Version, DateTime UpdatedAt);
public enum HandoffResultKind { Success, NotFound, Conflict }
public sealed record HandoffResult(HandoffResultKind Kind, HandoffEntry? Entry = null);

public interface IHumanHandoffs
{
    Task<HandoffResult> RequestAsync(Guid conversationId, string reason, CancellationToken ct);
    Task<HandoffEntry?> GetAsync(Guid conversationId, CancellationToken ct);
    Task<HandoffResult> TransitionAsync(Guid conversationId, string state, long expectedVersion, CancellationToken ct);
    Task<IReadOnlyList<HandoffEntry>> ListOpenAsync(Guid? after, int limit, CancellationToken ct);
}
