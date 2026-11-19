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
        group.MapGet("/{id:guid}/delivery", async (Guid id, IWhatsAppDeliveryStore store, CancellationToken ct) =>
        {
            if (id == Guid.Empty) return Results.BadRequest();
            var receipt = await store.GetAsync(id, ct);
            return receipt is null ? Results.NotFound() : Results.Ok(receipt);
        });
        group.MapPost("/{id:guid}/cancel", (Guid id, ReviewWhatsAppOutbox service, CancellationToken ct) => Review(id, false, service, ct));
        group.MapPost("/{id:guid}/dispatch", async (Guid id, IHostEnvironment environment, DispatchWhatsAppOutbox service, CancellationToken ct) =>
        {
            if (id == Guid.Empty) return Results.BadRequest();
            if (!environment.IsDevelopment()) return Results.NotFound();
            var result = await service.ExecuteAsync(id, ct);
            return result.Kind switch
            {
                DispatchResultKind.Completed => Results.Ok(result.Receipt),
                DispatchResultKind.NotFound => Results.NotFound(),
                DispatchResultKind.Disabled => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
                _ => Results.Conflict()
            };
        }).RequireAuthorization(OperatorSecurity.AssignmentPolicy);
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
