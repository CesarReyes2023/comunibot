using Comunibot.Application.Conversations;
using Comunibot.Application.Messaging;
using Comunibot.Application.Cases;
using Comunibot.Api.WhatsApp;
using Comunibot.Application.Health;
using Comunibot.Application.Knowledge;
using Comunibot.Application.Security;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Api.Configuration;

public static class ServiceRegistration
{
    public static IServiceCollection AddComunibot(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ILocalAccounts, PostgresLocalAccounts>();
        services.Configure<WhatsAppWebhookOptions>(configuration.GetSection("WhatsApp"));
        services.AddScoped<IWhatsAppInbox, PostgresWhatsAppInbox>();
        services.AddScoped<IWhatsAppDeliveryStore, PostgresWhatsAppDeliveryStore>();
        var guidedIntake = configuration.GetValue<bool>("WhatsApp:GuidedIntakeEnabled");
        services.AddScoped<IWhatsAppProcessingStore>(sp =>
        {
            if (guidedIntake && (!sp.GetRequiredService<IHostEnvironment>().IsDevelopment()
                || configuration.GetValue<bool>("WhatsApp:SendingEnabled")))
                throw new InvalidOperationException("La captura guiada WhatsApp solo admite pruebas Development con envíos desactivados.");
            return new PostgresWhatsAppProcessingStore(sp.GetRequiredService<NpgsqlDataSource>(), guidedIntake);
        });
        services.AddScoped<ProcessWhatsAppInbox>();
        services.AddScoped<IWhatsAppOutbox, PostgresWhatsAppOutbox>();
        services.AddScoped<ReviewWhatsAppOutbox>();
        services.AddWhatsAppDispatch(configuration);
        if (configuration.GetValue<bool>("WhatsApp:ProcessingEnabled"))
            services.AddHostedService<WhatsAppInboxWorker>();
        services.AddScoped<ConversationService>();
        services.AddScoped<ICommunityCases, PostgresCommunityCases>();
        services.AddScoped<ILocalDraftReviews, PostgresLocalDraftReviews>();
        services.AddScoped<ICuratedKnowledge, PostgresCuratedKnowledge>();
        services.AddScoped<IHumanHandoffs, PostgresHumanHandoffs>();
        services.AddScoped<ManageHumanHandoffs>();
        services.AddScoped<IConversationAssignments, PostgresConversationAssignments>();
        services.AddScoped<AssignConversation>();
        services.AddScoped<IOperatorDirectory, PostgresOperatorDirectory>();
        services.AddScoped<ManageOperators>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(configuration.GetConnectionString("Comunibot")
            ?? throw new InvalidOperationException("Configura ConnectionStrings__Comunibot antes de usar la base de datos.")));
        services.AddScoped<PostgresConversationStore>();
        services.AddScoped<DatabaseMigrator>();
        services.AddScoped<IConversationStore>(sp => sp.GetRequiredService<PostgresConversationStore>());
        services.AddScoped<IDatabaseReadiness, PostgresReadiness>();
        return services;
    }
}
