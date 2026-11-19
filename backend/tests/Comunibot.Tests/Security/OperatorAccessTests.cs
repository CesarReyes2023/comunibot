using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Comunibot.Application.Conversations;
using Comunibot.Application.Messaging;
using Comunibot.Application.Security;
using Comunibot.Application.Knowledge;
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
    [InlineData("{", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("{\"inboxId\":\"invalid-private-value\"}", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("null", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("private-value", "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task InvalidOutboxPayloadPreservesHttpErrorWithoutLeakingInput(string body, string mediaType, HttpStatusCode expected)
    {
        using var client = Client(Token("Operator"));
        using var content = new StringContent(body, Encoding.UTF8, mediaType);
        using var response = await client.PostAsync("/api/whatsapp/outbox/", content);
        Assert.Equal(expected, response.StatusCode);
        var error = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-value", error);
        Assert.DoesNotContain("StackTrace", error);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.OK)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task ListingRequiresConversationRole(string? role,HttpStatusCode expected)
    {
        using var client=role is null ? factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")}) : Client(Token(role));
        Assert.Equal(expected,(await client.GetAsync("/api/conversations?limit=20")).StatusCode);
    }
    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("limit=invalid")]
    [InlineData("limit=99999999999999999999")]
    [InlineData("after=00000000-0000-0000-0000-000000000000")]
    [InlineData("after=invalid")]
    public async Task ListingRejectsInvalidPagination(string query)
    {
        using var client=Client(Token("Operator"));
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/conversations?"+query)).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.BadRequest)]
    [InlineData("Administrator", HttpStatusCode.BadRequest)]
    public async Task DraftReviewRequiresOperatorAndExplicitLocalTestConfirmation(string? role, HttpStatusCode expected)
    {
        using var client = role is null ? factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }) : Client(Token(role));
        using var response = await client.PostAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/draft-review",
            new { messageSequence = 1, contentHash = new string('A', 64), version = 0, decision = "approved" });
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task OnlyAdministratorCanCurateKnowledge(string? role, HttpStatusCode expected)
    {
        using var client = role is null ? factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }) : Client(Token(role));
        using var list = await client.GetAsync("/api/knowledge");
        using var review = await client.PatchAsJsonAsync($"/api/knowledge/{Guid.NewGuid()}", new { state = "approved", version = 1, confirmedReview = true });
        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, review.StatusCode);
    }

    [Fact]
    public async Task KnowledgeApprovalRequiresExplicitReviewAndValidVersion()
    {
        using var client = Client(Token("Administrator"));
        using var missingConfirmation = await client.PatchAsJsonAsync($"/api/knowledge/{Guid.NewGuid()}", new { state = "approved", version = 1 });
        using var missingVersion = await client.PatchAsJsonAsync($"/api/knowledge/{Guid.NewGuid()}", new { state = "approved", confirmedReview = true });
        Assert.Equal(HttpStatusCode.BadRequest, missingConfirmation.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingVersion.StatusCode);
    }

    [Theory]
    [InlineData("/chat", true)]
    [InlineData("/api/handoffs", false)]
    [InlineData("/api/conversations/84ac6859-b461-45eb-9c1a-4ec99d14cd91/handoff", true)]
    [InlineData("/api/conversations/84ac6859-b461-45eb-9c1a-4ec99d14cd91/handoff", false)]
    [InlineData("/api/conversations/84ac6859-b461-45eb-9c1a-4ec99d14cd91", false)]
    [InlineData("/api/whatsapp/outbox/", true)]
    [InlineData("/api/whatsapp/outbox/84ac6859-b461-45eb-9c1a-4ec99d14cd91", false)]
    [InlineData("/api/whatsapp/outbox/84ac6859-b461-45eb-9c1a-4ec99d14cd91/delivery", false)]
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

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Administrator", HttpStatusCode.NoContent)]
    public async Task OnlyAdministratorsCanAssign(string? role, HttpStatusCode expected)
    {
        using var client = role is null ? factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }) : Client(Token(role));
        using var response = await client.PutAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/assignment", new { subject = "alice", issuer = "issuer-a" });
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("", "issuer-a")]
    [InlineData("alice", null)]
    [InlineData(null, "issuer-a")]
    public async Task InvalidAssignmentIdentityIsRejected(string? subject, string? issuer)
    {
        using var client = Client(Token("Administrator"));
        using var response = await client.PutAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/assignment", new { subject, issuer });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
        using var delivery = await client.GetAsync($"/api/whatsapp/outbox/{id}/delivery");
        using var approve = await client.PostAsync($"/api/whatsapp/outbox/{id}/approve", null);
        using var cancel = await client.PostAsync($"/api/whatsapp/outbox/{id}/cancel", null);
        Assert.Equal(expected, prepare.StatusCode);
        Assert.Equal(expected, read.StatusCode);
        Assert.Equal(expected, delivery.StatusCode);
        Assert.Equal(expected, approve.StatusCode);
        Assert.Equal(expected, cancel.StatusCode);
    }

    [Fact]
    public async Task OutboxRejectsEmptyIdentifiers()
    {
        using var client = Client(Token("Operator"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/whatsapp/outbox/", new { inboxId = Guid.Empty })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/whatsapp/outbox/{Guid.Empty}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/whatsapp/outbox/{Guid.Empty}/delivery")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/whatsapp/outbox/{Guid.Empty}/approve", null)).StatusCode);
    }

    [Theory]
    [InlineData("Citizen", HttpStatusCode.Forbidden)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.OK)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task HandoffsRequireOperatorRole(string role, HttpStatusCode expected)
    {
        using var client = Client(Token(role));
        var route = $"/api/conversations/{Guid.NewGuid()}/handoff";
        using var create = await client.PostAsJsonAsync(route, new { reason = "missing_evidence" });
        using var read = await client.GetAsync(route);
        using var list = await client.GetAsync("/api/handoffs?limit=10");
        using var change = await client.PatchAsJsonAsync(route, new { state = "in_progress", version = 1 });
        Assert.Equal(expected, create.StatusCode);
        Assert.Equal(expected, read.StatusCode);
        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, change.StatusCode);
    }

    [Fact]
    public async Task InvalidHandoffContractsAreRejected()
    {
        using var client = Client(Token("Administrator"));
        var route = $"/api/conversations/{Guid.NewGuid()}/handoff";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(route, new { reason = "free text" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(route, new { state = "closed", version = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(route, new { state = "unknown", version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/handoffs?limit=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/conversations/{Guid.Empty}/handoff")).StatusCode);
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

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Administrator", HttpStatusCode.OK)]
    public async Task DirectoryRequiresAdministrator(string? role, HttpStatusCode expected)
    {
        using var client = role is null ? factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }) : Client(Token(role));
        using var write = await client.PutAsJsonAsync("/api/operators/registration", new { subject = "alice", issuer = "issuer-a", enabled = true });
        using var read = await client.PostAsJsonAsync("/api/operators/lookup", new { subject = "alice", issuer = "issuer-a" });
        Assert.Equal(expected, write.StatusCode);
        Assert.Equal(expected, read.StatusCode);
    }

    [Theory]
    [InlineData(null, "issuer-a", true)]
    [InlineData("alice", "", true)]
    [InlineData("alice", "issuer-a", null)]
    public async Task DirectoryRejectsInvalidInput(string? subject, string? issuer, bool? enabled)
    {
        using var client = Client(Token("Administrator"));
        using var response = await client.PutAsJsonAsync("/api/operators/registration", new { subject, issuer, enabled });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AssignmentOfDisabledOperatorReturnsConflict()
    {
        using var client = Client(Token("Administrator"));
        using var response = await client.PutAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/assignment", new { subject = "disabled", issuer = "issuer-a" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    [InlineData("Curator", HttpStatusCode.Forbidden)]
    [InlineData("Administrator", HttpStatusCode.ServiceUnavailable)]
    public async Task DispatchRequiresAdministratorAndExplicitConfiguration(string? role, HttpStatusCode expected)
    {
        using var client = role is null ? factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }) : Client(Token(role));
        using var response = await client.PostAsync($"/api/whatsapp/outbox/{Guid.NewGuid()}/dispatch", null);
        Assert.Equal(expected, response.StatusCode);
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
            ["Authentication:DevelopmentSigningKey"] = SigningKey,
            ["WhatsApp:SendingEnabled"] = "false"
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IConversationStore>();
            services.AddSingleton<IConversationStore, StubConversationStore>();
            services.RemoveAll<IConversationAssignments>();
            services.AddSingleton<IConversationAssignments, StubAssignments>();
            services.RemoveAll<IWhatsAppOutbox>();
            services.AddSingleton<IWhatsAppOutbox, StubOutbox>();
            services.RemoveAll<IOperatorDirectory>();
            services.AddSingleton<IOperatorDirectory, StubDirectory>();
            services.RemoveAll<IWhatsAppDispatchStore>();
            services.AddSingleton<IWhatsAppDispatchStore, StubDispatchStore>();
            services.RemoveAll<IWhatsAppDeliveryStore>();
            services.AddSingleton<IWhatsAppDeliveryStore, StubDeliveryStore>();
            services.RemoveAll<IHumanHandoffs>();
            services.AddSingleton<IHumanHandoffs, StubHandoffs>();
            services.RemoveAll<ICuratedKnowledge>();
            services.AddSingleton<ICuratedKnowledge, StubKnowledge>();
            services.RemoveAll<ILocalDraftReviews>();
            services.AddSingleton<ILocalDraftReviews, StubDraftReviews>();
        });
    }

    private sealed class StubDraftReviews : ILocalDraftReviews
    {
        public Task<LocalDraftReview?> GetAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException("Invalid input must not reach persistence.");
        public Task<DraftReviewResult> DecideAsync(Guid id, long sequence, string hash, long version, string decision, CancellationToken ct)
            => throw new InvalidOperationException("Invalid input must not reach persistence.");
    }

    private sealed class StubKnowledge : ICuratedKnowledge
    {
        public Task<KnowledgeEntry> CreateAsync(KnowledgeDraft document, CancellationToken ct) => Task.FromResult(new KnowledgeEntry(Guid.NewGuid(), document, "draft", 1));
        public Task<KnowledgeEntry?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<KnowledgeEntry?>(null);
        public Task<IReadOnlyList<KnowledgeEntry>> ListAsync(Guid? after, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<KnowledgeEntry>>([]);
        public Task<KnowledgeResult> ReviewAsync(Guid id, string state, long version, CancellationToken ct) => Task.FromResult(new KnowledgeResult(KnowledgeResultKind.Success));
    }

    private sealed class StubHandoffs : IHumanHandoffs
    {
        private static HandoffEntry Entry(Guid id) => new(id, "missing_evidence", "pending", 1, DateTime.UtcNow);
        public Task<HandoffResult> RequestAsync(Guid id, string reason, CancellationToken ct) => Task.FromResult(new HandoffResult(HandoffResultKind.Success, Entry(id)));
        public Task<HandoffEntry?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<HandoffEntry?>(Entry(id));
        public Task<HandoffResult> TransitionAsync(Guid id, string state, long version, CancellationToken ct)
            => Task.FromResult(new HandoffResult(HandoffResultKind.Success, Entry(id) with { State = state, Version = version + 1 }));
        public Task<IReadOnlyList<HandoffEntry>> ListOpenAsync(Guid? after, int limit, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<HandoffEntry>>([]);
    }

    private sealed class StubDeliveryStore : IWhatsAppDeliveryStore
    {
        public Task StoreAsync(IReadOnlyList<WhatsAppDeliveryEvent> events, CancellationToken ct) => throw new NotSupportedException();
        public Task<WhatsAppDeliveryReceipt?> GetAsync(Guid id, CancellationToken ct)
            => Task.FromResult<WhatsAppDeliveryReceipt?>(new(id, "accepted", "delivered", []));
    }

    private sealed class StubDispatchStore : IWhatsAppDispatchStore
    {
        public Task<DispatchClaim> ClaimAsync(Guid id, string phone, CancellationToken ct)
            => throw new InvalidOperationException("Disabled dispatch must not access persistence.");
        public Task<DispatchReceipt> CompleteAsync(Guid id, Guid attempt, WhatsAppSendResult result, CancellationToken ct)
            => throw new InvalidOperationException("Disabled dispatch must not access persistence.");
    }

    private sealed class StubConversationStore : IConversationStore
    {
        public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid? after, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<ConversationSummary>>([]);
        public Task<ConversationReply?> AppendGuidedExchangeAsync(Guid id, bool create, string message,
            Func<Comunibot.Domain.Conversations.CollectionIntake, Comunibot.Application.Knowledge.KnowledgeEntry?, CollectionTurn> advance, CancellationToken ct)
            => Task.FromResult<ConversationReply?>(new(id, advance(new(), null).Response));
        public Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken)
            => Task.FromResult(true);
        public Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult<ConversationHistory?>(new ConversationHistory(id, []));
    }

    private sealed class StubAssignments : IConversationAssignments
    {
        public Task<bool> SetAsync(Guid id, string? subject, string? issuer, CancellationToken ct)
            => subject == "disabled" ? throw new OperatorNotEnabledException() : Task.FromResult(true);
    }

    private sealed class StubDirectory : IOperatorDirectory
    {
        public Task<RegisteredOperator> SetAsync(string subject, string issuer, bool enabled, CancellationToken ct)
            => Task.FromResult(new RegisteredOperator(subject, issuer, enabled));
        public Task<RegisteredOperator?> FindAsync(string subject, string issuer, CancellationToken ct)
            => Task.FromResult<RegisteredOperator?>(new(subject, issuer, true));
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
