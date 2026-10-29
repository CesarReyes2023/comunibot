namespace Comunibot.Application.Messaging;

public sealed record InboundWhatsAppMessage(
    string PhoneNumberId,
    string ProviderMessageId,
    string SenderId,
    DateTime SentAtUtc,
    string MessageType,
    string? Text);
