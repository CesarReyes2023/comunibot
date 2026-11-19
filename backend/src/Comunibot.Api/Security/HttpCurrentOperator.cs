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
            throw new InvalidOperationException("The operation requires an authenticated operator.");
        return user.FindFirst(name)?.Value
            ?? throw new InvalidOperationException("The validated operator identity is missing.");
    }
}
