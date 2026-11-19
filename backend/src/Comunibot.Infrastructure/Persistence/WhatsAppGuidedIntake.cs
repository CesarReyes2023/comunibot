using System.Text.Json;
using Comunibot.Application.Conversations;
using Comunibot.Application.Knowledge;
using Comunibot.Application.Security;
using Comunibot.Domain.Conversations;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

// Local pilot adapter: prepares a reply in history, never calls a transport or grants consent.
internal static class WhatsAppGuidedIntake
{
    private sealed class ProcessingActor : ICurrentOperator
    {
        public string Subject => "whatsapp-guided-processor";
        public string Issuer => "comunibot-system";
        public bool IsAdministrator => false;
    }
    private static readonly ICurrentOperator Actor = new ProcessingActor();

    internal static async Task AppendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid conversationId, Guid inboxId, string content, CancellationToken ct)
    {
        // The caller holds the conversation lock before inserting the citizen message.
        await using var read = new NpgsqlCommand("SELECT state::text FROM collection_intakes WHERE conversation_id = $1", connection, transaction);
        read.Parameters.AddWithValue(conversationId);
        var json = await read.ExecuteScalarAsync(ct) as string;
        var state = json is null ? new CollectionIntake() : JsonSerializer.Deserialize<CollectionIntake>(json)
            ?? throw new InvalidOperationException("Estado de captura inválido.");
        KnowledgeEntry? evidence = null;
        var topic = CommunityQuestions.Find(content)?.Id ?? state.Material;
        if (topic is not null)
        {
            await PostgresCuratedKnowledge.LockTopicAsync(connection, transaction, topic, true, ct);
            evidence = await PostgresCuratedKnowledge.ReadApprovedAsync(connection, transaction, topic, true, ct);
        }
        var turn = CollectionIntakeFlow.Advance(state, content, DateOnly.FromDateTime(DateTime.UtcNow), evidence);
        await using var save = new NpgsqlCommand("""
            INSERT INTO collection_intakes(conversation_id, state) VALUES ($1, $2)
            ON CONFLICT (conversation_id) DO UPDATE SET state = EXCLUDED.state, updated_at = clock_timestamp()
            """, connection, transaction);
        save.Parameters.AddWithValue(conversationId); save.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(turn.State));
        await save.ExecuteNonQueryAsync(ct);
        await using var message = new NpgsqlCommand("INSERT INTO messages(conversation_id, role, content) VALUES ($1, 'assistant', $2) RETURNING sequence", connection, transaction);
        message.Parameters.AddWithValue(conversationId); message.Parameters.AddWithValue(turn.Response);
        var sequence = (long)(await message.ExecuteScalarAsync(ct))!;
        await using var reply = new NpgsqlCommand("INSERT INTO whatsapp_guided_replies(inbox_id, message_sequence) VALUES ($1, $2)", connection, transaction);
        reply.Parameters.AddWithValue(inboxId); reply.Parameters.AddWithValue(sequence);
        await reply.ExecuteNonQueryAsync(ct);
        if (turn.EvidenceId is not null)
        {
            await using var citation = new NpgsqlCommand("INSERT INTO message_knowledge(message_sequence, revision_id) VALUES ($1, $2)", connection, transaction);
            citation.Parameters.AddWithValue(sequence); citation.Parameters.AddWithValue(turn.EvidenceId.Value);
            await citation.ExecuteNonQueryAsync(ct);
        }
        if (turn.HandoffReason is not null)
            await PostgresHumanHandoffs.EnsureRequestedAsync(connection, transaction, Actor, conversationId, turn.HandoffReason, ct);
        await ConversationAudit.WriteAsync(connection, transaction, Actor, "conversation.appended", conversationId, ct);
    }
}
