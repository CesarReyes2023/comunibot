namespace Comunibot.Application.Messaging;

public enum DispatchResultKind { Completed, NotFound, Conflict, Ineligible, Disabled }
public sealed record DispatchResult(DispatchResultKind Kind, DispatchReceipt? Receipt = null);

public sealed class DispatchWhatsAppOutbox(IWhatsAppDispatchStore store, IWhatsAppSender sender)
{
    public async Task<DispatchResult> ExecuteAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return new(DispatchResultKind.Conflict);
        if (sender.PhoneNumberId is not { } phone) return new(DispatchResultKind.Disabled);
        var claim = await store.ClaimAsync(id, phone, ct);
        if (claim.Kind == DispatchClaimKind.Existing) return new(DispatchResultKind.Completed, claim.Receipt);
        if (claim.Kind != DispatchClaimKind.Claimed)
            return new(claim.Kind switch
            {
                DispatchClaimKind.NotFound => DispatchResultKind.NotFound,
                DispatchClaimKind.Ineligible => DispatchResultKind.Ineligible,
                _ => DispatchResultKind.Conflict
            });

        // Once the durable claim exists, a disconnected caller must not lose the outcome.
        // No network call runs inside the reservation transaction, and no send is retried.
        WhatsAppSendResult result;
        if (DateTime.UtcNow >= claim.Message!.EligibleUntilUtc)
            result = new(WhatsAppSendOutcome.Rejected);
        else
        {
            using var sendTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try { result = await sender.SendAsync(claim.Message, sendTimeout.Token); }
            catch (Exception) { result = new(WhatsAppSendOutcome.Unknown); }
        }
        using var completionTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var receipt = await store.CompleteAsync(id, claim.AttemptId, result, completionTimeout.Token);
        return new(DispatchResultKind.Completed, receipt);
    }
}
