using Comunibot.Application.Knowledge;
using Comunibot.Application.Security;
using Comunibot.Domain.Knowledge;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresCuratedKnowledge(NpgsqlDataSource source, ICurrentOperator actor) : ICuratedKnowledge
{
    private const string Columns = "id, material, title, source_url, guidance, recipient, contact_url, review_by, state, version";
    private void Authorize()
    {
        if (!actor.IsAdministrator) throw new UnauthorizedAccessException();
    }

    public async Task<KnowledgeEntry> CreateAsync(KnowledgeDraft document, CancellationToken ct)
    {
        Authorize();
        if (!document.IsValid()) throw new ArgumentException("Fuente inválida.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var id = Guid.NewGuid();
        await using var command = new NpgsqlCommand("""
            INSERT INTO knowledge_revisions(id, material, title, source_url, guidance, recipient, contact_url, review_by)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
            """, connection, transaction);
        command.Parameters.AddWithValue(id); command.Parameters.AddWithValue(document.Material);
        command.Parameters.AddWithValue(document.Title); command.Parameters.AddWithValue(document.SourceUrl);
        command.Parameters.AddWithValue(document.Guidance); command.Parameters.AddWithValue(document.Recipient);
        command.Parameters.AddWithValue(document.ContactUrl); command.Parameters.AddWithValue(document.ReviewBy);
        await command.ExecuteNonQueryAsync(ct);
        var entry = new KnowledgeEntry(id, document, "draft", 1);
        await AuditAsync(connection, transaction, entry, "created", ct);
        await transaction.CommitAsync(ct);
        return entry;
    }

    public async Task<KnowledgeEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        Authorize();
        await using var connection = await source.OpenConnectionAsync(ct);
        return await ReadAsync(connection, null, id, ct);
    }

    public async Task<IReadOnlyList<KnowledgeEntry>> ListAsync(Guid? after, int limit, CancellationToken ct)
    {
        Authorize();
        if (after == Guid.Empty || limit is < 1 or > 100) throw new ArgumentException("Paginación inválida.");
        await using var command = source.CreateCommand($"SELECT {Columns} FROM knowledge_revisions WHERE ($1::uuid IS NULL OR id > $1) ORDER BY id LIMIT $2");
        command.Parameters.AddWithValue(NpgsqlDbType.Uuid, (object?)after ?? DBNull.Value);
        command.Parameters.AddWithValue(limit);
        var entries = new List<KnowledgeEntry>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) entries.Add(Entry(reader));
        return entries;
    }

    public async Task<KnowledgeResult> ReviewAsync(Guid id, string state, long version, CancellationToken ct)
    {
        Authorize();
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var entry = await ReadAsync(connection, transaction, id, ct);
        if (entry is null) return new(KnowledgeResultKind.NotFound);
        // Topic first, then revision. Chat uses a shared topic lock until its draft commits.
        await LockTopicAsync(connection, transaction, entry.Document.Material, false, ct);
        entry = (await ReadAsync(connection, transaction, id, ct))!;
        if (version < 1 || entry.Version != version || !KnowledgeRules.CanTransition(entry.State, state)
            || (state == "approved" && entry.Document.ReviewBy < DateOnly.FromDateTime(DateTime.UtcNow)))
            return new(KnowledgeResultKind.Conflict);
        if (state == "approved")
        {
            var previous = await ReadApprovedAsync(connection, transaction, entry.Document.Material, false, ct);
            if (previous is not null) await ChangeAsync(connection, transaction, previous, "withdrawn", "superseded", ct);
        }
        entry = await ChangeAsync(connection, transaction, entry, state, state, ct);
        await transaction.CommitAsync(ct);
        return new(KnowledgeResultKind.Success, entry);
    }

    internal static async Task LockTopicAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string material, bool shared, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT material FROM knowledge_topics WHERE material = $1 FOR " + (shared ? "SHARE" : "UPDATE"), connection, transaction);
        command.Parameters.AddWithValue(material);
        await command.ExecuteScalarAsync(ct);
    }

    internal static async Task<KnowledgeEntry?> ReadApprovedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string material, bool onlyCurrent, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT {Columns} FROM knowledge_revisions WHERE material = $1 AND state = 'approved' AND (NOT $2 OR review_by >= $3)", connection, transaction);
        command.Parameters.AddWithValue(material); command.Parameters.AddWithValue(onlyCurrent);
        command.Parameters.AddWithValue(DateOnly.FromDateTime(DateTime.UtcNow));
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Entry(reader) : null;
    }

    private static async Task<KnowledgeEntry?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid id, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT {Columns} FROM knowledge_revisions WHERE id = $1", connection, transaction);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Entry(reader) : null;
    }

    private async Task<KnowledgeEntry> ChangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, KnowledgeEntry entry, string state, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("UPDATE knowledge_revisions SET state = $2, version = version + 1 WHERE id = $1", connection, transaction);
        command.Parameters.AddWithValue(entry.Id); command.Parameters.AddWithValue(state);
        await command.ExecuteNonQueryAsync(ct);
        entry = entry with { State = state, Version = entry.Version + 1 };
        await AuditAsync(connection, transaction, entry, action, ct);
        return entry;
    }

    private async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, KnowledgeEntry entry, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO knowledge_events(revision_id, actor_subject, actor_issuer, action, version) VALUES ($1, $2, $3, $4, $5)
            """, connection, transaction);
        command.Parameters.AddWithValue(entry.Id); command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer); command.Parameters.AddWithValue(action); command.Parameters.AddWithValue(entry.Version);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static KnowledgeEntry Entry(NpgsqlDataReader reader) => new(reader.GetGuid(0),
        new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
            reader.GetString(5), reader.GetString(6), reader.GetFieldValue<DateOnly>(7)), reader.GetString(8), reader.GetInt64(9));
}
