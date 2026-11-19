using Comunibot.Application.Security;
using Comunibot.Domain.Conversations;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

internal static class ConversationAuthorization
{
    // Hold the conversation lock until the protected operation commits, including its audit.
    internal static async Task<bool> LockAndAuthorizeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        ICurrentOperator actor, Guid id, CancellationToken ct)
    {
        if (!await OperatorRegistration.LockActorAsync(connection, transaction, actor, ct)) return false;
        await using var command = new NpgsqlCommand("SELECT assigned_subject, assigned_issuer FROM conversations WHERE id = $1 FOR UPDATE", connection, transaction);
        command.Parameters.AddWithValue(id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && ConversationAccess.Allows(actor.IsAdministrator, actor.Subject, actor.Issuer,
            reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1));
    }
}
