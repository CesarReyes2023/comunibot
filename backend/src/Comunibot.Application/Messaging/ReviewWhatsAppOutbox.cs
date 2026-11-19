using Comunibot.Domain.Messaging;

namespace Comunibot.Application.Messaging;

public sealed class ReviewWhatsAppOutbox(IWhatsAppOutbox store)
{
    public const string Acknowledgement = "Hello, I am the automated Comunibot assistant. We received your message. This pilot covers missed garbage and recycling collections in Queens. We have not submitted a request to NYC 311 or confirmed any deadlines. Avoid sharing personal information.";

    public Task<OutboxResult> PrepareAsync(Guid inboxId, CancellationToken ct)
    {
        RequireId(inboxId);
        return store.PrepareAsync(inboxId, Acknowledgement, ct);
    }

    public Task<OutboxEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        RequireId(id);
        return store.GetAsync(id, ct);
    }

    public Task<OutboxResult> ReviewAsync(Guid id, bool approve, CancellationToken ct)
    {
        RequireId(id);
        return store.ReviewAsync(id, current => OutboxReview.Decide(current, approve), ct);
    }

    private static void RequireId(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException("The identifier cannot be empty.", nameof(id));
    }
}
