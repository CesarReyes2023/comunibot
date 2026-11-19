namespace Comunibot.Application.Messaging;

public sealed record OutboundWhatsAppMessage(string PhoneNumberId, string Recipient, string Body, DateTime EligibleUntilUtc);
public sealed record DispatchReceipt(Guid OutboxId, string State, string? ProviderMessageId);
public enum DispatchClaimKind { Claimed, Existing, NotFound, Conflict, Ineligible }
public sealed record DispatchClaim(DispatchClaimKind Kind, Guid AttemptId = default,
    OutboundWhatsAppMessage? Message = null, DispatchReceipt? Receipt = null);

public interface IWhatsAppDispatchStore
{
    Task<DispatchClaim> ClaimAsync(Guid outboxId, string phoneNumberId, CancellationToken ct);
    Task<DispatchReceipt> CompleteAsync(Guid outboxId, Guid attemptId, WhatsAppSendResult result, CancellationToken ct);
}

public enum WhatsAppSendOutcome { Accepted, Rejected, Unknown }
public sealed record WhatsAppSendResult(WhatsAppSendOutcome Outcome, string? ProviderMessageId = null);

public interface IWhatsAppSender
{
    // Null means sending is disabled or configuration is incomplete.
    string? PhoneNumberId { get; }
    Task<WhatsAppSendResult> SendAsync(OutboundWhatsAppMessage message, CancellationToken ct);
}
