namespace Comunibot.Domain.Messaging;

public static class OutboxReview
{
    public const string Pending = "pending_review";
    public const string Approved = "approved";
    public const string Cancelled = "cancelled";

    // Same-state retries are idempotent. Cancellation is final.
    public static string? Decide(string current, bool approve) => (current, approve) switch
    {
        (Pending or Approved, true) => Approved,
        (Pending or Approved or Cancelled, false) => Cancelled,
        _ => null
    };
}
