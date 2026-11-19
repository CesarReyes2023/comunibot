namespace Comunibot.Api.Configuration;

public static class PrivateResponseCaching
{
    public static IApplicationBuilder UsePrivateResponseCaching(this IApplicationBuilder app)
        => app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path == "/chat")
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
            await next(context);
        });
}