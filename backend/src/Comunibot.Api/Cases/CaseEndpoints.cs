using Comunibot.Api.Security;
using Comunibot.Application.Cases;

namespace Comunibot.Api.Cases;

public static class CaseEndpoints
{
    public static IEndpointRouteBuilder MapCommunityCases(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/conversations/{id:guid}/case").RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        group.MapPost("", async (Guid id, ICommunityCases store, CancellationToken ct) =>
            id == Guid.Empty ? Results.BadRequest() : Result(await store.CreateAsync(id, ct)));
        group.MapGet("", async (Guid id, ICommunityCases store, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var entry = await store.GetAsync(id, ct);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        });
        group.MapPatch("", async (Guid id, CaseUpdate input, ICommunityCases store, CancellationToken ct) =>
            id == Guid.Empty || !input.IsValid() ? Results.BadRequest() : Result(await store.UpdateAsync(id, input, ct)));
        group.MapGet("/history", async (Guid id, long? after, int? limit, ICommunityCases store, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (after < 0 || limit is < 1 or > 100) return Results.BadRequest();
            var history = await store.HistoryAsync(id, after ?? 0, limit ?? 50, ct);
            return history is null ? Results.NotFound() : Results.Ok(history);
        });
        endpoints.MapGet("/api/cases", async (Guid? after, int? limit, bool? dueOnly, ICommunityCases store, CancellationToken ct) =>
            after == Guid.Empty || limit is < 1 or > 100 ? Results.BadRequest()
                : Results.Ok(await store.ListAsync(after, limit ?? 50, dueOnly ?? false, ct)))
            .RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        return endpoints;
    }
    private static IResult Result(CaseResult result) => result.Kind switch
    {
        CaseResultKind.Success => Results.Ok(result.Entry),
        CaseResultKind.NotFound => Results.NotFound(),
        _ => Results.Conflict()
    };
}
