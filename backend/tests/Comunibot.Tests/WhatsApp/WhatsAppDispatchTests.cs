using Comunibot.Application.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public class WhatsAppDispatchTests
{
    private static long nextRecipient = 1000000000;
    [PostgresFact]
    public async Task ConcurrentRequestsSendOnceAndPersistAcceptanceAcrossConnections()
    {
        await WithDatabase(async source =>
        {
            var id = await Prepare(source);
            var review = Reviews(source);
            var sender = new Sender();
            var dispatcher = new DispatchWhatsAppOutbox(Store(source), sender);
            Assert.Equal(DispatchResultKind.Conflict, (await dispatcher.ExecuteAsync(id, default)).Kind);
            await review.ReviewAsync(id, true, default);
            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => dispatcher.ExecuteAsync(id, default)));
            Assert.All(results, result => Assert.Equal(DispatchResultKind.Completed, result.Kind));
            Assert.Equal(1, sender.Calls);
            Assert.Equal("accepted", (await review.GetAsync(id, default))!.State);
            Assert.Equal(OutboxResultKind.Conflict, (await review.ReviewAsync(id, false, default)).Kind);
            await using var reopened = Reopen(source);
            var duplicate = await new DispatchWhatsAppOutbox(Store(reopened), sender).ExecuteAsync(id, default);
            Assert.Equal("accepted", duplicate.Receipt!.State);
            Assert.Equal("wamid.synthetic", duplicate.Receipt.ProviderMessageId);
            Assert.Equal(1, sender.Calls);
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_dispatch_attempts"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'dispatching'"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'accepted'"));
            // Acceptance is not delivery; no fictitious assistant message is added.
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM messages WHERE role = 'assistant'"));
        });
    }

    [PostgresFact]
    public async Task EligibilityAuthorizationAndCancellationPreventSending()
    {
        await WithDatabase(async source =>
        {
            var old = await Prepare(source, DateTime.UtcNow.AddHours(-25));
            var review = Reviews(source);
            await review.ReviewAsync(old, true, default);
            Assert.Equal(DispatchClaimKind.Ineligible, (await Store(source).ClaimAsync(old, "12345", default)).Kind);
            var id = await Prepare(source);
            await review.ReviewAsync(id, true, default);
            Assert.Equal(DispatchClaimKind.NotFound, (await new PostgresWhatsAppDispatchStore(source, new TestOperator()).ClaimAsync(id, "12345", default)).Kind);
            Assert.Equal(DispatchClaimKind.Ineligible, (await Store(source).ClaimAsync(id, "99999", default)).Kind);
            await review.ReviewAsync(id, false, default);
            Assert.Equal(DispatchClaimKind.Conflict, (await Store(source).ClaimAsync(id, "12345", default)).Kind);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_dispatch_attempts"));
        });
    }

    [PostgresFact]
    public async Task UnknownOutcomeAndInterruptedClaimAreNeverAutomaticallyResent()
    {
        await WithDatabase(async source =>
        {
            var id = await Prepare(source);
            await Reviews(source).ReviewAsync(id, true, default);
            var sender = new Sender { Result = new(WhatsAppSendOutcome.Unknown) };
            var dispatcher = new DispatchWhatsAppOutbox(Store(source), sender);
            Assert.Equal("unknown", (await dispatcher.ExecuteAsync(id, default)).Receipt!.State);
            Assert.Equal("unknown", (await dispatcher.ExecuteAsync(id, default)).Receipt!.State);
            Assert.Equal(1, sender.Calls);
            var interrupted = await Prepare(source);
            await Reviews(source).ReviewAsync(interrupted, true, default);
            Assert.Equal(DispatchClaimKind.Claimed, (await Store(source).ClaimAsync(interrupted, "12345", default)).Kind);
            await using var reopened = Reopen(source);
            Assert.Equal("dispatching", (await new DispatchWhatsAppOutbox(Store(reopened), sender).ExecuteAsync(interrupted, default)).Receipt!.State);
            Assert.Equal(1, sender.Calls);
        });
    }

    [PostgresFact]
    public async Task AuditFailuresRollbackClaimAndCompletionWithoutResending()
    {
        await WithDatabase(async source =>
        {
            var id = await Prepare(source);
            await Reviews(source).ReviewAsync(id, true, default);
            var badActor = new PostgresWhatsAppDispatchStore(source, new TestOperator(new string('x', 257), IsAdministrator: true));
            await Assert.ThrowsAsync<PostgresException>(() => badActor.ClaimAsync(id, "12345", default));
            Assert.Equal("approved", (await Reviews(source).GetAsync(id, default))!.State);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_dispatch_attempts"));
            await Scalar(source, """
                CREATE FUNCTION reject_dispatch_audit() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN IF NEW.action = 'accepted' THEN RAISE EXCEPTION 'synthetic failure'; END IF; RETURN NEW; END $$;
                CREATE TRIGGER reject_dispatch_audit BEFORE INSERT ON whatsapp_outbox_events FOR EACH ROW EXECUTE FUNCTION reject_dispatch_audit();
                """);
            var sender = new Sender();
            var dispatcher = new DispatchWhatsAppOutbox(Store(source), sender);
            await Assert.ThrowsAsync<PostgresException>(() => dispatcher.ExecuteAsync(id, default));
            Assert.Equal("dispatching", (await dispatcher.ExecuteAsync(id, default)).Receipt!.State);
            Assert.Equal(1, sender.Calls);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_dispatch_attempts WHERE completed_at IS NOT NULL"));
            await Scalar(source, "DROP TRIGGER reject_dispatch_audit ON whatsapp_outbox_events");
            var attempt = (Guid)(await Scalar(source, "SELECT attempt_id FROM whatsapp_dispatch_attempts"))!;
            var store = Store(source);
            Assert.Equal("accepted", (await store.CompleteAsync(id, attempt, new(WhatsAppSendOutcome.Accepted, "wamid.recovered"), default)).State);
            Assert.Equal("accepted", (await store.CompleteAsync(id, attempt, new(WhatsAppSendOutcome.Unknown), default)).State);
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'accepted'"));
        });
    }

    [PostgresFact]
    public async Task CancellationAndClaimHaveOneAtomicWinner()
    {
        await WithDatabase(async source =>
        {
            var id = await Prepare(source);
            await Reviews(source).ReviewAsync(id, true, default);
            var claim = Store(source).ClaimAsync(id, "12345", default);
            var cancel = Reviews(source).ReviewAsync(id, false, default);
            await Task.WhenAll(claim, cancel);
            if (claim.Result.Kind == DispatchClaimKind.Claimed)
            {
                Assert.Equal(OutboxResultKind.Conflict, cancel.Result.Kind);
                Assert.Equal("dispatching", (await Reviews(source).GetAsync(id, default))!.State);
            }
            else
            {
                Assert.Equal(DispatchClaimKind.Conflict, claim.Result.Kind);
                Assert.Equal("cancelled", cancel.Result.Entry!.State);
            }
        });
    }

    private static PostgresWhatsAppDispatchStore Store(NpgsqlDataSource source) => new(source, new TestOperator(IsAdministrator: true));
    private static NpgsqlDataSource Reopen(NpgsqlDataSource source) => NpgsqlDataSource.Create(
        new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!)
        { SearchPath = new NpgsqlConnectionStringBuilder(source.ConnectionString).SearchPath }.ConnectionString);
    private static ReviewWhatsAppOutbox Reviews(NpgsqlDataSource source) => new(new PostgresWhatsAppOutbox(source, new TestOperator(IsAdministrator: true)));

    private static async Task<Guid> Prepare(NpgsqlDataSource source, DateTime? timestamp = null)
    {
        var providerId = Guid.NewGuid().ToString();
        // Separate synthetic recipients prevent newer messages extending an old test's window.
        var recipient = "15555" + Interlocked.Increment(ref nextRecipient);
        await new PostgresWhatsAppInbox(source).StoreAsync([new("12345", providerId, recipient, timestamp ?? DateTime.UtcNow, "text", "basura")], default);
        Assert.True(await new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source)).ExecuteAsync(default));
        await using var query = source.CreateCommand("SELECT id FROM whatsapp_inbox WHERE provider_message_id = $1");
        query.Parameters.AddWithValue(providerId);
        var inboxId = (Guid)(await query.ExecuteScalarAsync())!;
        return (await Reviews(source).PrepareAsync(inboxId, default)).Entry!.Id;
    }

    private static async Task<object?> Scalar(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteScalarAsync();
    }

    private static async Task WithDatabase(Func<NpgsqlDataSource, Task> test)
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "dispatch_" + Guid.NewGuid().ToString("N");
        await Scalar(admin, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            await test(source);
        }
        finally { await Scalar(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private sealed class Sender : IWhatsAppSender
    {
        public int Calls;
        public string? PhoneNumberId => "12345";
        public WhatsAppSendResult Result { get; init; } = new(WhatsAppSendOutcome.Accepted, "wamid.synthetic");
        public async Task<WhatsAppSendResult> SendAsync(OutboundWhatsAppMessage message, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(30, ct);
            return Result;
        }
    }
}
