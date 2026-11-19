using System.Text;

namespace Comunibot.Api.Security;

public sealed record AccountAuthentication(string SigningKey, string Issuer, string Audience, bool Hosted)
{
    public static AccountAuthentication? Read(IConfiguration configuration, IHostEnvironment environment)
    {
        var enabled = configuration.GetValue<bool>("Authentication:Accounts:Enabled");
        var developmentKey = configuration["Authentication:DevelopmentSigningKey"];
        if (!environment.IsDevelopment() && !string.IsNullOrEmpty(developmentKey))
            throw new InvalidOperationException("DevelopmentSigningKey no se permite fuera de Development.");
        if (enabled)
        {
            var key = configuration["Authentication:Accounts:SigningKey"];
            var issuer = configuration["Authentication:Accounts:Issuer"];
            var audience = configuration["Authentication:Accounts:Audience"];
            if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 64 ||
                !Uri.TryCreate(issuer, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                string.IsNullOrWhiteSpace(audience) || !string.IsNullOrEmpty(developmentKey) ||
                !string.IsNullOrEmpty(configuration["Authentication:Authority"]))
                throw new InvalidOperationException("Configure Accounts with an independent key of at least 64 bytes, an HTTPS issuer and an audience; do not mix authentication modes.");
            return new(key, issuer!, audience, true);
        }
        if (string.IsNullOrEmpty(developmentKey)) return null;
        if (Encoding.UTF8.GetByteCount(developmentKey) < 32)
            throw new InvalidOperationException("The test key requires at least 32 bytes.");
        return new(developmentKey, "comunibot-local", "comunibot-api", false);
    }
}