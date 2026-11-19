using Comunibot.Application.Conversations;
using Comunibot.Application.Messaging;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.Security;

[Collection("WhatsApp database consumer")]
public class ConversationAssignmentTests
{
    [Theory]
    [InlineData(false, "alice", "issuer-a", true)]
    [InlineData(false, "bob", "issuer-a", false)]
    [InlineData(false, "alice", "issuer-b", false)]
    [InlineData(false, null, null, false)]
    [InlineData(true, null, null, true)]
    public void IdentityPairControlsAccess(bool admin, string? subject, string? issuer, bool expected)
        => Assert.Equal(expected, ConversationAccess.Allows(admin, "alice", "issuer-a", subject, issuer));

    [PostgresFact]
    public async Task AssignmentProtectsHistoryWritesAndEveryOutboxOperation()
    {
        var connectionString = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var root = NpgsqlDataSource.Create(connectionString);
        var schema = "assignment_" + Guid.NewGuid().ToString("N");
        await using (var create = root.CreateCommand($"CREATE SCHEMA {schema}")) await create.ExecuteNonQueryAsync();
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema };
            await using var source = NpgsqlDataSource.Create(settings.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            var alice = new TestOperator("alice", "issuer-a");
            var bob = new TestOperator("alice", "issuer-b");
            var admin = new TestOperator("admin", "issuer-a", true);
            var directory = new PostgresOperatorDirectory(source, admin);
            await directory.SetAsync(alice.Subject, alice.Issuer, true, default);
            await directory.SetAsync(bob.Subject, bob.Issuer, true, default);
            var aliceStore = new PostgresConversationStore(source, alice);
            var bobStore = new PostgresConversationStore(source, bob);
            var localId = Guid.NewGuid();
            Assert.True(await aliceStore.AppendExchangeAsync(localId, true, "basura", "respuesta", default));
            Assert.NotNull(await aliceStore.GetAsync(localId, default));
            Assert.Null(await bobStore.GetAsync(localId, default));
            Assert.False(await bobStore.AppendExchangeAsync(localId, false, "no autorizado", "respuesta", default));
            Assert.Equal(2, (await aliceStore.GetAsync(localId, default))!.Messages.Count);
            Assert.NotNull(await new PostgresConversationStore(source, admin).GetAsync(localId, default));

            await new PostgresWhatsAppInbox(source).StoreAsync([new("phone", "provider-id", "sender", DateTime.UtcNow, "text", "basura")], default);
            Assert.True(await new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source)).ExecuteAsync(default));
            Guid inboxId, conversationId;
            await using (var command = source.CreateCommand("SELECT id, conversation_id FROM whatsapp_inbox"))
            await using (var reader = await command.ExecuteReaderAsync())
            {
                Assert.True(await reader.ReadAsync());
                inboxId = reader.GetGuid(0);
                conversationId = reader.GetGuid(1);
            }
            var aliceOutbox = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(source, alice));
            var bobOutbox = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(source, bob));
            var adminOutbox = new ReviewWhatsAppOutbox(new PostgresWhatsAppOutbox(source, admin));
            Assert.Null(await aliceStore.GetAsync(conversationId, default));
            Assert.Equal(OutboxResultKind.NotFound, (await aliceOutbox.PrepareAsync(inboxId, default)).Kind);
            var outboxId = (await adminOutbox.PrepareAsync(inboxId, default)).Entry!.Id;
            var assignments = new PostgresConversationAssignments(source, admin);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new PostgresConversationAssignments(source, alice).SetAsync(conversationId, alice.Subject, alice.Issuer, default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new AssignConversation(assignments, alice).ExecuteAsync(conversationId, alice.Subject, alice.Issuer, default));
            Assert.True(await assignments.SetAsync(conversationId, alice.Subject, alice.Issuer, default));
            Assert.NotNull(await aliceStore.GetAsync(conversationId, default));
            Assert.True(await aliceStore.AppendExchangeAsync(conversationId, false, "mensaje", "respuesta", default));
            Assert.Equal(OutboxResultKind.Success, (await aliceOutbox.PrepareAsync(inboxId, default)).Kind);
            Assert.NotNull(await aliceOutbox.GetAsync(outboxId, default));
            Assert.Equal(OutboxResultKind.Success, (await aliceOutbox.ReviewAsync(outboxId, true, default)).Kind);
            await directory.SetAsync(alice.Subject, alice.Issuer, false, default);
            Assert.Null(await aliceOutbox.GetAsync(outboxId, default));
            Assert.Equal(OutboxResultKind.NotFound, (await aliceOutbox.PrepareAsync(inboxId, default)).Kind);
            Assert.Equal(OutboxResultKind.NotFound, (await aliceOutbox.ReviewAsync(outboxId, true, default)).Kind);
            Assert.Equal(OutboxResultKind.NotFound, (await aliceOutbox.ReviewAsync(outboxId, false, default)).Kind);
            await directory.SetAsync(alice.Subject, alice.Issuer, true, default);
            Assert.Null(await bobOutbox.GetAsync(outboxId, default));
            Assert.Equal(OutboxResultKind.NotFound, (await bobOutbox.PrepareAsync(inboxId, default)).Kind);
            Assert.Equal(OutboxResultKind.NotFound, (await bobOutbox.ReviewAsync(outboxId, true, default)).Kind);
            Assert.Equal(OutboxResultKind.NotFound, (await bobOutbox.ReviewAsync(outboxId, false, default)).Kind);

            var invalidActor = new TestOperator(new string('x', 257), "issuer-a", true);
            await Assert.ThrowsAsync<PostgresException>(() => new PostgresConversationAssignments(source, invalidActor)
                .SetAsync(conversationId, bob.Subject, bob.Issuer, default));
            Assert.NotNull(await aliceStore.GetAsync(conversationId, default));
            Assert.Null(await bobStore.GetAsync(conversationId, default));
            Assert.True(await assignments.SetAsync(conversationId, bob.Subject, bob.Issuer, default));
            Assert.Null(await aliceStore.GetAsync(conversationId, default));
            Assert.False(await aliceStore.AppendExchangeAsync(conversationId, false, "no autorizado", "respuesta", default));
            Assert.Null(await aliceOutbox.GetAsync(outboxId, default));
            Assert.Equal(OutboxResultKind.NotFound, (await aliceOutbox.ReviewAsync(outboxId, false, default)).Kind);
            Assert.NotNull(await bobOutbox.GetAsync(outboxId, default));
            Assert.True(await assignments.SetAsync(conversationId, null, null, default));
            Assert.Null(await bobOutbox.GetAsync(outboxId, default));
            Assert.NotNull(await adminOutbox.GetAsync(outboxId, default));
            await using var events = source.CreateCommand("SELECT count(*) FROM conversation_assignment_events WHERE actor_subject = 'admin' AND actor_issuer = 'issuer-a'");
            Assert.Equal(3L, await events.ExecuteScalarAsync());
        }
        finally
        {
            await using var cleanup = root.CreateCommand($"DROP SCHEMA {schema} CASCADE");
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
