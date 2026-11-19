using Comunibot.Api.Security;
using Comunibot.Application.Conversations;

namespace Comunibot.Api.Conversations;

public static class HumanHandoffEndpoints
{
    public sealed record RequestHandoff(string? Reason);
    public sealed record TransitionHandoff(string? State, long Version);

    public static IEndpointRouteBuilder MapHumanHandoffs(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/conversations/{id:guid}/handoff")
            .RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        group.MapPost("", async (Guid id, RequestHandoff input, ManageHumanHandoffs service, CancellationToken ct) =>
            id == Guid.Empty || !ManageHumanHandoffs.IsReason(input.Reason) ? Results.BadRequest()
                : Result(await service.RequestAsync(id, input.Reason!, ct)));
        group.MapGet("", async (Guid id, ManageHumanHandoffs service, CancellationToken ct) =>
        {
            if (id == Guid.Empty) return Results.BadRequest();
            var entry = await service.GetAsync(id, ct);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        });
        group.MapPatch("", async (Guid id, TransitionHandoff input, ManageHumanHandoffs service, CancellationToken ct) =>
            id == Guid.Empty || !ManageHumanHandoffs.IsState(input.State) || input.Version < 1 ? Results.BadRequest()
                : Result(await service.TransitionAsync(id, input.State!, input.Version, ct)));
        endpoints.MapGet("/api/handoffs", async (Guid? after, int? limit, ManageHumanHandoffs service, CancellationToken ct) =>
        {
            if (after == Guid.Empty || limit is < 1 or > 100) return Results.BadRequest();
            return Results.Ok(await service.ListOpenAsync(after, limit ?? 50, ct));
        }).RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        return endpoints;
    }

    private static IResult Result(HandoffResult result) => result.Kind switch
    {
        HandoffResultKind.Success => Results.Ok(result.Entry),
        HandoffResultKind.NotFound => Results.NotFound(),
        _ => Results.Conflict()
    };
}
