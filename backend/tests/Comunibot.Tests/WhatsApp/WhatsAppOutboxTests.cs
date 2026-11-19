using Comunibot.Application.Messaging;
using Comunibot.Domain.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public class WhatsAppOutboxTests
{
    [Theory]
    [InlineData("pending_review", true, "approved")]
    [InlineData("approved", true, "approved")]
    [InlineData("cancelled", true, null)]
    [InlineData("pending_review", false, "cancelled")]
    [InlineData("approved", false, "cancelled")]
    [InlineData("cancelled", false, "cancelled")]
    [InlineData("sent", true, null)]
    public void ReviewRespectsStateAndIdempotency(string current, bool approve, string? expected)
        => Assert.Equal(expected, OutboxReview.Decide(current, approve));

    [PostgresFact]
    public async Task DraftsAndReviewsAreAtomicAuditedAndIdempotent()
    {
        var connectionString = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connectionString);
        var schema = "outbox_" + Guid.NewGuid().ToString("N");
        await using (var create = admin.CreateCommand($"CREATE SCHEMA {schema}")) await create.ExecuteNonQueryAsync();
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema };
            await using var source = NpgsqlDataSource.Create(settings.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            var inbox = new PostgresWhatsAppInbox(source);
            await inbox.StoreAsync([new("phone", "message", "sender", DateTime.UtcNow, "text", "basura")], default);
            var inboxId = (Guid)(await Scalar(source, "SELECT id FROM whatsapp_inbox"))!;
            var store = new PostgresWhatsAppOutbox(source, new TestOperator(IsAdministrator: true));
            var service = new ReviewWhatsAppOutbox(store);
            Assert.Equal(OutboxResultKind.NotFound, (await service.PrepareAsync(Guid.NewGuid(), default)).Kind);
            Assert.Equal(OutboxResultKind.Conflict, (await service.PrepareAsync(inboxId, default)).Kind);
            Assert.True(await new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source)).ExecuteAsync(default));

            var invalidActor = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(source, new TestOperator(new string('x', 257), IsAdministrator: true)));
            await Assert.ThrowsAsync<PostgresException>(() => invalidActor.PrepareAsync(inboxId, default));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox"));

            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.PrepareAsync(inboxId, default)));
            var id = results[0].Entry!.Id;
            Assert.All(results, result =>
            {
                Assert.Equal(id, result.Entry!.Id);
                Assert.Equal("pending_review", result.Entry.State);
                Assert.Equal(ReviewWhatsAppOutbox.Acknowledgement, result.Entry.Body);
            });
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'prepared'"));
            await Assert.ThrowsAsync<PostgresException>(() => invalidActor.ReviewAsync(id, true, default));
            Assert.Equal("pending_review", (await service.GetAsync(id, default))!.State);
            await Assert.ThrowsAsync<PostgresException>(() => invalidActor.GetAsync(id, default));

            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.ReviewAsync(id, true, default)));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'approved'"));
            Assert.Equal("approved", (await service.GetAsync(id, default))!.State);

            // A concurrent approval cannot resurrect a cancelled entry, regardless of lock order.
            await Task.WhenAll(service.ReviewAsync(id, false, default), service.ReviewAsync(id, true, default));
            Assert.Equal(OutboxResultKind.Conflict, (await service.ReviewAsync(id, true, default)).Kind);
            Assert.Equal(OutboxResultKind.Success, (await service.ReviewAsync(id, false, default)).Kind);
            await using var reopened = NpgsqlDataSource.Create(settings.ConnectionString);
            var reopenedService = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(reopened, new TestOperator(IsAdministrator: true)));
            Assert.Equal("cancelled", (await reopenedService.PrepareAsync(inboxId, default)).Entry!.State);
            Assert.Equal("cancelled", (await reopenedService.GetAsync(id, default))!.State);
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE action = 'cancelled'"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM messages WHERE role = 'assistant'"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox_events WHERE actor_subject <> 'test-operator' OR actor_issuer <> 'test-suite'"));
        }
        finally
        {
            await using var cleanup = admin.CreateCommand($"DROP SCHEMA {schema} CASCADE");
            await cleanup.ExecuteNonQueryAsync();
        }
    }

    private static async Task<object?> Scalar(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteScalarAsync();
    }
}
