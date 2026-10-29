using Comunibot.Application.Messaging;
using Comunibot.Infrastructure.Persistence;
using Npgsql;

namespace Comunibot.Tests.WhatsApp;

public sealed class WhatsAppInboxTests
{
    [PostgresFact]
    public async Task ConcurrentRetriesDeduplicateAndFailedBatchRollsBack()
    {
        await using var source = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!);
        await new DatabaseMigrator(source).MigrateAsync();
        await new DatabaseMigrator(source).MigrateAsync();
        var phone = "test-" + Guid.NewGuid().ToString("N");
        var store = new PostgresWhatsAppInbox(source);
        var message = new InboundWhatsAppMessage(phone, "wamid.test", "synthetic-sender", DateTime.UtcNow, "text", "Mensaje de prueba");
        try
        {
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.StoreAsync([message], default)));
            await using var reopened = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("COMUNIBOT_TEST_DATABASE")!);
            await new PostgresWhatsAppInbox(reopened).StoreAsync([message with { Text = "No sobrescribir" }], default);
            await using (var query = reopened.CreateCommand("SELECT body, state FROM whatsapp_inbox WHERE phone_number_id = $1"))
            {
                query.Parameters.AddWithValue(phone);
                await using var reader = await query.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.Equal(message.Text, reader.GetString(0));
                Assert.Equal("pending", reader.GetString(1));
                Assert.False(await reader.ReadAsync());
            }

            // First insert is valid; the later invalid row must roll back the entire batch.
            await Assert.ThrowsAsync<PostgresException>(() => store.StoreAsync([
                message with { ProviderMessageId = "a.valid" },
                message with { ProviderMessageId = "z.invalid", Text = null }
            ], default));
            await using (var count = source.CreateCommand("SELECT count(*) FROM whatsapp_inbox WHERE phone_number_id = $1"))
            {
                count.Parameters.AddWithValue(phone);
                Assert.Equal(1L, await count.ExecuteScalarAsync());
            }
            await store.StoreAsync([message with { ProviderMessageId = "wamid.image", MessageType = "image", Text = null }], default);
            await using var unsupported = source.CreateCommand("SELECT state FROM whatsapp_inbox WHERE phone_number_id = $1 AND provider_message_id = 'wamid.image'");
            unsupported.Parameters.AddWithValue(phone);
            Assert.Equal("unsupported", await unsupported.ExecuteScalarAsync());
        }
        finally
        {
            await using var cleanup = source.CreateCommand("DELETE FROM whatsapp_inbox WHERE phone_number_id = $1");
            cleanup.Parameters.AddWithValue(phone);
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
