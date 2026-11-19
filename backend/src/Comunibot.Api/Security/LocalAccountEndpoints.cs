using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Comunibot.Application.Security;
using Microsoft.IdentityModel.Tokens;

namespace Comunibot.Api.Security;

public static class LocalAccountEndpoints
{
    public sealed record LoginRequest(string? Username, string? Password);

    public static IEndpointRouteBuilder MapLocalLogin(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/auth/local/login", async (LoginRequest input, HttpContext http,
            IConfiguration config, IHostEnvironment environment, ILocalAccounts accounts, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var settings = AccountAuthentication.Read(config, environment);
            var key = settings?.SigningKey;
            if (string.IsNullOrEmpty(key) || Encoding.UTF8.GetByteCount(key) < 32) return Results.StatusCode(503);
            if (string.IsNullOrWhiteSpace(input.Username) || string.IsNullOrEmpty(input.Password)
                || input.Username.Length > 64 || input.Password.Length > 128) return Results.BadRequest();
            var account = await accounts.AuthenticateAsync(input.Username, input.Password, ct);
            if (account is null) return Results.Unauthorized();
            var token = new JwtSecurityToken(settings!.Issuer, settings.Audience,
                [new Claim("sub", account.Subject), new Claim("role", account.Role), new Claim("local_account", "true")],
                DateTime.UtcNow, DateTime.UtcNow.AddMinutes(30),
                new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
            return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
        }).AllowAnonymous().RequireRateLimiting("local-login");
        return endpoints;
    }

    public static async Task CreateLocalAdministratorAsync(this WebApplication app)
    {
        var settings = AccountAuthentication.Read(app.Configuration, app.Environment);
        if (settings is null) throw new InvalidOperationException("Habilita autenticacion de cuentas antes de crear un administrador.");
        var username = Environment.GetEnvironmentVariable("COMUNIBOT_LOCAL_USERNAME");
        var password = Environment.GetEnvironmentVariable("COMUNIBOT_LOCAL_PASSWORD");
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Configura las credenciales locales en el entorno del proceso.");
        if (settings.Hosted && password.Length < 16)
            throw new InvalidOperationException("La contrasena del administrador alojado requiere al menos 16 caracteres.");
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ILocalAccounts>().CreateAdministratorAsync(username, password, default);
        Environment.SetEnvironmentVariable("COMUNIBOT_LOCAL_PASSWORD", null);
    }
}
