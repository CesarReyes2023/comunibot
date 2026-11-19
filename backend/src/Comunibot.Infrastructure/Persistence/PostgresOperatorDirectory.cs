using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresOperatorDirectory(NpgsqlDataSource source, ICurrentOperator actor) : IOperatorDirectory
{
    public async Task<RegisteredOperator> SetAsync(string subject, string issuer, bool enabled, CancellationToken ct)
    {
        Validate(subject, issuer);
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO operators(subject, issuer, enabled) VALUES ($1, $2, $3)
            ON CONFLICT (subject, issuer) DO UPDATE SET enabled = EXCLUDED.enabled, updated_at = clock_timestamp()
            """, connection, transaction);
        command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(issuer);
        command.Parameters.AddWithValue(enabled);
        await command.ExecuteNonQueryAsync(ct);
        await AuditAsync(connection, transaction, subject, issuer, enabled ? "enabled" : "disabled", ct);
        await transaction.CommitAsync(ct);
        return new(subject, issuer, enabled);
    }

    public async Task<RegisteredOperator?> FindAsync(string subject, string issuer, CancellationToken ct)
    {
        Validate(subject, issuer);
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT enabled FROM operators WHERE subject = $1 AND issuer = $2 FOR SHARE", connection, transaction);
        command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(issuer);
        var enabled = await command.ExecuteScalarAsync(ct);
        await AuditAsync(connection, transaction, subject, issuer, enabled is bool ? "read" : "not_found", ct);
        await transaction.CommitAsync(ct);
        return enabled is bool value ? new(subject, issuer, value) : null;
    }

    private void Validate(string subject, string issuer)
    {
        if (!actor.IsAdministrator) throw new UnauthorizedAccessException();
        if (!ManageOperators.IsValidIdentity(subject, issuer)) throw new ArgumentException("Identidad inválida.");
    }

    private async Task AuditAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string subject, string issuer, string action, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO operator_events(subject, issuer, actor_subject, actor_issuer, action) VALUES ($1, $2, $3, $4, $5)
            """, connection, transaction);
        command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(issuer);
        command.Parameters.AddWithValue(actor.Subject);
        command.Parameters.AddWithValue(actor.Issuer);
        command.Parameters.AddWithValue(action);
        await command.ExecuteNonQueryAsync(ct);
    }
}
