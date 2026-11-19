using System.Text.Json;
using Comunibot.Application.Messaging;
using Comunibot.WhatsApp.Webhooks;
using Microsoft.Extensions.Options;

namespace Comunibot.Api.WhatsApp;

public static class WhatsAppWebhookEndpoints
{
    public const int MaxBodyBytes = 1024 * 1024;

    public static IEndpointRouteBuilder MapWhatsAppWebhook(this IEndpointRouteBuilder endpoints)
    {
        // Meta authenticates POSTs with its app signature, not operator JWTs.
        endpoints.MapGet("/api/webhooks/whatsapp", Verify).AllowAnonymous();
        endpoints.MapPost("/api/webhooks/whatsapp", ReceiveAsync).AllowAnonymous();
        return endpoints;
    }

    private static IResult Verify(HttpRequest request, IOptions<WhatsAppWebhookOptions> settings)
    {
        var options = settings.Value;
        if (!options.IsConfigured) return Results.StatusCode(503);
        var query = request.Query;
        if (query["hub.mode"].Count != 1 || query["hub.mode"] != "subscribe"
            || query["hub.verify_token"].Count != 1 || query["hub.challenge"].Count != 1)
            return Results.BadRequest();
        if (!WebhookSignature.TokenMatches(query["hub.verify_token"].ToString(), options.VerifyToken))
            return Results.StatusCode(403);
        var challenge = query["hub.challenge"].ToString();
        return string.IsNullOrWhiteSpace(challenge) || challenge.Length > 1024
            ? Results.BadRequest() : Results.Text(challenge, "text/plain");
    }

    private static async Task<IResult> ReceiveAsync(HttpRequest request,
        IOptions<WhatsAppWebhookOptions> settings, IServiceProvider services, CancellationToken ct)
    {
        var options = settings.Value;
        if (!options.IsConfigured) return Results.StatusCode(503);
        if (request.ContentLength > MaxBodyBytes) return Results.StatusCode(413);
        var signature = request.Headers["X-Hub-Signature-256"];
        if (signature.Count != 1) return Results.Unauthorized();

        // Bound streaming requests too; never trust Content-Length as the only limit.
        using var body = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await request.Body.ReadAsync(buffer, ct)) != 0)
        {
            if (body.Length + count > MaxBodyBytes) return Results.StatusCode(413);
            await body.WriteAsync(buffer.AsMemory(0, count), ct);
        }
        var bytes = body.ToArray();
        if (!WebhookSignature.IsValid(bytes, signature[0], options.AppSecret)) return Results.Unauthorized();
        IReadOnlyList<InboundWhatsAppMessage> messages;
        IReadOnlyList<WhatsAppDeliveryEvent> statuses;
        try
        {
            messages = WhatsAppPayloadParser.Parse(bytes, options.PhoneNumberId);
            statuses = WhatsAppPayloadParser.ParseStatuses(bytes, options.PhoneNumberId);
        }
        catch (JsonException) { return Results.BadRequest(); }
        catch (UnauthorizedAccessException) { return Results.StatusCode(403); }
        if (messages.Count > 0)
            await services.GetRequiredService<IWhatsAppInbox>().StoreAsync(messages, ct);
        if (statuses.Count > 0)
            await services.GetRequiredService<IWhatsAppDeliveryStore>().StoreAsync(statuses, ct);
        // Database failures propagate as 5xx, so an uncommitted delivery is never acknowledged.
        return Results.Ok();
    }
}
