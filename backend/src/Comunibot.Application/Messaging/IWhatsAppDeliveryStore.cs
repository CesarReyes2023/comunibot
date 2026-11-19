namespace Comunibot.Application.Messaging;

public sealed record WhatsAppDeliveryEvent(string PhoneNumberId, string ProviderMessageId,
    string RecipientId, string Status, DateTime OccurredAtUtc);

public sealed record WhatsAppDeliveryReceipt(Guid OutboxId, string DispatchState,
    string? DeliveryState, IReadOnlyList<WhatsAppDeliveryEvent> Events);

public interface IWhatsAppDeliveryStore
{
    Task StoreAsync(IReadOnlyList<WhatsAppDeliveryEvent> events, CancellationToken ct);
    Task<WhatsAppDeliveryReceipt?> GetAsync(Guid outboxId, CancellationToken ct);
}
