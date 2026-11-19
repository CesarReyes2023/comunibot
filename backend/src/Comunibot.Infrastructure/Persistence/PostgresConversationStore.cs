using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Comunibot.Application.Knowledge;
using Npgsql;
using NpgsqlTypes;
using System.Text.Json;
using Comunibot.Domain.Conversations;

namespace Comunibot.Infrastructure.Persistence;

public sealed partial class PostgresConversationStore(NpgsqlDataSource dataSource, ICurrentOperator actor) : IConversationStore
{
    public async Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken)
        => await AppendAsync(id, create, message, response, null, cancellationToken) is not null;

    public Task<ConversationReply?> AppendGuidedExchangeAsync(Guid id, bool create, string message,
        Func<CollectionIntake, KnowledgeEntry?, CollectionTurn> advance, CancellationToken ct)
        => AppendAsync(id, create, message, null, advance, ct);

    private async Task<ConversationReply?> AppendAsync(Guid id, bool create, string message, string? response,
        Func<CollectionIntake, KnowledgeEntry?, CollectionTurn>? advance, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (create)
        {
            if (!await OperatorRegistration.LockActorAsync(connection, transaction, actor, cancellationToken)) return null;
            await using var conversation = new NpgsqlCommand("INSERT INTO conversations(id, assigned_subject, assigned_issuer) VALUES ($1, $2, $3)", connection, transaction);
            conversation.Parameters.AddWithValue(id);
            conversation.Parameters.AddWithValue(actor.Subject);
            conversation.Parameters.AddWithValue(actor.Issuer);
            await conversation.ExecuteNonQueryAsync(cancellationToken);
        }
        else if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, id, cancellationToken))
        {
            await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.not_found", id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        Guid? evidenceId = null;
        if (advance is not null)
        {
            await using var readState = new NpgsqlCommand("SELECT state::text FROM collection_intakes WHERE conversation_id = $1", connection, transaction);
            readState.Parameters.AddWithValue(id);
            var json = await readState.ExecuteScalarAsync(cancellationToken) as string;
            var state = json is null ? new CollectionIntake() : JsonSerializer.Deserialize<CollectionIntake>(json)
                ?? throw new InvalidOperationException("Estado de recopilación inválido.");
            KnowledgeEntry? evidence = null;
            var topic = CommunityQuestions.Find(message)?.Id ?? state.Material;
            if (topic is not null)
            {
                await PostgresCuratedKnowledge.LockTopicAsync(connection, transaction, topic, true, cancellationToken);
                evidence = await PostgresCuratedKnowledge.ReadApprovedAsync(connection, transaction, topic, true, cancellationToken);
            }
            var turn = advance(state, evidence);
            evidenceId = turn.EvidenceId;
            if (evidenceId is not null && evidenceId != evidence?.Id)
                throw new InvalidOperationException("La cita no corresponde a la evidencia aprobada.");
            response = turn.Response;
            await using var saveState = new NpgsqlCommand("""
                INSERT INTO collection_intakes(conversation_id, state) VALUES ($1, $2)
                ON CONFLICT (conversation_id) DO UPDATE SET state = EXCLUDED.state, updated_at = clock_timestamp()
                """, connection, transaction);
            saveState.Parameters.AddWithValue(id);
            saveState.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(turn.State));
            await saveState.ExecuteNonQueryAsync(cancellationToken);
            if (turn.HandoffReason is not null)
                await PostgresHumanHandoffs.EnsureRequestedAsync(connection, transaction, actor, id, turn.HandoffReason, cancellationToken);
        }
        await using var insert = new NpgsqlCommand("""
            INSERT INTO messages(conversation_id, role, content)
            VALUES ($1, 'citizen', $2), ($1, 'assistant', $3) RETURNING sequence, role
            """, connection, transaction);
        insert.Parameters.AddWithValue(id);
        insert.Parameters.AddWithValue(message);
        insert.Parameters.AddWithValue(response ?? throw new InvalidOperationException("Falta la respuesta del turno."));
        long assistantSequence = 0;
        await using (var reader = await insert.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                if (reader.GetString(1) == "assistant") assistantSequence = reader.GetInt64(0);
        if (evidenceId is not null)
        {
            await using var citation = new NpgsqlCommand("INSERT INTO message_knowledge(message_sequence, revision_id) VALUES ($1, $2)", connection, transaction);
            citation.Parameters.AddWithValue(assistantSequence); citation.Parameters.AddWithValue(evidenceId.Value);
            await citation.ExecuteNonQueryAsync(cancellationToken);
        }
        await ConversationAudit.WriteAsync(connection, transaction, actor,
            create ? "conversation.created" : "conversation.appended", id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(id, response!);
    }

    public async Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, id, cancellationToken))
        {
            await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.not_found", id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        await using var command = new NpgsqlCommand("""
            SELECT m.sequence, m.role, m.content, m.created_at
            FROM conversations c LEFT JOIN messages m ON m.conversation_id = c.id
            WHERE c.id = $1 ORDER BY m.sequence
            """, connection, transaction);
        command.Parameters.AddWithValue(id);
        var messages = new List<StoredMessage>();
        bool found;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            found = await reader.ReadAsync(cancellationToken);
            if (found)
            {
                do
                {
                    if (!reader.IsDBNull(0))
                        messages.Add(new StoredMessage(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetDateTime(3)));
                } while (await reader.ReadAsync(cancellationToken));
            }
        }
        await ConversationAudit.WriteAsync(connection, transaction, actor,
            found ? "conversation.read" : "conversation.not_found", id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return found ? new ConversationHistory(id, messages) : null;
    }
}
