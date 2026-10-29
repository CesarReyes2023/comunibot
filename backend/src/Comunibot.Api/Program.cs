using Comunibot.Api.Configuration;
using Comunibot.Api.Conversations;
using Comunibot.Api.Health;
using Comunibot.Api.Security;
using Comunibot.Api.WhatsApp;
using Comunibot.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddComunibot(builder.Configuration);
builder.Services.AddOperatorSecurity(builder.Configuration, builder.Environment);

var app = builder.Build();
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync();
    return;
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthEndpoints();
app.MapWhatsAppWebhook();

// The chat remains a local operator test tool, not a public citizen endpoint.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapConversationEndpoints();
    app.MapWhatsAppOutbox();
}

app.Run();

public partial class Program { }
