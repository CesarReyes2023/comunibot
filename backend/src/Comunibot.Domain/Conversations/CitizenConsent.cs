namespace Comunibot.Domain.Conversations;

public static class CitizenConsent
{
    public static string? Decide(string? state, string message) => message.Trim().ToLowerInvariant() switch
    {
        "accept data" or "acepto datos" when state is "offered" => "accepted",
        "decline data" or "rechazo datos" when state is "offered" or "accepted" => "declined",
        "revoke data" or "revoco datos" when state is "accepted" => "revoked",
        "privacy" or "privacidad" => "offered",
        _ => null
    };
}
