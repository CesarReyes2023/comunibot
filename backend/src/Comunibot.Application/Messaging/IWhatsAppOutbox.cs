namespace Comunibot.Application.Messaging;

public sealed record OutboxEntry(Guid Id, Guid InboxId, Guid ConversationId, string Body, string State);
public enum OutboxResultKind { Success, NotFound, Conflict }
public sealed record OutboxResult(OutboxResultKind Kind, OutboxEntry? Entry = null);

public interface IWhatsAppOutbox
{
    Task<OutboxResult> PrepareAsync(Guid inboxId, string body, CancellationToken cancellationToken);
    Task<OutboxEntry?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<OutboxResult> ReviewAsync(Guid id, Func<string, string?> decide, CancellationToken cancellationToken);
}
