using Comunibot.Application.Security;
using Comunibot.Domain.Security;

namespace Comunibot.Application.Conversations;

public sealed class AssignConversation(IConversationAssignments store, ICurrentOperator actor)
{
    public Task<bool> ExecuteAsync(Guid id, string? subject, string? issuer, CancellationToken ct)
    {
        if (!actor.IsAdministrator) throw new UnauthorizedAccessException();
        if (id == Guid.Empty || !IsValidIdentity(subject, issuer)) throw new ArgumentException("Identidad de asignación inválida.");
        return store.SetAsync(id, subject, issuer, ct);
    }

    public static bool IsValidIdentity(string? subject, string? issuer)
        => (subject is null && issuer is null) || OperatorIdentity.IsValid(subject, issuer);
}
