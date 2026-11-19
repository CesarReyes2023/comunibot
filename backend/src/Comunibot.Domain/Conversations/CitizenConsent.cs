namespace Comunibot.Domain.Conversations;

public static class CitizenConsent
{
    public static string? Decide(string? state, string message) => message.Trim().ToLowerInvariant() switch
    {
        "acepto datos" when state is "offered" => "accepted",
        "rechazo datos" when state is "offered" or "accepted" => "declined",
        "revoco datos" when state is "accepted" => "revoked",
        "privacidad" => "offered",
        _ => null
    };
}
