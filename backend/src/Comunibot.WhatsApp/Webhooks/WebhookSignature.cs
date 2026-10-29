using System.Security.Cryptography;
using System.Text;

namespace Comunibot.WhatsApp.Webhooks;

public static class WebhookSignature
{
    public static bool IsValid(ReadOnlySpan<byte> body, string? header, string appSecret)
    {
        if (string.IsNullOrWhiteSpace(appSecret) || header is null
            || !header.StartsWith("sha256=", StringComparison.Ordinal) || header.Length != 71)
            return false;
        byte[] supplied;
        try { supplied = Convert.FromHexString(header[7..]); }
        catch (FormatException) { return false; }
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), body);
        return CryptographicOperations.FixedTimeEquals(expected, supplied);
    }

    public static bool TokenMatches(string supplied, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
