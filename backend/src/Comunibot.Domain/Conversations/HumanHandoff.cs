namespace Comunibot.Domain.Conversations;

public static class HumanHandoff
{
    public static bool IsRequest(string input) => input.Trim().ToLowerInvariant() is
        "human" or "operator" or "human support" or "talk to a person" or "persona" or "operador" or "atención humana" or "atencion humana" or "hablar con una persona";

    public static bool IsReason(string? reason) => reason is "missing_evidence" or "citizen_request" or "out_of_scope";
    public static bool IsState(string? state) => state is "pending" or "in_progress" or "closed";
    public static bool CanTransition(string current, string next) => IsState(current) &&
        (current == next || (current, next) is ("pending", "in_progress") or ("in_progress", "closed") or ("closed", "pending"));
}
