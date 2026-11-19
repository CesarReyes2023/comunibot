using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Comunibot.Api.Security;

namespace Comunibot.Api.Conversations;

public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/chat", SendAsync).WithName("Chat").RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        endpoints.MapGet("/api/conversations", async (string? after, string? limit, IConversationStore store, CancellationToken ct) =>
        {
            Guid? cursor = null;
            if (after is not null)
            {
                if (!Guid.TryParse(after, out var parsed) || parsed == Guid.Empty) return Results.BadRequest();
                cursor = parsed;
            }
            var size = 20;
            if (limit is not null && (!int.TryParse(limit, out size) || size is < 1 or > 100)) return Results.BadRequest();
            return Results.Ok(await store.ListAsync(cursor, size, ct));
        })
            .RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        endpoints.MapGet("/api/conversations/{id:guid}", GetAsync).RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        endpoints.MapPut("/api/conversations/{id:guid}/assignment", AssignAsync).RequireAuthorization(OperatorSecurity.AssignmentPolicy);
        return endpoints;
    }

    private static async Task<IResult> SendAsync(ChatRequest request, ConversationService service, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > ConversationService.MaxMessageLength
            || request.ConversationId == Guid.Empty)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["request"] = ["Envía un mensaje de 1 a 4000 caracteres y un identificador válido, si corresponde."]
            });
        var result = await service.SendAsync(request.Message, request.ConversationId, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> GetAsync(Guid id, IConversationStore store, CancellationToken ct)
    {
        var result = await store.GetAsync(id, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> AssignAsync(Guid id, AssignmentRequest request, AssignConversation service, CancellationToken ct)
    {
        if (id == Guid.Empty || !AssignConversation.IsValidIdentity(request.Subject, request.Issuer)) return Results.BadRequest();
        try { return await service.ExecuteAsync(id, request.Subject, request.Issuer, ct) ? Results.NoContent() : Results.NotFound(); }
        catch (OperatorNotEnabledException) { return Results.Conflict(); }
    }
}

public sealed record AssignmentRequest(string? Subject, string? Issuer);
