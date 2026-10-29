using Comunibot.Application.Messaging;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresWhatsAppInbox(NpgsqlDataSource dataSource) : IWhatsAppInbox
{
    public async Task StoreAsync(IReadOnlyList<InboundWhatsAppMessage> messages, CancellationToken cancellationToken)
    {
        if (messages.Count == 0) return;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Stable lock order avoids deadlocks for overlapping concurrent deliveries.
        foreach (var message in messages.OrderBy(m => m.PhoneNumberId, StringComparer.Ordinal)
                     .ThenBy(m => m.ProviderMessageId, StringComparer.Ordinal))
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO whatsapp_inbox(id, phone_number_id, provider_message_id, sender_id, sent_at, message_type, body, state)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
                ON CONFLICT (phone_number_id, provider_message_id) DO NOTHING
                """, connection, transaction);
            command.Parameters.AddWithValue(Guid.NewGuid());
            command.Parameters.AddWithValue(message.PhoneNumberId);
            command.Parameters.AddWithValue(message.ProviderMessageId);
            command.Parameters.AddWithValue(message.SenderId);
            command.Parameters.AddWithValue(message.SentAtUtc);
            command.Parameters.AddWithValue(message.MessageType);
            command.Parameters.AddWithValue(NpgsqlDbType.Text, (object?)message.Text ?? DBNull.Value);
            command.Parameters.AddWithValue(message.MessageType == "text" ? "pending" : "unsupported");
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
