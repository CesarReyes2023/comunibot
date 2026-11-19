using Comunibot.Api.Security;
using Comunibot.Application.Conversations;

namespace Comunibot.Api.Conversations;

public static class LocalDraftReviewEndpoints
{
    public sealed record DecisionRequest(long MessageSequence, string? ContentHash, long Version, string? Decision, bool ConfirmedLocalTest);
    public static IEndpointRouteBuilder MapLocalDraftReviews(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/conversations/{id:guid}/draft-review")
            .RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        group.MapGet("", async (Guid id, ILocalDraftReviews store, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var result = await store.GetAsync(id, ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
        group.MapPost("", async (Guid id, DecisionRequest input, ILocalDraftReviews store, HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (id == Guid.Empty || !input.ConfirmedLocalTest
                || !LocalDraftReviewInput.IsValid(input.MessageSequence, input.ContentHash, input.Version, input.Decision)) return Results.BadRequest();
            var result = await store.DecideAsync(id, input.MessageSequence, input.ContentHash!, input.Version, input.Decision!, ct);
            return result.Kind switch
            {
                DraftReviewResultKind.Success => Results.Ok(result.Review),
                DraftReviewResultKind.NotFound => Results.NotFound(),
                _ => Results.Conflict()
            };
        });
        return endpoints;
    }
}
