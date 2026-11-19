namespace Comunibot.Domain.Messaging;

public static class WhatsAppDispatch
{
    // Leave ten minutes before the provider's 24-hour boundary for transport delays.
    public static readonly TimeSpan ReplyWindow = TimeSpan.FromHours(24) - TimeSpan.FromMinutes(10);
    public static bool IsEligible(DateTime lastInboundUtc, DateTime nowUtc) =>
        lastInboundUtc <= nowUtc && nowUtc - lastInboundUtc < ReplyWindow;

    public static bool IsRecipient(string value) => value.Length is >= 5 and <= 20 && value.All(char.IsAsciiDigit);
}
