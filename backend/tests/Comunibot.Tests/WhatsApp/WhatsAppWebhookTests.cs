using System.Net;
using System.Security.Cryptography;
using System.Text;
using Comunibot.Api.WhatsApp;
using Comunibot.Application.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Comunibot.Tests.WhatsApp;

public sealed class WhatsAppWebhookTests
{
    private const string Route = "/api/webhooks/whatsapp";

    [Fact]
    public async Task VerificationReturnsPlainChallengeWithoutOperatorToken()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await client.GetAsync(Route + "?hub.mode=subscribe&hub.verify_token=test-verify&hub.challenge=12345");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("12345", await response.Content.ReadAsStringAsync());
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task WrongVerificationTokenIsForbidden()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await client.GetAsync(Route + "?hub.mode=subscribe&hub.verify_token=wrong&hub.challenge=12345");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task MissingConfigurationFailsClosed()
    {
        using var factory = new WebhookFactory(configured: false);
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sha256=invalid")]
    [InlineData("sha256=0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task InvalidSignatureNeverReachesStorage(string? signature)
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new StringContent(Payload()) };
        if (signature is not null) request.Headers.Add("X-Hub-Signature-256", signature);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Fact]
    public async Task SignatureUsesUnmodifiedRawBody()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new StringContent(Payload() + " ") };
        request.Headers.Add("X-Hub-Signature-256", Sign(Payload()));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Fact]
    public async Task TextAndUnsupportedMessagesAreNormalized()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, factory.Inbox.Messages.Count);
        Assert.Equal("No recogieron la basura", factory.Inbox.Messages[0].Text);
        Assert.Equal(DateTimeKind.Utc, factory.Inbox.Messages[0].SentAtUtc.Kind);
        Assert.Equal("image", factory.Inbox.Messages[1].MessageType);
        Assert.Null(factory.Inbox.Messages[1].Text);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("{\"object\":\"whatsapp_business_account\",\"entry\":{}}")]
    public async Task MalformedPayloadIsRejected(string payload)
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, payload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Fact]
    public async Task InvalidLaterMessageRejectsEntireBatch()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload().Replace("\"type\":\"image\"", "\"type\":null"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Fact]
    public async Task UnconfiguredRecipientIsForbidden()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload().Replace("test-phone", "another-phone"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    [Fact]
    public async Task StatusNotificationsDoNotCreateIncomingMessages()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, """
            {"object":"whatsapp_business_account","entry":[{"changes":[{"field":"messages",
            "value":{"messaging_product":"whatsapp","metadata":{"phone_number_id":"test-phone"},
            "statuses":[{"id":"outbound-id","status":"delivered","recipient_id":"15555550123","timestamp":"1700000000"}]}}]}]}
            """);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
        Assert.Single(factory.Delivery.Events);
    }

    [Fact]
    public async Task StatusStorageFailureIsNotAcknowledged()
    {
        using var factory = new WebhookFactory();
        factory.Delivery.Fail = true;
        using var client = factory.Client();
        using var response = await PostAsync(client, StatusPayload());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Theory]
    [InlineData("other-phone", "1700000000", HttpStatusCode.Forbidden)]
    [InlineData("test-phone", "invalid", HttpStatusCode.BadRequest)]
    [InlineData("test-phone", "99999999999999999", HttpStatusCode.BadRequest)]
    public async Task InvalidStatusDoesNotReachStorage(string phone, string timestamp, HttpStatusCode expected)
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, StatusPayload().Replace("test-phone", phone).Replace("1700000000", timestamp));
        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(factory.Delivery.Events);
    }

    [Fact]
    public async Task InvalidStatusRejectsMixedPayloadBeforeStoringMessages()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload().Replace("\"messages\":[", "\"statuses\":[{}],\"messages\":["));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
        Assert.Empty(factory.Delivery.Events);
    }

    [Fact]
    public async Task StatusWithInvalidSignatureIsRejected()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, Route) { Content = new StringContent(StatusPayload()) };
        request.Headers.Add("X-Hub-Signature-256", "sha256=invalid");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Delivery.Events);
    }

    private static string StatusPayload() => """
        {"object":"whatsapp_business_account","entry":[{"changes":[{"field":"messages",
        "value":{"messaging_product":"whatsapp","metadata":{"phone_number_id":"test-phone"},
        "statuses":[{"id":"outbound-id","status":"delivered","recipient_id":"15555550123","timestamp":"1700000000"}]}}]}]}
        """;

    [Fact]
    public async Task DatabaseFailureIsNotAcknowledged()
    {
        using var factory = new WebhookFactory();
        factory.Inbox.Fail = true;
        using var client = factory.Client();
        using var response = await PostAsync(client, Payload());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task OversizedRequestIsRejected()
    {
        using var factory = new WebhookFactory();
        using var client = factory.Client();
        using var response = await PostAsync(client, new string('x', WhatsAppWebhookEndpoints.MaxBodyBytes + 1));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Empty(factory.Inbox.Messages);
    }

    private static string Payload() => """
        {"object":"whatsapp_business_account","entry":[{"id":"test-account","changes":[{"field":"messages",
        "value":{"messaging_product":"whatsapp","metadata":{"phone_number_id":"test-phone"},"messages":[
        {"id":"wamid.text","from":"15550000001","timestamp":"1760000000","type":"text","text":{"body":"No recogieron la basura"}},
        {"id":"wamid.image","from":"15550000001","timestamp":"1760000001","type":"image","image":{"id":"media-id"}}
        ]}}]}]}
        """;

    private static string Sign(string payload) => "sha256=" + Convert.ToHexString(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes("test-app-secret"), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Route)
        { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        request.Headers.Add("X-Hub-Signature-256", Sign(payload));
        return await client.SendAsync(request);
    }

    private sealed class WebhookFactory(bool configured = true) : WebApplicationFactory<Program>
    {
        public FakeInbox Inbox { get; } = new();
        public FakeDelivery Delivery { get; } = new();
        public HttpClient Client() => CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Webhooks must function outside Development, independent of operator JWT.
            builder.UseEnvironment("Production");
            // Tests must not depend on Windows Event Log permissions.
            builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole());
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WhatsApp:VerifyToken"] = configured ? "test-verify" : "",
                ["WhatsApp:AppSecret"] = configured ? "test-app-secret" : "",
                ["WhatsApp:PhoneNumberId"] = configured ? "test-phone" : "",
                ["Authentication:DevelopmentSigningKey"] = ""
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IWhatsAppInbox>();
                services.AddSingleton<IWhatsAppInbox>(Inbox);
                services.RemoveAll<IWhatsAppDeliveryStore>();
                services.AddSingleton<IWhatsAppDeliveryStore>(Delivery);
            });
        }
    }

    private sealed class FakeDelivery : IWhatsAppDeliveryStore
    {
        public List<WhatsAppDeliveryEvent> Events { get; } = [];
        public bool Fail { get; set; }
        public Task StoreAsync(IReadOnlyList<WhatsAppDeliveryEvent> events, CancellationToken ct)
        {
            if (Fail) throw new InvalidOperationException("Simulated storage failure");
            Events.AddRange(events);
            return Task.CompletedTask;
        }
        public Task<WhatsAppDeliveryReceipt?> GetAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeInbox : IWhatsAppInbox
    {
        public List<InboundWhatsAppMessage> Messages { get; } = [];
        public bool Fail { get; set; }
        public Task StoreAsync(IReadOnlyList<InboundWhatsAppMessage> messages, CancellationToken cancellationToken)
        {
            if (Fail) throw new InvalidOperationException("Simulated storage failure");
            Messages.AddRange(messages);
            return Task.CompletedTask;
        }
    }
}
