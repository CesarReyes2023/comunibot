namespace Comunibot.Domain.Cases;

public static class CaseLifecycle
{
    public static bool IsState(string? state) => state is "open" or "in_progress" or "resolved" or "closed";
    public static bool CanTransition(string current, string next) => IsState(current) &&
        (current == next || (current, next) is ("open", "in_progress") or ("in_progress", "resolved")
            or ("resolved", "closed") or ("resolved", "in_progress") or ("closed", "in_progress"));
    public static bool IsOutcome(string? outcome) => outcome is "collection_completed" or "redirected" or "unable_to_confirm";
    public static bool IsValidUpdate(string? state, string? outcome, DateTimeOffset? followUpAt) =>
        IsState(state) && (state is "resolved" or "closed"
            ? IsOutcome(outcome) && followUpAt is null : outcome is null);
}
