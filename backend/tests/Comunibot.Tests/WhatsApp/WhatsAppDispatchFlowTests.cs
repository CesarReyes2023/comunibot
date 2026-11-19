using Comunibot.Application.Messaging;

namespace Comunibot.Tests.WhatsApp;

public class WhatsAppDispatchFlowTests
{
    [Fact]
    public async Task DisabledSenderDoesNotReserveAnything()
    {
        var store = new Store();
        var sender = new Sender { PhoneNumberId = null };
        Assert.Equal(DispatchResultKind.Disabled, (await new DispatchWhatsAppOutbox(store, sender).ExecuteAsync(Guid.NewGuid(), default)).Kind);
        Assert.False(store.Claimed);
        Assert.False(sender.Called);
    }

    [Fact]
    public async Task CallerDisconnectAfterReservationStillPersistsTheResult()
    {
        using var caller = new CancellationTokenSource();
        var store = new Store { AfterClaim = caller.Cancel };
        var sender = new Sender();
        var result = await new DispatchWhatsAppOutbox(store, sender).ExecuteAsync(Guid.NewGuid(), caller.Token);
        Assert.True(caller.IsCancellationRequested);
        Assert.True(sender.Called);
        Assert.Equal(WhatsAppSendOutcome.Accepted, store.Completed!.Outcome);
        Assert.Equal(DispatchResultKind.Completed, result.Kind);
    }

    [Fact]
    public async Task UnexpectedTransportFailureIsRecordedAsUnknown()
    {
        var store = new Store();
        await new DispatchWhatsAppOutbox(store, new Sender { Throw = true }).ExecuteAsync(Guid.NewGuid(), default);
        Assert.Equal(WhatsAppSendOutcome.Unknown, store.Completed!.Outcome);
    }

    private sealed class Store : IWhatsAppDispatchStore
    {
        public bool Claimed;
        public Action? AfterClaim { get; init; }
        public WhatsAppSendResult? Completed;
        public Task<DispatchClaim> ClaimAsync(Guid id, string phone, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Claimed = true;
            AfterClaim?.Invoke();
            return Task.FromResult(new DispatchClaim(DispatchClaimKind.Claimed, Guid.NewGuid(),
                new(phone, "15555550123", "test", DateTime.UtcNow.AddMinutes(5))));
        }
        public Task<DispatchReceipt> CompleteAsync(Guid id, Guid attempt, WhatsAppSendResult result, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Completed = result;
            return Task.FromResult(new DispatchReceipt(id, "recorded", result.ProviderMessageId));
        }
    }

    private sealed class Sender : IWhatsAppSender
    {
        public string? PhoneNumberId { get; init; } = "12345";
        public bool Called;
        public bool Throw { get; init; }
        public Task<WhatsAppSendResult> SendAsync(OutboundWhatsAppMessage message, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Called = true;
            if (Throw) throw new InvalidOperationException("synthetic transport failure");
            return Task.FromResult(new WhatsAppSendResult(WhatsAppSendOutcome.Accepted, "wamid.test"));
        }
    }
}
