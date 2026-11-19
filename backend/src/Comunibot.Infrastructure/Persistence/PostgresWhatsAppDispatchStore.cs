using Comunibot.Application.Messaging;
using Comunibot.Application.Security;
using Comunibot.Domain.Messaging;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresWhatsAppDispatchStore(NpgsqlDataSource source, ICurrentOperator actor) : IWhatsAppDispatchStore
{
    public async Task<DispatchClaim> ClaimAsync(Guid id, string phoneNumberId, CancellationToken ct)
    {
        if (!actor.IsAdministrator) return new(DispatchClaimKind.NotFound);
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var parent = await ParentAsync(connection, transaction, id, ct);
        if (parent is null || !await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, parent.Value, ct))
            return new(DispatchClaimKind.NotFound);
        string state, body, phone, recipient;
        DateTime lastInbound, now;
        Guid? existingAttempt;
        string? providerId;
        await using (var select = new NpgsqlCommand("""
            SELECT o.state, o.body, i.phone_number_id, i.sender_id,
                (SELECT max(sent_at) FROM whatsapp_inbox WHERE phone_number_id = i.phone_number_id AND sender_id = i.sender_id),
                clock_timestamp(), a.attempt_id, a.provider_message_id
            FROM whatsapp_outbox o JOIN whatsapp_inbox i ON i.id = o.inbox_id
            LEFT JOIN whatsapp_dispatch_attempts a ON a.outbox_id = o.id
            WHERE o.id = $1 FOR UPDATE OF o
            """, connection, transaction))
        {
            select.Parameters.AddWithValue(id);
            await using var reader = await select.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return new(DispatchClaimKind.NotFound);
            state = reader.GetString(0); body = reader.GetString(1); phone = reader.GetString(2); recipient = reader.GetString(3);
            lastInbound = reader.GetDateTime(4); now = reader.GetDateTime(5);
            existingAttempt = reader.IsDBNull(6) ? null : reader.GetGuid(6);
            providerId = reader.IsDBNull(7) ? null : reader.GetString(7);
        }
        if (existingAttempt is not null)
        {
            await AuditAsync(connection, transaction, id, "read", actor.Subject, actor.Issuer, ct);
            await transaction.CommitAsync(ct);
            return new(DispatchClaimKind.Existing, existingAttempt.Value, Receipt: new(id, state, providerId));
        }
        if (state != OutboxReview.Approved || body != ReviewWhatsAppOutbox.Acknowledgement)
            return new(DispatchClaimKind.Conflict);
        if (phone != phoneNumberId || !WhatsAppDispatch.IsRecipient(recipient) || !WhatsAppDispatch.IsEligible(lastInbound, now))
            return new(DispatchClaimKind.Ineligible);

        var attempt = Guid.NewGuid();
        await using var insert = new NpgsqlCommand("""
            WITH attempt AS (
                INSERT INTO whatsapp_dispatch_attempts(outbox_id, attempt_id, actor_subject, actor_issuer)
                VALUES ($1, $2, $3, $4) RETURNING outbox_id
            )
            UPDATE whatsapp_outbox o SET state = 'dispatching', updated_at = clock_timestamp()
            FROM attempt WHERE o.id = attempt.outbox_id
            """, connection, transaction);
        insert.Parameters.AddWithValue(id); insert.Parameters.AddWithValue(attempt);
        insert.Parameters.AddWithValue(actor.Subject); insert.Parameters.AddWithValue(actor.Issuer);
        await insert.ExecuteNonQueryAsync(ct);
        await AuditAsync(connection, transaction, id, "dispatching", actor.Subject, actor.Issuer, ct);
        await transaction.CommitAsync(ct);
        return new(DispatchClaimKind.Claimed, attempt, new(phone, recipient, body, lastInbound + WhatsAppDispatch.ReplyWindow));
    }

    public async Task<DispatchReceipt> CompleteAsync(Guid id, Guid attemptId, WhatsAppSendResult result, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var parent = await ParentAsync(connection, transaction, id, ct) ?? throw new InvalidOperationException("Dispatch not found.");
        // Preserve the conversation -> outbox lock order. Recording a known outcome must
        // still succeed if the administrator's role/access changes while HTTP is in flight.
        await using (var parentLock = new NpgsqlCommand("SELECT id FROM conversations WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            parentLock.Parameters.AddWithValue(parent);
            await parentLock.ExecuteScalarAsync(ct);
        }
        string state, subject, issuer;
        string? existingProvider;
        await using (var select = new NpgsqlCommand("""
            SELECT o.state, a.provider_message_id, a.actor_subject, a.actor_issuer
            FROM whatsapp_outbox o JOIN whatsapp_dispatch_attempts a ON a.outbox_id = o.id
            WHERE o.id = $1 AND a.attempt_id = $2 FOR UPDATE OF o
            """, connection, transaction))
        {
            select.Parameters.AddWithValue(id); select.Parameters.AddWithValue(attemptId);
            await using var reader = await select.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("Dispatch attempt not found.");
            state = reader.GetString(0); existingProvider = reader.IsDBNull(1) ? null : reader.GetString(1);
            subject = reader.GetString(2); issuer = reader.GetString(3);
        }
        if (state != "dispatching") return new(id, state, existingProvider);
        var next = result.Outcome switch
        {
            WhatsAppSendOutcome.Accepted when !string.IsNullOrWhiteSpace(result.ProviderMessageId) => "accepted",
            WhatsAppSendOutcome.Rejected => "rejected",
            _ => "unknown"
        };
        var providerId = next == "accepted" ? result.ProviderMessageId : null;
        await using var update = new NpgsqlCommand("""
            WITH completed AS (
                UPDATE whatsapp_dispatch_attempts SET provider_message_id = $3, completed_at = clock_timestamp()
                WHERE outbox_id = $1 RETURNING outbox_id
            )
            UPDATE whatsapp_outbox o SET state = $2, updated_at = clock_timestamp()
            FROM completed WHERE o.id = completed.outbox_id
            """, connection, transaction);
        update.Parameters.AddWithValue(id); update.Parameters.AddWithValue(next);
        update.Parameters.AddWithValue(NpgsqlDbType.Varchar, (object?)providerId ?? DBNull.Value);
        await update.ExecuteNonQueryAsync(ct);
        await AuditAsync(connection, transaction, id, next, subject, issuer, ct);
        await transaction.CommitAsync(ct);
        return new(id, next, providerId);
    }

    private static async Task<Guid?> ParentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT conversation_id FROM whatsapp_outbox WHERE id = $1", connection, transaction);
        command.Parameters.AddWithValue(id);
        return await command.ExecuteScalarAsync(ct) is Guid parent ? parent : null;
    }

    private static async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, string action, string subject, string issuer, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO whatsapp_outbox_events(outbox_id, actor_subject, actor_issuer, action) VALUES ($1, $2, $3, $4)
            """, connection, transaction);
        command.Parameters.AddWithValue(id); command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(issuer); command.Parameters.AddWithValue(action);
        await command.ExecuteNonQueryAsync(ct);
    }
}
