using System.Text;
using Comunibot.Application.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.RateLimiting;

namespace Comunibot.Api.Security;

public static class OperatorSecurity
{
    public const string ConversationsPolicy = "Conversations.Access";
    public const string AssignmentPolicy = "Conversations.Assign";

    public static IServiceCollection AddOperatorSecurity(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.AddFixedWindowLimiter("local-login", limiter =>
            {
                limiter.PermitLimit = 10;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
        });
        services.AddScoped<ICurrentOperator, HttpCurrentOperator>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            var accounts = AccountAuthentication.Read(configuration, environment);
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.RequireHttpsMetadata = true;
            var authority = configuration["Authentication:Authority"];
            var audience = configuration["Authentication:Audience"];
            var localKey = accounts?.SigningKey;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
                RoleClaimType = "role",
                ValidAudience = audience,
            };

            if (!string.IsNullOrEmpty(localKey))
            {
                if (Encoding.UTF8.GetByteCount(localKey) < 32)
                    throw new InvalidOperationException("La clave de pruebas requiere Development y al menos 32 bytes.");
                options.TokenValidationParameters.ValidIssuer = accounts!.Issuer;
                options.TokenValidationParameters.ValidAudience = accounts!.Audience;
                options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
                options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(localKey));
            }
            else if (Uri.TryCreate(authority, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(audience))
            {
                options.Authority = authority;
                options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.EcdsaSha256];
            }
            // Without identity configuration, no token can pass signature/issuer validation.
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    foreach (var claim in new[] { "sub", "iss" })
                    {
                        var values = context.Principal!.FindAll(claim).Select(c => c.Value).ToArray();
                        if (values.Length != 1 || string.IsNullOrWhiteSpace(values[0]) || values[0].Length > 256)
                            context.Fail("Identidad del operador invÃƒÂ¡lida.");
                    }
                    if (accounts?.Hosted == true && !context.Principal!.HasClaim("local_account", "true"))
                        context.Fail("Se requiere una cuenta persistente.");
                    if (context.Principal!.HasClaim("local_account", "true"))
                    {
                        var subject = context.Principal.FindFirst("sub")?.Value;
                        if (accounts is null || subject is null || !await context.HttpContext.RequestServices
                            .GetRequiredService<ILocalAccounts>().IsEnabledAsync(subject, context.HttpContext.RequestAborted))
                            context.Fail("Cuenta local no disponible.");
                    }
                }
            };
        });
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            options.AddPolicy(ConversationsPolicy, policy => policy
                .RequireAuthenticatedUser().RequireRole("Operator", "Administrator"));
            options.AddPolicy(AssignmentPolicy, policy => policy.RequireAuthenticatedUser().RequireRole("Administrator"));
        });
        return services;
    }
}
