using Comunibot.Application.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests;

public class ConversationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task InvalidMessagesNeverReachStorage(string? message)
    {
        var service = new ConversationService(new UnreachableStore());
        await Assert.ThrowsAsync<ArgumentException>(() => service.SendAsync(message, null, default));
    }

    [Fact]
    public async Task OversizedMessagesNeverReachStorage()
    {
        var service = new ConversationService(new UnreachableStore());
        await Assert.ThrowsAsync<ArgumentException>(() => service.SendAsync(new string('a', 4001), null, default));
    }

    [PostgresFact]
    public async Task ExchangesSurviveNewConnectionsAndFailedWritesRollBack()
    {
        var connectionString = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        var id = Guid.NewGuid();
        var testActor = new TestOperator("test-" + id.ToString("N"));
        var missingId = Guid.NewGuid();
        await using var source = NpgsqlDataSource.Create(connectionString);
        var store = new PostgresConversationStore(source, testActor);
        var migrator = new DatabaseMigrator(source);
        await migrator.MigrateAsync();
        await migrator.MigrateAsync(); // Migration is repeatable.
        Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
        try
        {
            await new PostgresOperatorDirectory(source, new TestOperator(IsAdministrator: true))
                .SetAsync(testActor.Subject, testActor.Issuer, true, default);
            Assert.True(await store.AppendExchangeAsync(id, true, "basura", "respuesta", default));
            await using var secondSource = NpgsqlDataSource.Create(connectionString);
            var reopened = new PostgresConversationStore(secondSource, testActor);
            Assert.True(await reopened.AppendExchangeAsync(id, false, "reciclaje", "segunda respuesta", default));
            var history = await reopened.GetAsync(id, default);
            Assert.NotNull(history);
            Assert.Equal(new[] { "citizen", "assistant", "citizen", "assistant" }, history.Messages.Select(m => m.Role));
            Assert.Equal("reciclaje", history.Messages[2].Content);
            await Assert.ThrowsAsync<PostgresException>(() => reopened.AppendExchangeAsync(id, false, "mensaje", "", default));
            Assert.Equal(4, (await reopened.GetAsync(id, default))!.Messages.Count);
            Assert.False(await reopened.AppendExchangeAsync(missingId, false, "mensaje", "respuesta", default));
            Assert.Null(await reopened.GetAsync(missingId, default));

            // If the audit insert fails, the entire exchange must roll back.
            var invalidActor = new PostgresConversationStore(source, new TestOperator(new string('a', 257), IsAdministrator: true));
            await Assert.ThrowsAsync<PostgresException>(() => invalidActor.AppendExchangeAsync(id, false, "private-message", "private-answer", default));
            Assert.Equal(4, (await reopened.GetAsync(id, default))!.Messages.Count);

            await using var audit = source.CreateCommand("SELECT action, actor_subject, actor_issuer FROM audit_events WHERE conversation_id = $1 ORDER BY id");
            audit.Parameters.AddWithValue(id);
            await using var auditReader = await audit.ExecuteReaderAsync();
            var actions = new List<string>();
            while (await auditReader.ReadAsync())
            {
                actions.Add(auditReader.GetString(0));
                Assert.Equal(testActor.Subject, auditReader.GetString(1));
                Assert.Equal("test-suite", auditReader.GetString(2));
            }
            Assert.Equal(new[] { "conversation.created", "conversation.appended", "conversation.read", "conversation.read", "conversation.read" }, actions);
        }
        finally
        {
            await using var connection = await source.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var deleteAudit = new NpgsqlCommand("DELETE FROM audit_events WHERE conversation_id = ANY($1)", connection, transaction);
            deleteAudit.Parameters.AddWithValue(new[] { id, missingId });
            await deleteAudit.ExecuteNonQueryAsync();
            await using var deleteMessages = new NpgsqlCommand("DELETE FROM messages WHERE conversation_id = $1", connection, transaction);
            deleteMessages.Parameters.AddWithValue(id);
            await deleteMessages.ExecuteNonQueryAsync();
            await using var deleteConversation = new NpgsqlCommand("DELETE FROM conversations WHERE id = $1", connection, transaction);
            deleteConversation.Parameters.AddWithValue(id);
            await deleteConversation.ExecuteNonQueryAsync();
            await using var deleteOperatorEvents = new NpgsqlCommand("DELETE FROM operator_events WHERE subject = $1 AND issuer = $2", connection, transaction);
            deleteOperatorEvents.Parameters.AddWithValue(testActor.Subject);
            deleteOperatorEvents.Parameters.AddWithValue(testActor.Issuer);
            await deleteOperatorEvents.ExecuteNonQueryAsync();
            await using var deleteOperator = new NpgsqlCommand("DELETE FROM operators WHERE subject = $1 AND issuer = $2", connection, transaction);
            deleteOperator.Parameters.AddWithValue(testActor.Subject);
            deleteOperator.Parameters.AddWithValue(testActor.Issuer);
            await deleteOperator.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        }
    }

    private sealed class UnreachableStore : IConversationStore
    {
        public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid? after, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<ConversationSummary>>([]);
        public Task<ConversationReply?> AppendGuidedExchangeAsync(Guid id, bool create, string message,
            Func<Comunibot.Domain.Conversations.CollectionIntake, Comunibot.Application.Knowledge.KnowledgeEntry?, CollectionTurn> advance, CancellationToken ct)
            => throw new InvalidOperationException("Storage must not be called for invalid input.");
        public Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Storage must not be called for invalid input.");
        public Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")))
            Skip = "Define COMUNIBOT_TEST_DATABASE con una base PostgreSQL de pruebas.";
    }
}
