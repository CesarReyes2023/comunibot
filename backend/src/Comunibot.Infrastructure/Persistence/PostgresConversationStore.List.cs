using Comunibot.Application.Conversations;
using Npgsql;
using NpgsqlTypes;
namespace Comunibot.Infrastructure.Persistence;

public sealed partial class PostgresConversationStore
{
    public async Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid? after, int limit, CancellationToken ct)
    {
        if (after == Guid.Empty || limit is < 1 or > 100) throw new ArgumentException("Paginación inválida.");
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await OperatorRegistration.LockActorAsync(connection, transaction, actor, ct)) return [];
        // Match the operator -> conversation lock order used by writes and assignments.
        await using var select = new NpgsqlCommand("""
            SELECT c.id FROM conversations c
            WHERE ($1::uuid IS NULL OR c.id > $1)
                AND ($2 OR (c.assigned_subject = $3 AND c.assigned_issuer = $4))
            ORDER BY c.id LIMIT $5 FOR SHARE OF c
            """, connection, transaction);
        select.Parameters.AddWithValue(NpgsqlDbType.Uuid, (object?)after ?? DBNull.Value);
        select.Parameters.AddWithValue(actor.IsAdministrator); select.Parameters.AddWithValue(actor.Subject);
        select.Parameters.AddWithValue(actor.Issuer); select.Parameters.AddWithValue(limit);
        var ids = new List<Guid>();
        await using (var reader = await select.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) ids.Add(reader.GetGuid(0));
        // Fresh metadata after locks; no citizen text is returned or audited by the list.
        await using var metadata = new NpgsqlCommand("""
            SELECT c.id, c.created_at, max(m.created_at), count(m.sequence)
            FROM conversations c LEFT JOIN messages m ON m.conversation_id = c.id
            WHERE c.id = ANY($1) GROUP BY c.id, c.created_at ORDER BY c.id
            """, connection, transaction);
        metadata.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Uuid, ids.ToArray());
        var items = new List<ConversationSummary>();
        await using (var reader = await metadata.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                items.Add(new(reader.GetGuid(0),reader.GetDateTime(1),reader.IsDBNull(2) ? null : reader.GetDateTime(2),reader.GetInt64(3)));
        foreach (var id in ids) await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", id, ct);
        await transaction.CommitAsync(ct);
        return items;
    }
}
