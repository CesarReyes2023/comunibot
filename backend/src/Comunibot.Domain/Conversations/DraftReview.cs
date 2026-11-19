namespace Comunibot.Domain.Conversations;

public static class DraftReview
{
    public static bool IsDecision(string? decision) => decision is "approved" or "rejected" or "revoked";
    public static bool CanTransition(string state, string decision) =>
        (state, decision) is ("pending", "approved") or ("pending", "rejected") or ("approved", "revoked");
}
