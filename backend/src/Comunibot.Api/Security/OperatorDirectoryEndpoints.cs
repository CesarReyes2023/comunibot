using Comunibot.Application.Security;

namespace Comunibot.Api.Security;

public sealed record OperatorRegistrationRequest(string? Subject, string? Issuer, bool? Enabled);
public sealed record OperatorLookupRequest(string? Subject, string? Issuer);

public static class OperatorDirectoryEndpoints
{
    public static IEndpointRouteBuilder MapOperatorDirectory(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/operators").RequireAuthorization(OperatorSecurity.AssignmentPolicy);
        group.MapPut("/registration", async (OperatorRegistrationRequest request, ManageOperators service, CancellationToken ct) =>
        {
            if (!ManageOperators.IsValidIdentity(request.Subject, request.Issuer) || request.Enabled is null) return Results.BadRequest();
            return Results.Ok(await service.SetAsync(request.Subject!, request.Issuer!, request.Enabled.Value, ct));
        });
        group.MapPost("/lookup", async (OperatorLookupRequest request, ManageOperators service, CancellationToken ct) =>
        {
            if (!ManageOperators.IsValidIdentity(request.Subject, request.Issuer)) return Results.BadRequest();
            var result = await service.FindAsync(request.Subject!, request.Issuer!, ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
        return endpoints;
    }
}
