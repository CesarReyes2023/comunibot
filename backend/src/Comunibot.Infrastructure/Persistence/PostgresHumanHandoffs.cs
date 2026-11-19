using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Comunibot.Domain.Conversations;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresHumanHandoffs(NpgsqlDataSource source, ICurrentOperator actor) : IHumanHandoffs
{
    // Caller already holds the authorized conversation lock. No citizen text is audited.
    internal static async Task EnsureRequestedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        ICurrentOperator actor, Guid id, string reason, CancellationToken ct)
    {
        if (!HumanHandoff.IsReason(reason)) throw new ArgumentException("Motivo inválido.");
        await using var command = new NpgsqlCommand("""
            WITH changed AS (
                INSERT INTO human_handoffs(conversation_id, reason) VALUES ($1, $4)
                ON CONFLICT (conversation_id) DO UPDATE
                    SET state = 'pending', reason = EXCLUDED.reason, version = human_handoffs.version + 1,
                        updated_at = clock_timestamp()
                    WHERE human_handoffs.state = 'closed'
                RETURNING conversation_id, version
            )
            INSERT INTO human_handoff_events(conversation_id, actor_subject, actor_issuer, action, version)
                SELECT conversation_id, $2, $3, CASE WHEN version = 1 THEN 'requested' ELSE 'pending' END, version FROM changed
            """, connection, transaction);
        command.Parameters.AddWithValue(id); command.Parameters.AddWithValue(actor.Subject); command.Parameters.AddWithValue(actor.Issuer);
        command.Parameters.AddWithValue(reason);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<HandoffResult> RequestAsync(Guid id, string reason, CancellationToken ct)
    {
        if (!HumanHandoff.IsReason(reason)) throw new ArgumentException("Motivo inválido.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, id, ct))
            return new(HandoffResultKind.NotFound);
        await using var insert = new NpgsqlCommand("""
            INSERT INTO human_handoffs(conversation_id, reason) VALUES ($1, $2)
            ON CONFLICT (conversation_id) DO NOTHING
            """, connection, transaction);
        insert.Parameters.AddWithValue(id); insert.Parameters.AddWithValue(reason);
        var created = await insert.ExecuteNonQueryAsync(ct) == 1;
        var entry = (await ReadAsync(connection, transaction, id, ct))!;
        await AuditAsync(connection, transaction, entry, created ? "requested" : "read", ct);
        await transaction.CommitAsync(ct);
        return new(HandoffResultKind.Success, entry);
    }

    public async Task<HandoffEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, id, ct)) return null;
        var entry = await ReadAsync(connection, transaction, id, ct);
        if (entry is null) return null;
        await AuditAsync(connection, transaction, entry, "read", ct);
        await transaction.CommitAsync(ct);
        return entry;
    }

    public async Task<HandoffResult> TransitionAsync(Guid id, string state, long expectedVersion, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, id, ct))
            return new(HandoffResultKind.NotFound);
        var entry = await ReadAsync(connection, transaction, id, ct);
        if (entry is null) return new(HandoffResultKind.NotFound);
        if (entry.Version != expectedVersion || !HumanHandoff.CanTransition(entry.State, state)) return new(HandoffResultKind.Conflict);
        var changed = entry.State != state;
        if (changed)
        {
            await using var update = new NpgsqlCommand("""
                UPDATE human_handoffs SET state = $2, version = version + 1, updated_at = clock_timestamp()
                WHERE conversation_id = $1
                """, connection, transaction);
            update.Parameters.AddWithValue(id); update.Parameters.AddWithValue(state);
            await update.ExecuteNonQueryAsync(ct);
            entry = (await ReadAsync(connection, transaction, id, ct))!;
        }
        await AuditAsync(connection, transaction, entry, changed ? state : "read", ct);
        await transaction.CommitAsync(ct);
        return new(HandoffResultKind.Success, entry);
    }

    public async Task<IReadOnlyList<HandoffEntry>> ListOpenAsync(Guid? after, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100 || after == Guid.Empty) throw new ArgumentException("Paginación inválida.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await OperatorRegistration.LockActorAsync(connection, transaction, actor, ct)) return [];
        // Same operator -> conversation lock order as individual writes. No message content in the queue.
        await using var query = new NpgsqlCommand("""
            SELECT c.id
            FROM human_handoffs h JOIN conversations c ON c.id = h.conversation_id
            WHERE h.state <> 'closed' AND ($1::uuid IS NULL OR h.conversation_id > $1)
                AND ($2 OR (c.assigned_subject = $3 AND c.assigned_issuer = $4))
            ORDER BY c.id LIMIT $5 FOR UPDATE OF c
            """, connection, transaction);
        query.Parameters.AddWithValue(NpgsqlDbType.Uuid, (object?)after ?? DBNull.Value);
        query.Parameters.AddWithValue(actor.IsAdministrator); query.Parameters.AddWithValue(actor.Subject);
        query.Parameters.AddWithValue(actor.Issuer); query.Parameters.AddWithValue(limit);
        var entries = new List<HandoffEntry>();
        var ids = new List<Guid>();
        await using (var reader = await query.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) ids.Add(reader.GetGuid(0));
        // A transition can commit while the queue waits for a conversation lock.
        // Read the current handoff after obtaining that lock, not the older join snapshot.
        foreach (var id in ids)
        {
            var entry = await ReadAsync(connection, transaction, id, ct);
            if (entry is not null && entry.State != "closed") entries.Add(entry);
        }
        foreach (var entry in entries) await AuditAsync(connection, transaction, entry, "read", ct);
        await transaction.CommitAsync(ct);
        return entries;
    }

    private static async Task<HandoffEntry?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT conversation_id, reason, state, version, updated_at FROM human_handoffs WHERE conversation_id = $1
            """, connection, transaction);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Entry(reader) : null;
    }

    private static HandoffEntry Entry(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3), reader.GetDateTime(4));

    private async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, HandoffEntry entry, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO human_handoff_events(conversation_id, actor_subject, actor_issuer, action, version)
            VALUES ($1, $2, $3, $4, $5)
            """, connection, transaction);
        command.Parameters.AddWithValue(entry.ConversationId); command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer); command.Parameters.AddWithValue(action); command.Parameters.AddWithValue(entry.Version);
        await command.ExecuteNonQueryAsync(ct);
    }
}
