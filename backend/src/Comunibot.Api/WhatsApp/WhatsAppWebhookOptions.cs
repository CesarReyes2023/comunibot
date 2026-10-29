namespace Comunibot.Api.WhatsApp;

public sealed class WhatsAppWebhookOptions
{
    public string VerifyToken { get; set; } = "";
    public string AppSecret { get; set; } = "";
    public string PhoneNumberId { get; set; } = "";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(VerifyToken)
        && !string.IsNullOrWhiteSpace(AppSecret) && !string.IsNullOrWhiteSpace(PhoneNumberId);
}
