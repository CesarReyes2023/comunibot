using Comunibot.Application.Health;

namespace Comunibot.Api.Health;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        endpoints.MapGet("/api/health/ready", async (IServiceProvider services, CancellationToken ct) =>
        {
            // Missing configuration is not readiness; keep liveness independent of PostgreSQL.
            var configuration = services.GetRequiredService<IConfiguration>();
            if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Comunibot")))
                return Results.Json(new { status = "unavailable" }, statusCode: 503);
            var readiness = services.GetRequiredService<IDatabaseReadiness>();
            return await readiness.IsReadyAsync(ct)
                ? Results.Ok(new { status = "ready" })
                : Results.Json(new { status = "unavailable" }, statusCode: 503);
        }).AllowAnonymous();
        return endpoints;
    }
}
