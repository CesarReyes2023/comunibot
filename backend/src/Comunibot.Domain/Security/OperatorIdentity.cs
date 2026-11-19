namespace Comunibot.Domain.Security;

public static class OperatorIdentity
{
    public static bool IsValid(string? subject, string? issuer)
        => !string.IsNullOrWhiteSpace(subject) && subject.Length <= 256
            && !string.IsNullOrWhiteSpace(issuer) && issuer.Length <= 256;
}
