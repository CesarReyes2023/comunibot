using Comunibot.Application.Conversations;
using Comunibot.Application.Security;
using Npgsql;
using NpgsqlTypes;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresConversationAssignments(NpgsqlDataSource source, ICurrentOperator actor) : IConversationAssignments
{
    public async Task<bool> SetAsync(Guid conversationId, string? subject, string? issuer, CancellationToken cancellationToken)
    {
        if (!actor.IsAdministrator) throw new UnauthorizedAccessException();
        if (!AssignConversation.IsValidIdentity(subject, issuer)) throw new ArgumentException("Identidad inválida.");
        await using var connection = await source.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (subject is not null && issuer is not null
            && !await OperatorRegistration.LockEnabledAsync(connection, transaction, subject, issuer, cancellationToken))
            throw new OperatorNotEnabledException();
        if (!await ConversationAuthorization.LockAndAuthorizeAsync(connection, transaction, actor, conversationId, cancellationToken)) return false;
        await using var command = new NpgsqlCommand("""
            WITH changed AS (
                UPDATE conversations SET assigned_subject = $2, assigned_issuer = $3 WHERE id = $1 RETURNING id
            )
            INSERT INTO conversation_assignment_events(conversation_id, actor_subject, actor_issuer, assigned_subject, assigned_issuer)
            SELECT id, $4, $5, $2, $3 FROM changed
            """, connection, transaction);
        command.Parameters.AddWithValue(conversationId);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, (object?)subject ?? DBNull.Value);
        command.Parameters.AddWithValue(NpgsqlDbType.Varchar, (object?)issuer ?? DBNull.Value);
        command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
