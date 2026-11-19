namespace Comunibot.Application.Security;

// Stable identity from a validated credential, never from the request body.
public interface ICurrentOperator
{
    string Subject { get; }
    string Issuer { get; }
    bool IsAdministrator { get; }
}
