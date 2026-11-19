using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Comunibot.Application.Messaging;
using Comunibot.Domain.Messaging;
using Comunibot.WhatsApp.Sending;

namespace Comunibot.Tests.WhatsApp;

public class WhatsAppSenderTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1429, true)]
    [InlineData(1430, false)]
    [InlineData(1440, false)]
    [InlineData(-1, false)]
    public void ReplyWindowHasSafetyMarginAndRejectsFutureTimestamps(int minutesAgo, bool expected)
    {
        var now = DateTime.UtcNow;
        Assert.Equal(expected, WhatsAppDispatch.IsEligible(now.AddMinutes(-minutesAgo), now));
    }

    [Theory]
    [InlineData(200, "{\"messages\":[{\"id\":\"wamid.test\"}]}", WhatsAppSendOutcome.Accepted)]
    [InlineData(200, "{}", WhatsAppSendOutcome.Unknown)]
    [InlineData(200, "not-json", WhatsAppSendOutcome.Unknown)]
    [InlineData(200, "[]", WhatsAppSendOutcome.Unknown)]
    [InlineData(400, "{}", WhatsAppSendOutcome.Rejected)]
    [InlineData(401, "{}", WhatsAppSendOutcome.Rejected)]
    [InlineData(429, "{}", WhatsAppSendOutcome.Rejected)]
    [InlineData(408, "{}", WhatsAppSendOutcome.Unknown)]
    [InlineData(500, "{}", WhatsAppSendOutcome.Unknown)]
    [InlineData(302, "{}", WhatsAppSendOutcome.Unknown)]
    public async Task ProviderResponseIsNotConfusedWithDelivery(int status, string body, WhatsAppSendOutcome expected)
    {
        var calls = 0;
        using var client = new HttpClient(new Handler(async request =>
        {
            calls++;
            Assert.Equal("https://graph.facebook.com/v99.0/12345/messages", request.RequestUri!.ToString());
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(new AuthenticationHeaderValue("Bearer", "synthetic-token"), request.Headers.Authorization);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("15555550123", payload.RootElement.GetProperty("to").GetString());
            Assert.Equal("whatsapp", payload.RootElement.GetProperty("messaging_product").GetString());
            Assert.Equal("text", payload.RootElement.GetProperty("type").GetString());
            Assert.Equal("fixed test acknowledgement", payload.RootElement.GetProperty("text").GetProperty("body").GetString());
            return new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }));
        var result = await new MetaWhatsAppSender(client, Settings()).SendAsync(Message(), default);
        Assert.Equal(expected, result.Outcome);
        Assert.Equal(expected == WhatsAppSendOutcome.Accepted ? "wamid.test" : null, result.ProviderMessageId);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task TimeoutIsUnknownAndNeverRetried()
    {
        var calls = 0;
        using var client = new HttpClient(new Handler(_ => { calls++; throw new TaskCanceledException(); }));
        Assert.Equal(WhatsAppSendOutcome.Unknown, (await new MetaWhatsAppSender(client, Settings()).SendAsync(Message(), default)).Outcome);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DisabledOrMismatchedConfigurationNeverCallsProvider()
    {
        using var client = new HttpClient(new Handler(_ => throw new InvalidOperationException("Must not call provider")));
        var disabled = new MetaWhatsAppSender(client, new WhatsAppSendSettings());
        Assert.Null(disabled.PhoneNumberId);
        Assert.Equal(WhatsAppSendOutcome.Rejected, (await disabled.SendAsync(Message(), default)).Outcome);
        var enabled = new MetaWhatsAppSender(client, Settings());
        Assert.Equal(WhatsAppSendOutcome.Rejected, (await enabled.SendAsync(Message() with { PhoneNumberId = "other" }, default)).Outcome);
    }

    [Theory]
    [InlineData("../other")]
    [InlineData("v99.0/redirect")]
    [InlineData("https://example.com")]
    public void InvalidVersionCannotChangeDestination(string version)
        => Assert.False(new WhatsAppSendSettings { Enabled = true, PhoneNumberId = "12345", ApiVersion = version, AccessToken = "synthetic-token" }.IsConfigured);

    private static WhatsAppSendSettings Settings() => new() { Enabled = true, PhoneNumberId = "12345", ApiVersion = "v99.0", AccessToken = "synthetic-token" };
    private static OutboundWhatsAppMessage Message() => new("12345", "15555550123", "fixed test acknowledgement", DateTime.UtcNow.AddMinutes(5));
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => handle(request);
    }
}
