using Comunibot.Application.Messaging;
using Comunibot.Domain.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

public sealed class WhatsAppDeliveryTests
{
    [Theory]
    [InlineData("read,failed,sent,delivered", "read")]
    [InlineData("failed,delivered,sent", "delivered")]
    [InlineData("sent,failed,sent", "failed")]
    [InlineData("sent,sent", "sent")]
    [InlineData("future_status", null)]
    public void DeliveryEvidenceDoesNotRegress(string events, string? expected)
        => Assert.Equal(expected, WhatsAppDelivery.Summarize(events.Split(',')));

    [PostgresFact]
    public async Task EarlyCallbacksDeduplicateReconcileAndEnforceAccess()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connection);
        var schema = "delivery_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE SCHEMA {schema}");
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString;
            await using var source = NpgsqlDataSource.Create(isolated);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            var actor = new TestOperator(IsAdministrator: true);
            var store = new PostgresWhatsAppDeliveryStore(source, actor);
            var happened = DateTimeOffset.FromUnixTimeSeconds(1700000000).UtcDateTime;
            var delivered = new WhatsAppDeliveryEvent("12345", "wamid.outgoing", "15555550123", "delivered", happened);
            await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => store.StoreAsync([delivered], default)));
            // Invalid later event rolls back the earlier valid insert in the same batch.
            await Assert.ThrowsAsync<PostgresException>(() => store.StoreAsync([
                delivered with { ProviderMessageId = "a.rollback" },
                delivered with { ProviderMessageId = "z.invalid", Status = new string('x', 65) }
            ], default));
            await using (var count = source.CreateCommand("SELECT count(*) FROM whatsapp_delivery_events"))
                Assert.Equal(1L, await count.ExecuteScalarAsync());

            await new PostgresWhatsAppInbox(source).StoreAsync([
                new("12345", "wamid.incoming", "15555550123", DateTime.UtcNow, "text", "basura")
            ], default);
            Assert.True(await new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source)).ExecuteAsync(default));
            await using var inboxQuery = source.CreateCommand("SELECT id FROM whatsapp_inbox");
            var inboxId = (Guid)(await inboxQuery.ExecuteScalarAsync())!;
            var review = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(source, actor));
            var id = (await review.PrepareAsync(inboxId, default)).Entry!.Id;
            await review.ReviewAsync(id, true, default);
            var dispatch = new PostgresWhatsAppDispatchStore(source, actor);
            var claim = await dispatch.ClaimAsync(id, "12345", default);
            Assert.Null((await store.GetAsync(id, default))!.DeliveryState);
            await dispatch.CompleteAsync(id, claim.AttemptId, new(WhatsAppSendOutcome.Accepted, "wamid.outgoing"), default);

            await using var reopened = NpgsqlDataSource.Create(isolated);
            var recovered = new PostgresWhatsAppDeliveryStore(reopened, actor);
            var receipt = (await recovered.GetAsync(id, default))!;
            Assert.Equal("accepted", receipt.DispatchState);
            Assert.Equal("delivered", receipt.DeliveryState);
            Assert.Single(receipt.Events);
            await store.StoreAsync([
                delivered with { Status = "sent", OccurredAtUtc = happened.AddSeconds(-1) },
                delivered with { Status = "failed" },
                delivered with { PhoneNumberId = "other", Status = "read" },
                delivered with { RecipientId = "other", Status = "read" },
                delivered with { ProviderMessageId = "other", Status = "read" }
            ], default);
            receipt = (await recovered.GetAsync(id, default))!;
            Assert.Equal("delivered", receipt.DeliveryState);
            Assert.Equal(3, receipt.Events.Count);
            await store.StoreAsync([delivered with { Status = "read" }], default);
            Assert.Equal("read", (await recovered.GetAsync(id, default))!.DeliveryState);
            Assert.Null(await new PostgresWhatsAppDeliveryStore(source, new TestOperator()).GetAsync(id, default));
            var directory = new PostgresOperatorDirectory(source, actor);
            await directory.SetAsync("alice", "issuer-a", true, default);
            await directory.SetAsync("alice", "issuer-b", true, default);
            var conversationId = (await review.GetAsync(id, default))!.ConversationId;
            await new PostgresConversationAssignments(source, actor).SetAsync(conversationId, "alice", "issuer-a", default);
            var alice = new PostgresWhatsAppDeliveryStore(source, new TestOperator("alice", "issuer-a"));
            Assert.Equal("read", (await alice.GetAsync(id, default))!.DeliveryState);
            Assert.Null(await new PostgresWhatsAppDeliveryStore(source, new TestOperator("alice", "issuer-b")).GetAsync(id, default));
            await directory.SetAsync("alice", "issuer-a", false, default);
            Assert.Null(await alice.GetAsync(id, default));
            Assert.Null(await recovered.GetAsync(Guid.NewGuid(), default));
            Assert.Equal("accepted", (await review.GetAsync(id, default))!.State);
        }
        finally { await Execute(admin, $"DROP SCHEMA {schema} CASCADE"); }
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
