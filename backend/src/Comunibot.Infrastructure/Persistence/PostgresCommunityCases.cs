using System.Text.Json;
using Comunibot.Application.Cases;
using Comunibot.Application.Security;
using Comunibot.Domain.Cases;
using Comunibot.Domain.Conversations;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresCommunityCases(NpgsqlDataSource source, ICurrentOperator actor) : ICommunityCases
{
    public async Task<CaseResult> CreateAsync(Guid conversationId, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return new(CaseResultKind.NotFound);
        var entry = await ReadAsync(connection, transaction, conversationId, ct);
        if (entry is null)
        {
            await using var read = new NpgsqlCommand("SELECT state::text FROM collection_intakes WHERE conversation_id = $1", connection, transaction);
            read.Parameters.AddWithValue(conversationId);
            var json = await read.ExecuteScalarAsync(ct) as string;
            var intake = json is null ? null : JsonSerializer.Deserialize<CollectionIntake>(json);
            if (intake is not { Step: "ready", Material: not null, Neighborhood: not null, Intersection: not null, ScheduledDate: not null })
                return new(CaseResultKind.Conflict);
            var snapshot = new CaseSnapshot(intake.Material, intake.Neighborhood, intake.Intersection, intake.ScheduledDate);
            await using var insert = new NpgsqlCommand("INSERT INTO community_cases(id, conversation_id, snapshot) VALUES ($1, $2, $3)", connection, transaction);
            insert.Parameters.AddWithValue(Guid.NewGuid()); insert.Parameters.AddWithValue(conversationId);
            insert.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(snapshot));
            await insert.ExecuteNonQueryAsync(ct);
            entry = (await ReadAsync(connection, transaction, conversationId, ct))!;
            await AuditAsync(connection, transaction, entry, "created", ct);
        }
        await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", conversationId, ct);
        await transaction.CommitAsync(ct);
        return new(CaseResultKind.Success, entry);
    }

    public async Task<CommunityCase?> GetAsync(Guid conversationId, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return null;
        var entry = await ReadAsync(connection, transaction, conversationId, ct);
        await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", conversationId, ct);
        await transaction.CommitAsync(ct);
        return entry;
    }

    public async Task<CaseResult> UpdateAsync(Guid conversationId, CaseUpdate input, CancellationToken ct)
    {
        if (!input.IsValid()) throw new ArgumentException("Cambio de caso inválido.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return new(CaseResultKind.NotFound);
        var entry = await ReadAsync(connection, transaction, conversationId, ct);
        if (entry is null) return new(CaseResultKind.NotFound);
        if (entry.Version != input.Version || !CaseLifecycle.CanTransition(entry.State, input.State)
            || (input.FollowUpAt != entry.FollowUpAt && input.FollowUpAt <= DateTimeOffset.UtcNow)) return new(CaseResultKind.Conflict);
        if (entry.State != input.State || entry.Outcome != input.Outcome || entry.FollowUpAt != input.FollowUpAt)
        {
            await using var update = new NpgsqlCommand("""
                UPDATE community_cases SET state = $2, outcome = $3, follow_up_at = $4, version = version + 1,
                    updated_at = clock_timestamp() WHERE conversation_id = $1
                """, connection, transaction);
            update.Parameters.AddWithValue(conversationId); update.Parameters.AddWithValue(input.State);
            update.Parameters.AddWithValue(NpgsqlDbType.Text, (object?)input.Outcome ?? DBNull.Value);
            update.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, (object?)input.FollowUpAt?.ToUniversalTime() ?? DBNull.Value);
            await update.ExecuteNonQueryAsync(ct);
            entry = (await ReadAsync(connection, transaction, conversationId, ct))!;
            await AuditAsync(connection, transaction, entry, "updated", ct);
        }
        await transaction.CommitAsync(ct);
        return new(CaseResultKind.Success, entry);
    }

    public async Task<IReadOnlyList<CaseQueueEntry>> ListAsync(Guid? after, int limit, bool dueOnly, CancellationToken ct)
    {
        if (after == Guid.Empty || limit is < 1 or > 100) throw new ArgumentException("Paginación inválida.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await OperatorRegistration.LockActorAsync(connection, transaction, actor, ct)) return [];
        await using var query = new NpgsqlCommand("""
            SELECT c.id FROM conversations c JOIN community_cases k ON k.conversation_id = c.id
            WHERE ($1::uuid IS NULL OR c.id > $1) AND ($2 OR (c.assigned_subject = $3 AND c.assigned_issuer = $4))
                AND (NOT $5 OR (k.follow_up_at <= clock_timestamp() AND k.state IN ('open', 'in_progress')))
            ORDER BY c.id LIMIT $6 FOR UPDATE OF c
            """, connection, transaction);
        query.Parameters.AddWithValue(NpgsqlDbType.Uuid, (object?)after ?? DBNull.Value);
        query.Parameters.AddWithValue(actor.IsAdministrator); query.Parameters.AddWithValue(actor.Subject);
        query.Parameters.AddWithValue(actor.Issuer); query.Parameters.AddWithValue(dueOnly); query.Parameters.AddWithValue(limit);
        var ids = new List<Guid>();
        await using (var reader = await query.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) ids.Add(reader.GetGuid(0));
        var entries = new List<CaseQueueEntry>();
        foreach (var id in ids)
        {
            var entry = (await ReadAsync(connection, transaction, id, ct))!;
            if (dueOnly && (entry.FollowUpAt is null || entry.FollowUpAt > DateTimeOffset.UtcNow || entry.State is "closed" or "resolved")) continue;
            entries.Add(new(entry.Id, id, entry.State, entry.FollowUpAt, entry.Version));
            await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", id, ct);
        }
        await transaction.CommitAsync(ct);
        return entries;
    }

    public async Task<IReadOnlyList<CaseEvent>?> HistoryAsync(Guid conversationId, long after, int limit, CancellationToken ct)
    {
        if (after < 0 || limit is < 1 or > 100) throw new ArgumentException("Paginación inválida.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return null;
        var entry = await ReadAsync(connection, transaction, conversationId, ct);
        if (entry is null) return null;
        await using var query = new NpgsqlCommand("""
            SELECT id, action, state, outcome, follow_up_at, version, created_at FROM community_case_events
            WHERE case_id = $1 AND id > $2 ORDER BY id LIMIT $3
            """, connection, transaction);
        query.Parameters.AddWithValue(entry.Id); query.Parameters.AddWithValue(after); query.Parameters.AddWithValue(limit);
        var events = new List<CaseEvent>();
        await using (var reader = await query.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) events.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                reader.GetInt64(5), reader.GetDateTime(6)));
        await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", conversationId, ct);
        await transaction.CommitAsync(ct);
        return events;
    }

    private static async Task<CommunityCase?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var query = new NpgsqlCommand("""
            SELECT id, conversation_id, snapshot::text, state, outcome, follow_up_at, version, updated_at
            FROM community_cases WHERE conversation_id = $1
            """, connection, transaction);
        query.Parameters.AddWithValue(id);
        await using var reader = await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetGuid(1), JsonSerializer.Deserialize<CaseSnapshot>(reader.GetString(2))!,
            reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
            reader.GetInt64(6), reader.GetDateTime(7)) : null;
    }

    private async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CommunityCase entry, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO community_case_events(case_id, action, state, outcome, follow_up_at, version, actor_subject, actor_issuer)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
            """, connection, transaction);
        command.Parameters.AddWithValue(entry.Id); command.Parameters.AddWithValue(action); command.Parameters.AddWithValue(entry.State);
        command.Parameters.AddWithValue(NpgsqlDbType.Text, (object?)entry.Outcome ?? DBNull.Value);
        command.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, (object?)entry.FollowUpAt ?? DBNull.Value);
        command.Parameters.AddWithValue(entry.Version); command.Parameters.AddWithValue(actor.Subject); command.Parameters.AddWithValue(actor.Issuer);
        await command.ExecuteNonQueryAsync(ct);
    }
}
