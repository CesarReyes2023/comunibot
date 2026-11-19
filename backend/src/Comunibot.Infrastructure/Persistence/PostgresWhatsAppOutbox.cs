using Comunibot.Application.Messaging;
using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresWhatsAppOutbox(NpgsqlDataSource source, ICurrentOperator actor) : IWhatsAppOutbox
{
    public async Task<OutboxResult> PrepareAsync(Guid inboxId, string body, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        Guid conversationId;
        await using (var inbox = new NpgsqlCommand("SELECT state, conversation_id FROM whatsapp_inbox WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            inbox.Parameters.AddWithValue(inboxId);
            await using var reader = await inbox.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return new(OutboxResultKind.NotFound);
            if (reader.GetString(0) != "processed") return new(actor.IsAdministrator ? OutboxResultKind.Conflict : OutboxResultKind.NotFound);
            conversationId = reader.GetGuid(1);
        }
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct))
            return new(OutboxResultKind.NotFound);
        await using var create = new NpgsqlCommand("""
            INSERT INTO whatsapp_outbox(id, inbox_id, conversation_id, body) VALUES ($1, $2, $3, $4)
            ON CONFLICT (inbox_id) DO NOTHING RETURNING id
            """, connection, transaction);
        var id = Guid.NewGuid();
        create.Parameters.AddWithValue(id);
        create.Parameters.AddWithValue(inboxId);
        create.Parameters.AddWithValue(conversationId);
        create.Parameters.AddWithValue(body);
        var created = await create.ExecuteScalarAsync(ct) is Guid;
        var entry = await ReadAsync(connection, transaction, inboxId, byInbox: true, ct);
        await AuditAsync(connection, transaction, entry!.Id, created ? "prepared" : "read", ct);
        await transaction.CommitAsync(ct);
        return new(OutboxResultKind.Success, entry);
    }

    public async Task<OutboxEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var entry = await ReadAsync(connection, transaction, id, byInbox: false, ct);
        if (entry is null) return null;
        await AuditAsync(connection, transaction, id, "read", ct);
        await transaction.CommitAsync(ct);
        return entry;
    }

    public async Task<OutboxResult> ReviewAsync(Guid id, Func<string, string?> decide, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var entry = await ReadAsync(connection, transaction, id, byInbox: false, ct);
        if (entry is null) return new(OutboxResultKind.NotFound);
        var next = decide(entry.State);
        if (next is null) return new(OutboxResultKind.Conflict);
        if (next != entry.State)
        {
            await using var update = new NpgsqlCommand("UPDATE whatsapp_outbox SET state = $2, updated_at = clock_timestamp() WHERE id = $1", connection, transaction);
            update.Parameters.AddWithValue(id);
            update.Parameters.AddWithValue(next);
            await update.ExecuteNonQueryAsync(ct);
        }
        await AuditAsync(connection, transaction, id, next == entry.State ? "read" : next, ct);
        await transaction.CommitAsync(ct);
        return new(OutboxResultKind.Success, entry with { State = next });
    }

    private async Task<OutboxEntry?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, bool byInbox, CancellationToken ct)
    {
        // Resolve only the parent ID first, then lock conversation before outbox consistently.
        await using var parent = new NpgsqlCommand(byInbox
            ? "SELECT conversation_id FROM whatsapp_outbox WHERE inbox_id = $1"
            : "SELECT conversation_id FROM whatsapp_outbox WHERE id = $1", connection, transaction);
        parent.Parameters.AddWithValue(id);
        if (await parent.ExecuteScalarAsync(ct) is not Guid conversationId
            || !await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return null;
        var sql = byInbox
            ? "SELECT id, inbox_id, conversation_id, body, state FROM whatsapp_outbox WHERE inbox_id = $1 FOR UPDATE"
            : "SELECT id, inbox_id, conversation_id, body, state FROM whatsapp_outbox WHERE id = $1 FOR UPDATE";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3), reader.GetString(4)) : null;
    }

    private async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO whatsapp_outbox_events(outbox_id, actor_subject, actor_issuer, action) VALUES ($1, $2, $3, $4)
            """, connection, transaction);
        command.Parameters.AddWithValue(id);
        command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer);
        command.Parameters.AddWithValue(action);
        await command.ExecuteNonQueryAsync(ct);
    }
}
