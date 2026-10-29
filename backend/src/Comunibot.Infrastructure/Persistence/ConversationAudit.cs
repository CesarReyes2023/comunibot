using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

internal static class ConversationAudit
{
    internal static async Task WriteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        ICurrentOperator actor, string action, Guid conversationId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO audit_events(actor_subject, actor_issuer, action, conversation_id)
            VALUES ($1, $2, $3, $4)
            """, connection, transaction);
        command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer);
        command.Parameters.AddWithValue(action);
        command.Parameters.AddWithValue(conversationId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
