using Comunibot.Application.Conversations;
using Comunibot.Application.Messaging;
using Comunibot.Api.WhatsApp;
using Comunibot.Application.Health;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Api.Configuration;

public static class ServiceRegistration
{
    public static IServiceCollection AddComunibot(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ChatService>();
        services.Configure<WhatsAppWebhookOptions>(configuration.GetSection("WhatsApp"));
        services.AddScoped<IWhatsAppInbox, PostgresWhatsAppInbox>();
        services.AddScoped<IWhatsAppProcessingStore, PostgresWhatsAppProcessingStore>();
        services.AddScoped<ProcessWhatsAppInbox>();
        services.AddScoped<IWhatsAppOutbox, PostgresWhatsAppOutbox>();
        services.AddScoped<ReviewWhatsAppOutbox>();
        if (configuration.GetValue<bool>("WhatsApp:ProcessingEnabled"))
            services.AddHostedService<WhatsAppInboxWorker>();
        services.AddScoped<ConversationService>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(configuration.GetConnectionString("Comunibot")
            ?? throw new InvalidOperationException("Configura ConnectionStrings__Comunibot antes de usar la base de datos.")));
        services.AddScoped<PostgresConversationStore>();
        services.AddScoped<DatabaseMigrator>();
        services.AddScoped<IConversationStore>(sp => sp.GetRequiredService<PostgresConversationStore>());
        services.AddScoped<IDatabaseReadiness, PostgresReadiness>();
        return services;
    }
}
