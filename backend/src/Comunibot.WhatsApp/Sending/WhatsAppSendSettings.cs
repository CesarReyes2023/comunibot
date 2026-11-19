using System.Text.RegularExpressions;

namespace Comunibot.WhatsApp.Sending;

// Not a record: do not synthesize a ToString containing the access token.
public sealed class WhatsAppSendSettings
{
    public bool Enabled { get; init; }
    public string? PhoneNumberId { get; init; }
    public string? ApiVersion { get; init; }
    public string? AccessToken { get; init; }

    public bool IsConfigured => Enabled
        && PhoneNumberId is { Length: >= 1 and <= 128 } && PhoneNumberId.All(char.IsAsciiDigit)
        && ApiVersion is not null && Regex.IsMatch(ApiVersion, @"\Av[0-9]{1,3}\.[0-9]{1,2}\z")
        && !string.IsNullOrWhiteSpace(AccessToken) && !AccessToken.Any(char.IsWhiteSpace);
}
