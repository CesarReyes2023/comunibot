namespace Comunibot.Application.Messaging;

public sealed record WhatsAppMessageDecision(string? Content, string? RejectionCode);

public interface IWhatsAppProcessingStore
{
    // Select, prepare and persist one pending message atomically. False means no work acquired.
    Task<bool> ProcessNextAsync(Func<string, WhatsAppMessageDecision> prepare, CancellationToken cancellationToken);
}
