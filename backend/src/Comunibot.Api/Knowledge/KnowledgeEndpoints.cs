using Comunibot.Api.Security;
using Comunibot.Application.Knowledge;

namespace Comunibot.Api.Knowledge;

public static class KnowledgeEndpoints
{
    public sealed record ReviewKnowledge(string? State, long Version, bool ConfirmedReview);

    public static IEndpointRouteBuilder MapCuratedKnowledge(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/knowledge").RequireAuthorization(OperatorSecurity.AssignmentPolicy);
        group.MapGet("/questions", () => Results.Ok(CommunityQuestions.All.Select(q => new { q.Id, q.Topic, q.Question })));
        group.MapPost("", async (KnowledgeDraft input, ICuratedKnowledge store, CancellationToken ct) =>
        {
            if (!input.IsValid()) return Results.BadRequest();
            var entry = await store.CreateAsync(input, ct);
            return Results.Created($"/api/knowledge/{entry.Id}", entry);
        });
        group.MapGet("", async (Guid? after, int? limit, ICuratedKnowledge store, CancellationToken ct) =>
            after == Guid.Empty || limit is < 1 or > 100 ? Results.BadRequest()
                : Results.Ok(await store.ListAsync(after, limit ?? 50, ct)));
        group.MapGet("/{id:guid}", async (Guid id, ICuratedKnowledge store, CancellationToken ct) =>
        {
            var entry = await store.GetAsync(id, ct);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        });
        group.MapPatch("/{id:guid}", async (Guid id, ReviewKnowledge input, ICuratedKnowledge store, CancellationToken ct) =>
        {
            if (id == Guid.Empty || input.Version < 1 || input.State is not ("approved" or "withdrawn")
                || !input.ConfirmedReview) return Results.BadRequest();
            var result = await store.ReviewAsync(id, input.State, input.Version, ct);
            return result.Kind switch
            {
                KnowledgeResultKind.Success => Results.Ok(result.Entry),
                KnowledgeResultKind.NotFound => Results.NotFound(),
                _ => Results.Conflict()
            };
        });
        return endpoints;
    }
}
