using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresConversationStore(NpgsqlDataSource dataSource, ICurrentOperator actor) : IConversationStore
{
    public async Task<bool> AppendExchangeAsync(Guid id, bool create, string message, string response, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var conversation = new NpgsqlCommand(create
            ? "INSERT INTO conversations(id) VALUES ($1) RETURNING id"
            : "SELECT id FROM conversations WHERE id = $1 FOR UPDATE", connection, transaction);
        conversation.Parameters.AddWithValue(id);
        if (await conversation.ExecuteScalarAsync(cancellationToken) is null)
        {
            await ConversationAudit.WriteAsync(connection, transaction, actor, "conversation.not_found", id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return false;
        }
        await using var insert = new NpgsqlCommand("""
            INSERT INTO messages(conversation_id, role, content)
            VALUES ($1, 'citizen', $2), ($1, 'assistant', $3)
            """, connection, transaction);
        insert.Parameters.AddWithValue(id);
        insert.Parameters.AddWithValue(message);
        insert.Parameters.AddWithValue(response);
        await insert.ExecuteNonQueryAsync(cancellationToken);
        await ConversationAudit.WriteAsync(connection, transaction, actor,
            create ? "conversation.created" : "conversation.appended", id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<ConversationHistory?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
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
