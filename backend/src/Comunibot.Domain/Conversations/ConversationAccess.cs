namespace Comunibot.Domain.Conversations;

public static class ConversationAccess
{
    public static bool Allows(bool administrator, string subject, string issuer, string? assignedSubject, string? assignedIssuer)
        => administrator || (assignedSubject is not null && assignedIssuer is not null
            && subject == assignedSubject && issuer == assignedIssuer);
}
