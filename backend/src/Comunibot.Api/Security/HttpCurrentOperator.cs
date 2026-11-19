using Comunibot.Application.Security;

namespace Comunibot.Api.Security;

public sealed class HttpCurrentOperator(IHttpContextAccessor accessor) : ICurrentOperator
{
    public string Subject => GetClaim("sub");
    public string Issuer => GetClaim("iss");
    public bool IsAdministrator => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && user.IsInRole("Administrator");

    private string GetClaim(string name)
    {
        var user = accessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
            throw new InvalidOperationException("La operación requiere un operador autenticado.");
        return user.FindFirst(name)?.Value
            ?? throw new InvalidOperationException("Falta la identidad validada del operador.");
    }
}
