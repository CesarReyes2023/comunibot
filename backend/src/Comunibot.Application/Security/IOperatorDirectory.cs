namespace Comunibot.Application.Security;

public sealed record RegisteredOperator(string Subject, string Issuer, bool Enabled);

public interface IOperatorDirectory
{
    Task<RegisteredOperator> SetAsync(string subject, string issuer, bool enabled, CancellationToken ct);
    Task<RegisteredOperator?> FindAsync(string subject, string issuer, CancellationToken ct);
}
