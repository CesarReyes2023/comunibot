using Comunibot.Application.Messaging;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresWhatsAppProcessingStore(NpgsqlDataSource dataSource, bool guidedIntakeEnabled = false, bool requireConsent = true) : IWhatsAppProcessingStore
{
    public async Task<bool> ProcessNextAsync(Func<string, WhatsAppMessageDecision> prepare, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Serialize this short local transaction across API instances; no network calls inside it.
        await using var consumerLock = new NpgsqlCommand("SELECT pg_try_advisory_xact_lock(481726002)", connection, transaction);
        if (await consumerLock.ExecuteScalarAsync(cancellationToken) is not true) return false;

        Guid inboxId;
        string phoneNumberId, senderId, body;
        await using (var select = new NpgsqlCommand("""
            SELECT id, phone_number_id, sender_id, body FROM whatsapp_inbox
            WHERE state = 'pending' ORDER BY received_at, id LIMIT 1 FOR UPDATE
            """, connection, transaction))
        await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)) return false;
            inboxId = reader.GetGuid(0);
            phoneNumberId = reader.GetString(1);
            senderId = reader.GetString(2);
            body = reader.GetString(3);
        }

        var decision = prepare(body);
        Guid? conversationId = null;
        long? sequence = null;
        if (decision.RejectionCode is null)
        {
            await using var find = new NpgsqlCommand("""
                SELECT conversation_id FROM whatsapp_conversations WHERE phone_number_id = $1 AND sender_id = $2
                """, connection, transaction);
            find.Parameters.AddWithValue(phoneNumberId);
            find.Parameters.AddWithValue(senderId);
            conversationId = await find.ExecuteScalarAsync(cancellationToken) as Guid?;
            if (conversationId is null)
            {
                conversationId = Guid.NewGuid();
                await using var create = new NpgsqlCommand("""
                    WITH created AS (INSERT INTO conversations(id) VALUES ($1) RETURNING id)
                    INSERT INTO whatsapp_conversations(phone_number_id, sender_id, conversation_id)
                    SELECT $2, $3, id FROM created
                    """, connection, transaction);
                create.Parameters.AddWithValue(conversationId.Value);
                create.Parameters.AddWithValue(phoneNumberId);
                create.Parameters.AddWithValue(senderId);
                await create.ExecuteNonQueryAsync(cancellationToken);
            }
            if (guidedIntakeEnabled)
            {
                await using var parentLock = new NpgsqlCommand("SELECT id FROM conversations WHERE id = $1 FOR UPDATE", connection, transaction);
                parentLock.Parameters.AddWithValue(conversationId.Value);
                await parentLock.ExecuteScalarAsync(cancellationToken);
            }
            var consentReply = guidedIntakeEnabled && requireConsent
                ? await WhatsAppCitizenConsent.RespondAsync(connection, transaction, conversationId.Value, inboxId, decision.Content!, cancellationToken)
                : null;
            var authorizationReply = guidedIntakeEnabled && requireConsent && consentReply is null
                ? await WhatsAppSubmissionAuthorization.RespondAsync(connection, transaction, conversationId.Value, inboxId, decision.Content!, cancellationToken)
                : null;
            await using var message = new NpgsqlCommand("""
                INSERT INTO messages(conversation_id, role, content) VALUES ($1, 'citizen', $2) RETURNING sequence
                """, connection, transaction);
            message.Parameters.AddWithValue(conversationId.Value);
            message.Parameters.AddWithValue(consentReply is null ? decision.Content! : "[Turno de consentimiento; contenido no incorporado a la captura]");
            sequence = (long)(await message.ExecuteScalarAsync(cancellationToken))!;
            if (consentReply is not null)
                await WhatsAppCitizenConsent.AppendReplyAsync(connection, transaction, conversationId.Value, inboxId, consentReply, cancellationToken);
            else if (authorizationReply is not null)
                await WhatsAppCitizenConsent.AppendReplyAsync(connection, transaction, conversationId.Value, inboxId, authorizationReply, cancellationToken);
            else if (guidedIntakeEnabled)
                await WhatsAppGuidedIntake.AppendAsync(connection, transaction, conversationId.Value, inboxId, decision.Content!, cancellationToken);
        }

        var state = decision.RejectionCode is null ? "processed" : "rejected";
        await using var finish = new NpgsqlCommand("""
            WITH completed AS (
                UPDATE whatsapp_inbox SET state = $2, conversation_id = $3, message_sequence = $4,
                    processed_at = clock_timestamp(), rejection_code = $5 WHERE id = $1
                RETURNING id, state
            )
            INSERT INTO whatsapp_processing_events(inbox_id, outcome) SELECT id, state FROM completed
            """, connection, transaction);
        finish.Parameters.AddWithValue(inboxId);
        finish.Parameters.AddWithValue(state);
        finish.Parameters.AddWithValue(NpgsqlDbType.Uuid, (object?)conversationId ?? DBNull.Value);
        finish.Parameters.AddWithValue(NpgsqlDbType.Bigint, (object?)sequence ?? DBNull.Value);
        finish.Parameters.AddWithValue(NpgsqlDbType.Varchar, (object?)decision.RejectionCode ?? DBNull.Value);
        await finish.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
