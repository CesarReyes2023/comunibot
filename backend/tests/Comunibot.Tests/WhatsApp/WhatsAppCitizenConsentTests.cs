using Comunibot.Application.Messaging;
using Comunibot.Domain.Conversations;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

[Collection("WhatsApp database consumer")]
public sealed class WhatsAppCitizenConsentTests
{
    [Theory]
    [InlineData(null, "acepto datos", null)]
    [InlineData("offered", " ACEPTO DATOS ", "accepted")]
    [InlineData("offered", "sí", null)]
    [InlineData("accepted", "revoco datos", "revoked")]
    [InlineData("accepted", "rechazo datos", "declined")]
    [InlineData("revoked", "acepto datos", null)]
    [InlineData("revoked", "privacidad", "offered")]
    public void RequiresExactDecisionAfterNotice(string? state, string message, string? expected)
        => Assert.Equal(expected, CitizenConsent.Decide(state, message));

    [PostgresFact]
    public async Task GateBindsSenderNoticeAndDecisionWithRevocationDeduplicationAndRollback()
    {
        var connection = Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!;
        await using var database = NpgsqlDataSource.Create(connection);
        var schema = "consent_" + Guid.NewGuid().ToString("N");
        await Execute(database, $"CREATE SCHEMA {schema}");
        try
        {
            await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) {SearchPath=schema}.ConnectionString);
            await new DatabaseMigrator(source).MigrateAsync();
            var inbox = new PostgresWhatsAppInbox(source);
            var processor = new ProcessWhatsAppInbox(new PostgresWhatsAppProcessingStore(source, guidedIntakeEnabled:true));
            var index = 0;
            async Task Send(string text, string sender="sender", string phone="phone")
            {
                var incoming = new InboundWhatsAppMessage(phone,"consent-"+index++,sender,DateTime.UtcNow,"text",text);
                await inbox.StoreAsync([incoming],default);
                Assert.True(await processor.ExecuteAsync(default));
                await inbox.StoreAsync([incoming],default);
                Assert.False(await processor.ExecuteAsync(default));
            }
            await Send("acepto datos"); // Cannot accept a notice not yet offered.
            Assert.Equal("offered",await Scalar(source,"SELECT state FROM citizen_consent_events ORDER BY id DESC LIMIT 1"));
            await Send("private-test-input");
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM collection_intakes"));
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM messages WHERE content='private-test-input'"));
            await Send("acepto datos");
            Assert.Equal("accepted",await Scalar(source,"SELECT state FROM citizen_consent_events ORDER BY id DESC LIMIT 1"));
            await Send("basura");
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM collection_intakes"));
            var before = await Scalar(source,"SELECT state::text FROM collection_intakes");
            await Send("revoco datos");
            await Send("Queens");
            Assert.Equal(before,await Scalar(source,"SELECT state::text FROM collection_intakes"));
            await Send("acepto datos","other-sender");
            await Send("acepto datos","sender","other-phone");
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM citizen_consent_events WHERE state='accepted'"));
            await Send("privacidad");
            await inbox.StoreAsync([new("phone","rollback-consent","sender",DateTime.UtcNow,"text","acepto datos")],default);
            await Execute(source,"ALTER TABLE whatsapp_processing_events ADD CONSTRAINT reject_consent_commit CHECK(false) NOT VALID");
            await Assert.ThrowsAsync<PostgresException>(()=>processor.ExecuteAsync(default));
            Assert.Equal(1L,await Scalar(source,"SELECT count(*) FROM citizen_consent_events WHERE state='accepted'"));
            Assert.Equal("pending",await Scalar(source,"SELECT state FROM whatsapp_inbox WHERE provider_message_id='rollback-consent'"));
            await Execute(source,"ALTER TABLE whatsapp_processing_events DROP CONSTRAINT reject_consent_commit");
            Assert.True(await processor.ExecuteAsync(default));
            Assert.Equal(2L,await Scalar(source,"SELECT count(*) FROM citizen_consent_events WHERE state='accepted'"));
            await Send("rechazo datos");
            await Send("Queens");
            Assert.Equal(before,await Scalar(source,"SELECT state::text FROM collection_intakes"));
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM whatsapp_outbox"));
            Assert.Equal(0L,await Scalar(source,"SELECT count(*) FROM local_draft_review_events"));
        }
        finally {await Execute(database,$"DROP SCHEMA {schema} CASCADE");}
    }
    private static async Task Execute(NpgsqlDataSource source,string sql) {await using var c=source.CreateCommand(sql);await c.ExecuteNonQueryAsync();}
    private static async Task<object?> Scalar(NpgsqlDataSource source,string sql) {await using var c=source.CreateCommand(sql);return await c.ExecuteScalarAsync();}
}
