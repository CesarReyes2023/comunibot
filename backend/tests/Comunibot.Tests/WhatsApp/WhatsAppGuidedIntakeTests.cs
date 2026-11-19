using Comunibot.Application.Knowledge;
using Comunibot.Application.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public sealed class WhatsAppGuidedIntakeTests
{
    [PostgresFact]
    public async Task GuidedInboxProducesCitedRepliesDeduplicatesAndRollsBackTheWholeTurn()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var database = NpgsqlDataSource.Create(connection);
        var schema = "guided_" + Guid.NewGuid().ToString("N");
        await Execute(database, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema }.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            var knowledge = new PostgresCuratedKnowledge(source, new TestOperator(IsAdministrator: true));
            var evidence = await knowledge.CreateAsync(new KnowledgeDraft("basura", "Synthetic source", "https://example.org/source",
                "Synthetic guidance", "Synthetic recipient", "https://example.org/contact", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)), default);
            await knowledge.ReviewAsync(evidence.Id, "approved", 1, default);
            var inbox = new PostgresWhatsAppInbox(source);
            var processor = new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source, guidedIntakeEnabled: true, requireConsent: false));
            var index = 0;
            foreach (var text in new[] { "basura", "Queens", "Astoria", "31st Ave y 35th St", "2026-01-15", "confirmar" })
            {
                var message = new InboundWhatsAppMessage("phone", "message-" + index++, "sender", DateTime.UtcNow, "text", text);
                await inbox.StoreAsync([message], default);
                Assert.True(await processor.ExecuteAsync(default));
                await inbox.StoreAsync([message], default);
                Assert.False(await processor.ExecuteAsync(default));
            }
            Assert.Equal(12L, await Scalar(source, "SELECT count(*) FROM messages"));
            Assert.Equal(6L, await Scalar(source, "SELECT count(*) FROM whatsapp_guided_replies"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM message_knowledge"));
            Assert.Contains("Synthetic guidance", (string)(await Scalar(source, "SELECT content FROM messages ORDER BY sequence DESC LIMIT 1"))!);
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox"));
            // A submission command must not create another cited draft or an approval.
            var before = await Scalar(source, "SELECT state::text FROM collection_intakes");
            await inbox.StoreAsync([new("phone", "submission", "sender", DateTime.UtcNow, "text", "autorizo")], default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(before, await Scalar(source, "SELECT state::text FROM collection_intakes"));
            Assert.Contains("No se ha registrado una autorización", (string)(await Scalar(source, "SELECT content FROM messages ORDER BY sequence DESC LIMIT 1"))!);
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM message_knowledge"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM local_draft_review_events"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox"));
            await knowledge.ReviewAsync(evidence.Id, "withdrawn", 2, default);
            await inbox.StoreAsync([new("phone", "repeat", "sender", DateTime.UtcNow, "text", "ver borrador")], default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal("missing_evidence", await Scalar(source, "SELECT reason FROM human_handoffs"));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM message_knowledge"));
            await inbox.StoreAsync([new("phone", "other", "other-sender", DateTime.UtcNow, "text", "reciclaje")], default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(2L, await Scalar(source, "SELECT count(*) FROM collection_intakes"));
            await inbox.StoreAsync([new("phone", "rollback", "sender", DateTime.UtcNow, "text", "reiniciar")], default);
            await Execute(source, "ALTER TABLE whatsapp_processing_events ADD CONSTRAINT fail_guided_audit CHECK (false) NOT VALID");
            await Assert.ThrowsAsync<PostgresException>(() => processor.ExecuteAsync(default));
            Assert.Equal(18L, await Scalar(source, "SELECT count(*) FROM messages"));
            Assert.Equal(9L, await Scalar(source, "SELECT count(*) FROM whatsapp_guided_replies"));
            Assert.Equal("pending", await Scalar(source, "SELECT state FROM whatsapp_inbox WHERE provider_message_id = 'rollback'"));
            await Execute(source, "ALTER TABLE whatsapp_processing_events DROP CONSTRAINT fail_guided_audit");
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(20L, await Scalar(source, "SELECT count(*) FROM messages"));
            await inbox.StoreAsync([new("phone", "human", "other-sender", DateTime.UtcNow, "text", "persona")], default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(1L, await Scalar(source, "SELECT count(*) FROM human_handoffs WHERE reason='citizen_request' AND state='pending'"));
            Assert.Equal(0L, await Scalar(source, "SELECT count(*) FROM whatsapp_outbox"));
            await inbox.StoreAsync([new("phone", "human", "other-sender", DateTime.UtcNow, "text", "persona")], default);
            Assert.False(await processor.ExecuteAsync(default));
            Assert.Equal(22L, await Scalar(source, "SELECT count(*) FROM messages"));
            Assert.False(await processor.ExecuteAsync(default));
        }
        finally { await Execute(database, $"DROP SCHEMA {schema} CASCADE"); }
    }
    [PostgresFact]
    public async Task CommunityAnswersUseTheSameApprovalAndCitationRulesInTheInbox()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var database = NpgsqlDataSource.Create(connection);
        var schema = "faq_inbox_" + Guid.NewGuid().ToString("N");
        await Execute(database, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) {SearchPath=schema}.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            var knowledge = new PostgresCuratedKnowledge(source,new TestOperator(IsAdministrator:true));
            var q = CommunityQuestions.All.First(q => q.Id == "faq-08-01");
            var entry = await knowledge.CreateAsync(q.Document with {ReviewBy=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30)},default);
            await knowledge.ReviewAsync(entry.Id,"approved",1,default);
            var inbox = new PostgresWhatsAppInbox(source);
            var processor = new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source,guidedIntakeEnabled:true, requireConsent:false));
            var incoming = new InboundWhatsAppMessage("phone","faq-1","sender",DateTime.UtcNow,"text","busco trabajo");
            await inbox.StoreAsync([incoming],default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Contains(q.Document.Guidance,(string)(await Scalar(source,"SELECT content FROM messages ORDER BY sequence DESC LIMIT 1"))!);
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM message_knowledge"));
            await inbox.StoreAsync([incoming],default);
            Assert.False(await processor.ExecuteAsync(default));
            await knowledge.ReviewAsync(entry.Id,"withdrawn",2,default);
            await inbox.StoreAsync([new("phone","faq-2","sender",DateTime.UtcNow,"text","busco trabajo")],default);
            Assert.True(await processor.ExecuteAsync(default));
            Assert.DoesNotContain(q.Document.Guidance,(string)(await Scalar(source,"SELECT content FROM messages ORDER BY sequence DESC LIMIT 1"))!);
            Assert.Equal("missing_evidence",await Scalar(source,"SELECT reason FROM human_handoffs"));
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM message_knowledge"));
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM whatsapp_outbox"));
        }
        finally {await Execute(database,$"DROP SCHEMA {schema} CASCADE");}
    }

    private static async Task Execute(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql); await command.ExecuteNonQueryAsync();
    }
    private static async Task<object?> Scalar(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql); return await command.ExecuteScalarAsync();
    }
}
