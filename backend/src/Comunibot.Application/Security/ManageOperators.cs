using Comunibot.Domain.Security;

namespace Comunibot.Application.Security;

public sealed class ManageOperators(IOperatorDirectory store, ICurrentOperator actor)
{
    public static bool IsValidIdentity(string? subject, string? issuer) => OperatorIdentity.IsValid(subject, issuer);

    public Task<RegisteredOperator> SetAsync(string subject, string issuer, bool enabled, CancellationToken ct)
    {
        Validate(subject, issuer);
        return store.SetAsync(subject, issuer, enabled, ct);
    }

    public Task<RegisteredOperator?> FindAsync(string subject, string issuer, CancellationToken ct)
    {
        Validate(subject, issuer);
        return store.FindAsync(subject, issuer, ct);
    }

    private void Validate(string subject, string issuer)
    {
        if (!actor.IsAdministrator) throw new UnauthorizedAccessException();
        if (!IsValidIdentity(subject, issuer)) throw new ArgumentException("Identidad inválida.");
    }
}
