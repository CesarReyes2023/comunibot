using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

internal static class OperatorRegistration
{
    internal static Task<bool> LockActorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        ICurrentOperator actor, CancellationToken ct)
        => actor.IsAdministrator ? Task.FromResult(true) : LockEnabledAsync(connection, transaction, actor.Subject, actor.Issuer, ct);

    // Lock registration before conversation/outbox. Disabling waits for already authorized work to commit.
    internal static async Task<bool> LockEnabledAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string subject, string issuer, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT enabled FROM operators WHERE subject = $1 AND issuer = $2 FOR SHARE", connection, transaction);
        command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(issuer);
        return await command.ExecuteScalarAsync(ct) is true;
    }
}
