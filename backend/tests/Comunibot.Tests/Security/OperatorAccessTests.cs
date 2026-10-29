using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Comunibot.Application.Conversations;
using Comunibot.Application.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Comunibot.Tests.Security;

// HTTP + real JWT validation and authorization, with a stub persistence boundary.
public sealed class OperatorAccessTests : IClassFixture<OperatorApiFactory>
{
    private readonly OperatorApiFactory factory;
    public OperatorAccessTests(OperatorApiFactory factory) => this.factory = factory;

    [Theory]
    [InlineData("/chat", true)]
    [InlineData("/api/conversations/84ac6859-b461-45eb-9c1a-4ec99d14cd91", false)]
    [InlineData("/api/whatsapp/outbox/", true)]
    [InlineData("/api/whatsapp/outbox/84ac6859-b461-45eb-9c1a-4ec99d14cd91", false)]
    [InlineData("/api/whatsapp/outbox/84ac6859-b461-45eb-9c1a-4ec99d14cd91/approve", true)]
    [InlineData("/api/whatsapp/outbox/84ac6859-b461-45eb-9c1a-4ec99d14cd91/cancel", true)]
    public async Task AnonymousCannotAccessConversations(string route, bool post)
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var response = post ? await client.PostAsJsonAsync(route, new { message = "basura" }) : await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Citizen", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.OK)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task RolesControlReadAndWrite(string role, HttpStatusCode expected)
    {
        using var client = Client(Token(role));
        using var write = await client.PostAsJsonAsync("/chat", new { message = "basura" });
        using var read = await client.GetAsync("/api/conversations/84ac6859-b461-45eb-9c1a-4ec99d14cd91");
        Assert.Equal(expected, write.StatusCode);
        Assert.Equal(expected, read.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("signature")]
    [InlineData("subject")]
    public async Task InvalidCredentialsAreRejected(string flaw)
    {
        using var client = Client(Token("Operator", flaw));
        using var response = await client.PostAsJsonAsync("/chat", new { message = "basura" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LivenessRemainsAnonymous()
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
    }

    private HttpClient Client(string token)
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task SwaggerDocumentRemainsAvailableAfterFrameworkMigration()
    {
        using var client = Client(Token("Operator"));
        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("paths").TryGetProperty("/chat", out _));
        Assert.True(document.RootElement.GetProperty("paths").TryGetProperty("/api/webhooks/whatsapp", out _));
    }

    [Theory]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Citizen", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.OK)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task OutboxRequiresOperatorRole(string role, HttpStatusCode expected)
    {
        using var client = Client(Token(role));
        var id = Guid.NewGuid();
        using var prepare = await client.PostAsJsonAsync("/api/whatsapp/outbox/", new { inboxId = id });
        using var read = await client.GetAsync($"/api/whatsapp/outbox/{id}");
        using var approve = await client.PostAsync($"/api/whatsapp/outbox/{id}/approve", null);
        using var cancel = await client.PostAsync($"/api/whatsapp/outbox/{id}/cancel", null);
        Assert.Equal(expected, prepare.StatusCode);
        Assert.Equal(expected, read.StatusCode);
        Assert.Equal(expected, approve.StatusCode);
        Assert.Equal(expected, cancel.StatusCode);
    }

    [Fact]
    public async Task OutboxRejectsEmptyIdentifiers()
    {
        using var client = Client(Token("Operator"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/whatsapp/outbox/", new { inboxId = Guid.Empty })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/whatsapp/outbox/{Guid.Empty}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/whatsapp/outbox/{Guid.Empty}/approve", null)).StatusCode);
    }

    private static string Token(string role, string? flaw = null)
    {
        var claims = new List<Claim> { new("role", role) };
        if (flaw != "subject") claims.Add(new("sub", "operator-123"));
        var key = flaw == "signature" ? new string('x', 64) : OperatorApiFactory.SigningKey;
        var token = new JwtSecurityToken(
            issuer: flaw == "issuer" ? "untrusted" : "comunibot-local",
            audience: flaw == "audience" ? "another-api" : "comunibot-api",
            claims: claims,
            notBefore: DateTime.UtcNow.AddHours(-1),
            expires: flaw == "expired" ? DateTime.UtcNow.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class OperatorApiFactory : WebApplicationFactory<Program>
{
    // Synthetic test-only key, never accepted by a running deployment unless explicitly configured.
    internal const string SigningKey = "test-only-comunibot-key-never-use-outside-the-test-suite-2026";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:DevelopmentSigningKey"] = SigningKey
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IConversationStore>();
            services.AddSingleton<IConversationStore, StubConversationStore>();
            services.RemoveAll<IWhatsAppOutbox>();
            services.AddSingleton<IWhatsAppOutbox, StubOutbox>();
        });
    }

    private sealed class StubConversationStore : IConversationStore
    {
        public Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken)
            => Task.FromResult(true);
        public Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult<ConversationHistory?>(new ConversationHistory(id, []));
    }

    private sealed class StubOutbox : IWhatsAppOutbox
    {
        private static OutboxEntry Entry(Guid id) => new(id, id, id, ReviewWhatsAppOutbox.Acknowledgement, "pending_review");
        public Task<OutboxResult> PrepareAsync(Guid inboxId, string body, CancellationToken ct)
            => Task.FromResult(new OutboxResult(OutboxResultKind.Success, Entry(inboxId)));
        public Task<OutboxEntry?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<OutboxEntry?>(Entry(id));
        public Task<OutboxResult> ReviewAsync(Guid id, Func<string, string?> decide, CancellationToken ct)
            => Task.FromResult(new OutboxResult(OutboxResultKind.Success, Entry(id) with { State = decide("pending_review")! }));
    }
}
