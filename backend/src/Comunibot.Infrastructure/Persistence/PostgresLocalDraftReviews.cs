using System.Security.Cryptography;
using System.Text;
using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Comunibot.Domain.Conversations;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresLocalDraftReviews(NpgsqlDataSource source, ICurrentOperator actor) : ILocalDraftReviews
{
    public async Task<LocalDraftReview?> GetAsync(Guid conversationId, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct)) return null;
        var review = await ReadAsync(connection, transaction, conversationId, ct);
        await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.read", conversationId, ct);
        await transaction.CommitAsync(ct);
        return review;
    }

    public async Task<DraftReviewResult> DecideAsync(Guid conversationId, long messageSequence, string contentHash,
        long version, string decision, CancellationToken ct)
    {
        if (!LocalDraftReviewInput.IsValid(messageSequence, contentHash, version, decision)) throw new ArgumentException("Revisión inválida.");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, ct))
            return new(DraftReviewResultKind.NotFound);
        var review = await ReadAsync(connection, transaction, conversationId, ct);
        if (review is null) return new(DraftReviewResultKind.NotFound);
        if (review.MessageSequence != messageSequence || review.ContentHash != contentHash || review.Version != version
            || !DraftReview.CanTransition(review.State, decision)
            || (decision == "approved" && (!review.IsCurrent || !review.EvidenceAvailable)))
            return new(DraftReviewResultKind.Conflict);
        await using var command = new NpgsqlCommand("""
            INSERT INTO local_draft_review_events(message_sequence, content_hash, decision, version, actor_subject, actor_issuer)
            VALUES ($1, $2, $3, $4, $5, $6)
            """, connection, transaction);
        command.Parameters.AddWithValue(messageSequence); command.Parameters.AddWithValue(contentHash);
        command.Parameters.AddWithValue(decision); command.Parameters.AddWithValue(version + 1);
        command.Parameters.AddWithValue(actor.Subject); command.Parameters.AddWithValue(actor.Issuer);
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        return new(DraftReviewResultKind.Success, review with { State = decision, Version = version + 1 });
    }

    private static async Task<LocalDraftReview?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        // Same conversation -> topic lock order as draft generation. Re-read source state after locking.
        await using var topic = new NpgsqlCommand("""
            SELECT k.material FROM messages m JOIN message_knowledge mk ON mk.message_sequence = m.sequence
                JOIN knowledge_revisions k ON k.id = mk.revision_id
            WHERE m.conversation_id = $1 AND k.material IN ('basura', 'reciclaje') ORDER BY m.sequence DESC LIMIT 1
            """, connection, transaction);
        topic.Parameters.AddWithValue(id);
        if (await topic.ExecuteScalarAsync(ct) is not string material) return null;
        await PostgresCuratedKnowledge.LockTopicAsync(connection, transaction, material, true, ct);
        await using var command = new NpgsqlCommand("""
            SELECT m.sequence, m.content, k.id, COALESCE(e.decision, 'pending'), COALESCE(e.version, 0),
                NOT EXISTS (SELECT 1 FROM messages newer WHERE newer.conversation_id = m.conversation_id AND newer.sequence > m.sequence),
                k.state = 'approved' AND k.review_by >= $2
            FROM messages m JOIN message_knowledge mk ON mk.message_sequence = m.sequence
                JOIN knowledge_revisions k ON k.id = mk.revision_id
                LEFT JOIN LATERAL (SELECT decision, version FROM local_draft_review_events
                    WHERE message_sequence = m.sequence ORDER BY version DESC LIMIT 1) e ON true
            WHERE m.conversation_id = $1 AND k.material IN ('basura', 'reciclaje') ORDER BY m.sequence DESC LIMIT 1
            """, connection, transaction);
        command.Parameters.AddWithValue(id); command.Parameters.AddWithValue(DateOnly.FromDateTime(DateTime.UtcNow));
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var content = reader.GetString(1);
        return new(reader.GetInt64(0), content, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))),
            reader.GetGuid(2), reader.GetString(3), reader.GetInt64(4), reader.GetBoolean(5), reader.GetBoolean(6));
    }
}
