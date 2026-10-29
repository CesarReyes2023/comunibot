using Comunibot.Application.Conversations;
using Comunibot.Api.Security;

namespace Comunibot.Api.Conversations;

public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/chat", SendAsync).WithName("Chat").RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        endpoints.MapGet("/api/conversations/{id:guid}", GetAsync).RequireAuthorization(OperatorSecurity.ConversationsPolicy);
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
}
