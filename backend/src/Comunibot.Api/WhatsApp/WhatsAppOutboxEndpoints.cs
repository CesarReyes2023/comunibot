using Comunibot.Api.Security;
using Comunibot.Application.Messaging;

namespace Comunibot.Api.WhatsApp;

public sealed record PrepareAcknowledgementRequest(Guid InboxId);

public static class WhatsAppOutboxEndpoints
{
    public static IEndpointRouteBuilder MapWhatsAppOutbox(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/whatsapp/outbox").RequireAuthorization(OperatorSecurity.ConversationsPolicy);
        group.MapPost("/", async (PrepareAcknowledgementRequest request, ReviewWhatsAppOutbox service, CancellationToken ct) =>
            request.InboxId == Guid.Empty ? Results.BadRequest() : Result(await service.PrepareAsync(request.InboxId, ct)));
        group.MapGet("/{id:guid}", async (Guid id, ReviewWhatsAppOutbox service, CancellationToken ct) =>
        {
            if (id == Guid.Empty) return Results.BadRequest();
            var entry = await service.GetAsync(id, ct);
            return entry is null ? Results.NotFound() : Results.Ok(entry);
        });
        group.MapPost("/{id:guid}/approve", (Guid id, ReviewWhatsAppOutbox service, CancellationToken ct) => Review(id, true, service, ct));
        group.MapPost("/{id:guid}/cancel", (Guid id, ReviewWhatsAppOutbox service, CancellationToken ct) => Review(id, false, service, ct));
        return endpoints;
    }

    private static async Task<IResult> Review(Guid id, bool approve, ReviewWhatsAppOutbox service, CancellationToken ct)
        => id == Guid.Empty ? Results.BadRequest() : Result(await service.ReviewAsync(id, approve, ct));

    private static IResult Result(OutboxResult result) => result.Kind switch
    {
        OutboxResultKind.Success => Results.Ok(result.Entry),
        OutboxResultKind.NotFound => Results.NotFound(),
        _ => Results.Conflict()
    };
}
