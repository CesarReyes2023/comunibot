using Comunibot.Api.Configuration;
using Comunibot.Api.Conversations;
using Comunibot.Api.Cases;
using Comunibot.Api.Health;
using Comunibot.Api.Knowledge;
using Comunibot.Api.Security;
using Comunibot.Api.WhatsApp;
using Comunibot.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
// Preserve HTTP binding errors instead of reporting malformed input as server failures.
builder.Services.Configure<ExceptionHandlerOptions>(options =>
    options.StatusCodeSelector = exception => exception is BadHttpRequestException request
        ? request.StatusCode
        : StatusCodes.Status500InternalServerError);
builder.Services.AddComunibot(builder.Configuration);
builder.Services.AddOperatorSecurity(builder.Configuration, builder.Environment);

var app = builder.Build();
_ = AccountAuthentication.Read(app.Configuration, app.Environment);
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync();
    return;
}

app.UseExceptionHandler();
if (args.Contains("--create-local-admin"))
{
    await app.CreateLocalAdministratorAsync();
    return;
}
app.UsePrivateResponseCaching();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapHealthEndpoints();
app.MapWhatsAppWebhook();

// The panel requires authenticated operator accounts in hosted environments.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Authentication:Accounts:Enabled"))
{
    app.MapConversationEndpoints();
    app.MapWhatsAppOutbox();
    app.MapOperatorDirectory();
    app.MapLocalLogin();
    app.MapHumanHandoffs();
    app.MapCuratedKnowledge();
    app.MapLocalDraftReviews();
    app.MapCommunityCases();
}

app.Run();

public partial class Program { }
