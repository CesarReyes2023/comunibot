using Comunibot.Application.Messaging;
using Comunibot.Application.Security;
using Comunibot.Domain.Messaging;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresWhatsAppDeliveryStore(NpgsqlDataSource source, ICurrentOperator actor) : IWhatsAppDeliveryStore
{
    public async Task StoreAsync(IReadOnlyList<WhatsAppDeliveryEvent> events, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Stable order avoids deadlocks when concurrent webhook batches overlap.
        foreach (var item in events.OrderBy(e => e.PhoneNumberId, StringComparer.Ordinal)
                     .ThenBy(e => e.ProviderMessageId, StringComparer.Ordinal)
                     .ThenBy(e => e.RecipientId, StringComparer.Ordinal)
                     .ThenBy(e => e.Status, StringComparer.Ordinal).ThenBy(e => e.OccurredAtUtc))
        {
            await using var insert = new NpgsqlCommand("""
                INSERT INTO whatsapp_delivery_events(phone_number_id, provider_message_id, recipient_id, status, occurred_at)
                VALUES ($1, $2, $3, $4, $5) ON CONFLICT DO NOTHING
                """, connection, transaction);
            insert.Parameters.AddWithValue(item.PhoneNumberId);
            insert.Parameters.AddWithValue(item.ProviderMessageId);
            insert.Parameters.AddWithValue(item.RecipientId);
            insert.Parameters.AddWithValue(item.Status);
            insert.Parameters.AddWithValue(item.OccurredAtUtc);
            await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    public async Task<WhatsAppDeliveryReceipt?> GetAsync(Guid outboxId, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var parent = new NpgsqlCommand("SELECT conversation_id FROM whatsapp_outbox WHERE id = $1", connection, transaction);
        parent.Parameters.AddWithValue(outboxId);
        if (await parent.ExecuteScalarAsync(ct) is not Guid conversationId ||
            !await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return null;
        string dispatchState;
        await using (var state = new NpgsqlCommand("SELECT state FROM whatsapp_outbox WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            state.Parameters.AddWithValue(outboxId);
            dispatchState = (string)(await state.ExecuteScalarAsync(ct))!;
        }
        var events = new List<WhatsAppDeliveryEvent>();
        await using (var query = new NpgsqlCommand("""
            SELECT e.phone_number_id, e.provider_message_id, e.recipient_id, e.status, e.occurred_at
            FROM whatsapp_outbox o
            JOIN whatsapp_inbox i ON i.id = o.inbox_id
            JOIN whatsapp_dispatch_attempts a ON a.outbox_id = o.id
            JOIN whatsapp_delivery_events e ON e.provider_message_id = a.provider_message_id
                AND e.phone_number_id = i.phone_number_id AND e.recipient_id = i.sender_id
            WHERE o.id = $1 ORDER BY e.occurred_at, e.status
            """, connection, transaction))
        {
            query.Parameters.AddWithValue(outboxId);
            await using var reader = await query.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                events.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetDateTime(4)));
        }
        await using var audit = new NpgsqlCommand("""
            INSERT INTO whatsapp_outbox_events(outbox_id, actor_subject, actor_issuer, action) VALUES ($1, $2, $3, 'read')
            """, connection, transaction);
        audit.Parameters.AddWithValue(outboxId);
        audit.Parameters.AddWithValue(actor.Subject);
        audit.Parameters.AddWithValue(actor.Issuer);
        await audit.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        return new(outboxId, dispatchState, WhatsAppDelivery.Summarize(events.Select(e => e.Status)), events);
    }
}
