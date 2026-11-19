namespace Comunibot.Application.Security;

public sealed record LocalAccount(string Subject, string Role);

public interface ILocalAccounts
{
    Task CreateAdministratorAsync(string username, string password, CancellationToken ct);
    Task<LocalAccount?> AuthenticateAsync(string username, string password, CancellationToken ct);
    Task<bool> IsEnabledAsync(string subject, CancellationToken ct);
}
