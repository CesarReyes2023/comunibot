using System.Security.Cryptography;
using System.Text;

namespace Comunibot.Application.Conversations;

public static class CitizenConsentNotice
{
    public const string Version = "local-test-en-2026-11-19";
    public const string Text = "LOCAL CONSENT TEST — Comunibot. " +
        "This environment retains your WhatsApp identifier and received messages in the technical inbox. " +
        "With your acceptance, subsequent messages will be processed for community guidance, report intake and review by authorized operators. " +
        "Do not share sensitive information or third-party data. No requests are sent to institutions. " +
        "Automatic deletion is not yet available; revocation stops future intake but does not delete history or the technical inbox. " +
        "Enter ACCEPT DATA to accept this test, DECLINE DATA to stop, or PRIVACY to view this notice again. " +
        "You can later enter REVOKE DATA. Acceptance does not authorize sending. " +
        "Use synthetic data only: the responsible organization, contact, retention and final notice must be validated before a citizen pilot.";
    public static string Hash => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text)));
}
