namespace Comunibot.Domain.Conversations;

public sealed record SubmissionDecision(Guid OfferId, string Decision);

public static class SubmissionAuthorization
{
    public static SubmissionDecision? Parse(string message)
    {
        var parts = message.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || (!parts[1].Equals("send", StringComparison.OrdinalIgnoreCase) && !parts[1].Equals("envio", StringComparison.OrdinalIgnoreCase))
            || !Guid.TryParseExact(parts[2], "D", out var id) || id == Guid.Empty) return null;
        var decision = parts[0].ToLowerInvariant() switch
        {
            "authorize" or "autorizo" => "approved", "reject" or "rechazo" => "rejected", "revoke" or "revoco" => "revoked", _ => null
        };
        return decision is null ? null : new(id, decision);
    }
    public static bool CanTransition(string state, string decision) =>
        (state, decision) is ("pending", "approved") or ("pending", "rejected") or ("approved", "revoked");
}
