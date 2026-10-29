namespace Comunibot.Application.Messaging;

public interface IWhatsAppInbox
{
    // Commit the whole batch atomically; repeated provider IDs must not create new rows.
    Task StoreAsync(IReadOnlyList<InboundWhatsAppMessage> messages, CancellationToken cancellationToken);
}
