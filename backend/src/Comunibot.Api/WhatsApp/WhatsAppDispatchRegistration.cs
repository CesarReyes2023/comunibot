using Comunibot.Application.Messaging;
using Comunibot.Infrastructure.Persistence;
using Comunibot.WhatsApp.Sending;

namespace Comunibot.Api.WhatsApp;

public static class WhatsAppDispatchRegistration
{
    public static IServiceCollection AddWhatsAppDispatch(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new WhatsAppSendSettings
        {
            Enabled = configuration.GetValue<bool>("WhatsApp:SendingEnabled"),
            PhoneNumberId = configuration["WhatsApp:PhoneNumberId"],
            ApiVersion = configuration["WhatsApp:ApiVersion"],
            AccessToken = configuration["WhatsApp:AccessToken"]
        });
        services.AddHttpClient<IWhatsAppSender, MetaWhatsAppSender>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 65536;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddScoped<IWhatsAppDispatchStore, PostgresWhatsAppDispatchStore>();
        services.AddScoped<DispatchWhatsAppOutbox>();
        return services;
    }
}
