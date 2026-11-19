namespace Comunibot.Domain.Messaging;

public static class WhatsAppDelivery
{
    // Evidence of delivery/read must not be erased by a delayed failure or sent event.
    public static string? Summarize(IEnumerable<string> statuses)
    {
        var known = statuses.ToHashSet(StringComparer.Ordinal);
        if (known.Contains("read")) return "read";
        if (known.Contains("delivered")) return "delivered";
        if (known.Contains("failed")) return "failed";
        return known.Contains("sent") ? "sent" : null;
    }
}
