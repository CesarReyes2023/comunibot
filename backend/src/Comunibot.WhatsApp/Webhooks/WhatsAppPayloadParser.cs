using System.Globalization;
using System.Text.Json;
using Comunibot.Application.Messaging;

namespace Comunibot.WhatsApp.Webhooks;

public static class WhatsAppPayloadParser
{
    public static IReadOnlyList<InboundWhatsAppMessage> Parse(ReadOnlyMemory<byte> body, string allowedPhoneNumberId)
    {
        using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32 });
        var root = document.RootElement;
        if (String(root, "object", 64) != "whatsapp_business_account") throw Invalid();
        var messages = new List<InboundWhatsAppMessage>();
        foreach (var entry in Array(root, "entry"))
        foreach (var change in Array(entry, "changes"))
        {
            if (String(change, "field", 128) != "messages") continue;
            var value = Property(change, "value");
            if (String(value, "messaging_product", 32) != "whatsapp") throw Invalid();
            if (!value.TryGetProperty("messages", out _)) continue; // Delivery status notification.
            var phone = String(Property(value, "metadata"), "phone_number_id", 128);
            if (!string.Equals(phone, allowedPhoneNumberId, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("Unauthorized receiving number.");
            foreach (var message in Array(value, "messages"))
            {
                if (messages.Count >= 1000) throw Invalid();
                var id = String(message, "id", 512);
                var sender = String(message, "from", 128);
                var type = String(message, "type", 64);
                if (!long.TryParse(String(message, "timestamp", 20), NumberStyles.None,
                        CultureInfo.InvariantCulture, out var seconds)) throw Invalid();
                DateTime sentAt;
                try { sentAt = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime; }
                catch (ArgumentOutOfRangeException) { throw Invalid(); }
                var text = type == "text" ? String(Property(message, "text"), "body", 65536) : null;
                messages.Add(new(phone, id, sender, sentAt, type, text));
            }
        }
        return messages;
    }

    public static IReadOnlyList<WhatsAppDeliveryEvent> ParseStatuses(ReadOnlyMemory<byte> body, string allowedPhoneNumberId)
    {
        using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32 });
        var root = document.RootElement;
        if (String(root, "object", 64) != "whatsapp_business_account") throw Invalid();
        var events = new List<WhatsAppDeliveryEvent>();
        foreach (var entry in Array(root, "entry"))
        foreach (var change in Array(entry, "changes"))
        {
            if (String(change, "field", 128) != "messages") continue;
            var value = Property(change, "value");
            if (String(value, "messaging_product", 32) != "whatsapp") throw Invalid();
            if (!value.TryGetProperty("statuses", out _)) continue;
            var phone = String(Property(value, "metadata"), "phone_number_id", 128);
            if (phone != allowedPhoneNumberId) throw new UnauthorizedAccessException("Unauthorized receiving number.");
            foreach (var status in Array(value, "statuses"))
            {
                if (events.Count >= 1000) throw Invalid();
                if (!long.TryParse(String(status, "timestamp", 20), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var seconds)) throw Invalid();
                DateTime occurredAt;
                try { occurredAt = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime; }
                catch (ArgumentOutOfRangeException) { throw Invalid(); }
                events.Add(new(phone, String(status, "id", 512), String(status, "recipient_id", 128),
                    String(status, "status", 64), occurredAt));
            }
        }
        return events;
    }

    private static JsonElement Property(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) throw Invalid();
        return value;
    }

    private static JsonElement.ArrayEnumerator Array(JsonElement element, string name)
    {
        var value = Property(element, name);
        if (value.ValueKind != JsonValueKind.Array) throw Invalid();
        return value.EnumerateArray();
    }

    private static string String(JsonElement element, string name, int maxLength)
    {
        var value = Property(element, name);
        if (value.ValueKind != JsonValueKind.String) throw Invalid();
        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text) || text.Length > maxLength || text.Contains('\0')) throw Invalid();
        return text;
    }

    private static JsonException Invalid() => new("The WhatsApp event does not match the expected contract.");
}
