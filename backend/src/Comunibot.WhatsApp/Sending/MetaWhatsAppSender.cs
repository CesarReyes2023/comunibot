using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Comunibot.Application.Messaging;

namespace Comunibot.WhatsApp.Sending;

public sealed class MetaWhatsAppSender(HttpClient client, WhatsAppSendSettings settings) : IWhatsAppSender
{
    public string? PhoneNumberId => settings.IsConfigured ? settings.PhoneNumberId : null;

    public async Task<WhatsAppSendResult> SendAsync(OutboundWhatsAppMessage message, CancellationToken ct)
    {
        if (PhoneNumberId is null || message.PhoneNumberId != PhoneNumberId)
            return new(WhatsAppSendOutcome.Rejected);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/{settings.ApiVersion}/{PhoneNumberId}/messages");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AccessToken);
        request.Content = JsonContent.Create(new
        {
            messaging_product = "whatsapp", recipient_type = "individual", to = message.Recipient,
            type = "text", text = new { preview_url = false, body = message.Body }
        });
        try
        {
            using var response = await client.SendAsync(request, ct);
            // Timeouts, server errors, redirects and malformed responses cannot prove non-delivery.
            if ((int)response.StatusCode is >= 400 and < 500 && (int)response.StatusCode != 408)
                return new(WhatsAppSendOutcome.Rejected);
            if (!response.IsSuccessStatusCode) return new(WhatsAppSendOutcome.Unknown);
            using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (payload.RootElement.TryGetProperty("messages", out var messages)
                && messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() == 1
                && messages[0].TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
                && id.GetString() is { Length: > 0 and <= 512 } value && !string.IsNullOrWhiteSpace(value)
                && !value.Any(char.IsControl))
                return new(WhatsAppSendOutcome.Accepted, value);
            return new(WhatsAppSendOutcome.Unknown);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            // Do not log provider response bodies, recipient IDs, payloads or credentials.
            return new(WhatsAppSendOutcome.Unknown);
        }
    }
}
