using Comunibot.Application.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public sealed class WhatsAppProcessingTests
{
    [Theory]
    [InlineData(" \t", null, "empty_text")]
    [InlineData("  basura en Queens  ", "basura en Queens", null)]
    public async Task AppliesMessageRules(string text, string? content, string? rejection)
    {
        var store = new CapturingStore(text);
        Assert.True(await new ProcessWhatsAppInbox(store).ExecuteAsync(default));
        Assert.Equal(new WhatsAppMessageDecision(content, rejection), store.Decision);
    }

    [Fact]
    public async Task RejectsOversizedTextWithoutTruncating()
    {
        var store = new CapturingStore(new string('a', 4001));
        await new ProcessWhatsAppInbox(store).ExecuteAsync(default);
        Assert.Equal(new WhatsAppMessageDecision(null, "text_too_long"), store.Decision);
    }

    [PostgresFact]
    public async Task ProcessingIsAtomicDeduplicatedAndSeparatesSendersAndBusinessNumbers()
    {
        var connectionString = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var admin = NpgsqlDataSource.Create(connectionString);
        // Each test owns a schema, so the consumer cannot process another test's pending messages.
        var schema = "processing_" + Guid.NewGuid().ToString("N");
        await using (var create = admin.CreateCommand($"CREATE SCHEMA {schema}"))
            await create.ExecuteNonQueryAsync();
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = schema };
            await using var source = NpgsqlDataSource.Create(settings.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            await new DatabaseMigrator(source).MigrateAsync();
            Assert.True(await new PostgresReadiness(source).IsReadyAsync(default));
            var inbox = new PostgresWhatsAppInbox(source);
            var store = new PostgresWhatsAppProcessingStore(source);
            var processor = new ProcessWhatsAppInbox(store);
            var message = new InboundWhatsAppMessage("phone-a", "one", "sender-a", DateTime.UtcNow, "text", " basura ");
            await inbox.StoreAsync([message], default);

            // A failure at the final audit write must roll back conversation, mapping and message too.
            await using (var failAudit = source.CreateCommand("ALTER TABLE whatsapp_processing_events ADD CONSTRAINT test_failure CHECK (outcome <> 'processed')"))
                await failAudit.ExecuteNonQueryAsync();
            var failure = await Assert.ThrowsAsync<PostgresException>(() => processor.ExecuteAsync(default));
            Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
            Assert.Equal("test_failure", failure.ConstraintName);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM conversations"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM messages"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_conversations"));
            Assert.Equal("pending", await Scalar(source, "SELECT state FROM whatsapp_inbox"));
            await using (var restore = source.CreateCommand("ALTER TABLE whatsapp_processing_events DROP CONSTRAINT test_failure"))
                await restore.ExecuteNonQueryAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ProcessNextAsync(
                _ => throw new OperationCanceledException(), default));
            Assert.Equal("pending", await Scalar(source, "SELECT state FROM whatsapp_inbox"));

            await inbox.StoreAsync([
                message with { ProviderMessageId = "two", Text = "reciclaje" },
                message with { ProviderMessageId = "other-sender", SenderId = "sender-b" },
                message with { PhoneNumberId = "phone-b" },
                message with { ProviderMessageId = "blank", Text = "   " },
                message with { ProviderMessageId = "long", Text = new string('a', 4001) },
                message with { ProviderMessageId = "image", MessageType = "image", Text = null }
            ], default);
            await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                while (await processor.ExecuteAsync(default)) { }
            }));
            Assert.False(await processor.ExecuteAsync(default));
            await inbox.StoreAsync([message with { Text = "duplicate" }], default);
            await using var reopened = NpgsqlDataSource.Create(settings.ConnectionString);
            Assert.False(await new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(reopened)).ExecuteAsync(default));

            Assert.Equal(3L, await Scalar(source, "SELECT count(*) FROM conversations"));
            Assert.Equal(4L, await Scalar(source, "SELECT count(*) FROM messages WHERE role = 'citizen'"));
            Assert.Equal(4L, await Scalar(source, "SELECT count(*) FROM whatsapp_inbox WHERE state = 'processed'"));
            Assert.Equal(2L, await Scalar(source, "SELECT count(*) FROM whatsapp_inbox WHERE state = 'rejected'"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM whatsapp_inbox WHERE state = 'unsupported'"));
            Assert.Equal(6L, await Scalar(source, "SELECT count(*) FROM whatsapp_processing_events"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM audit_events"));
            Assert.Equal(2L, await Scalar(source, """
                SELECT count(*) FROM messages m JOIN whatsapp_conversations c ON c.conversation_id = m.conversation_id
                WHERE c.phone_number_id = 'phone-a' AND c.sender_id = 'sender-a'
                """));
            Assert.Equal("basura", await Scalar(source, "SELECT content FROM messages ORDER BY sequence LIMIT 1"));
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

    private sealed class CapturingStore(string text) : IWhatsAppProcessingStore
    {
        public WhatsAppMessageDecision? Decision { get; private set; }
        public Task<bool> ProcessNextAsync(Func<string, WhatsAppMessageDecision> prepare, CancellationToken cancellationToken)
        {
            Decision = prepare(text);
            return Task.FromResult(true);
        }
    }
}
