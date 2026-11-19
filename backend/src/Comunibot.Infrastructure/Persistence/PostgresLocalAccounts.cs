using System.Security.Cryptography;
using Comunibot.Application.Security;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresLocalAccounts(NpgsqlDataSource source) : ILocalAccounts
{
    private const int Iterations = 600000;
    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);

    public async Task CreateAdministratorAsync(string username, string password, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();
        if (username.Length is < 1 or > 64 || username.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')
            || password.Length is < 8 or > 128) throw new ArgumentException("Credenciales locales inválidas.");
        var salt = RandomNumberGenerator.GetBytes(32);
        var subject = "local-account-" + Guid.NewGuid().ToString("N");
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("""
            WITH created AS (
                INSERT INTO local_accounts(username, subject, password_hash, salt, iterations, role)
                VALUES ($1, $2, $3, $4, 600000, 'Administrator') RETURNING subject
            )
            INSERT INTO local_account_events(subject, action) SELECT subject, 'created' FROM created
            """, connection, transaction);
        command.Parameters.AddWithValue(username); command.Parameters.AddWithValue(subject);
        command.Parameters.AddWithValue(Hash(password, salt)); command.Parameters.AddWithValue(salt);
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<LocalAccount?> AuthenticateAsync(string username, string password, CancellationToken ct)
    {
        if (username.Length > 64 || password.Length is < 1 or > 128) return null;
        username = username.Trim().ToLowerInvariant();
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        string subject, role;
        byte[] hash, salt;
        bool available;
        await using (var select = new NpgsqlCommand("""
            SELECT subject, role, password_hash, salt, enabled AND (locked_until IS NULL OR locked_until <= clock_timestamp())
            FROM local_accounts WHERE username = $1 FOR UPDATE
            """, connection, transaction))
        {
            select.Parameters.AddWithValue(username);
            await using var reader = await select.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
            {
                _ = Hash(password, new byte[32]);
                return null;
            }
            subject = reader.GetString(0); role = reader.GetString(1);
            hash = reader.GetFieldValue<byte[]>(2); salt = reader.GetFieldValue<byte[]>(3);
            available = reader.GetBoolean(4);
        }
        var valid = CryptographicOperations.FixedTimeEquals(hash, Hash(password, salt)) && available;
        await using var update = new NpgsqlCommand("""
            UPDATE local_accounts SET
                failures = CASE WHEN $2 THEN 0 WHEN locked_until > clock_timestamp() THEN failures ELSE (failures % 5) + 1 END,
                locked_until = CASE WHEN $2 THEN NULL WHEN locked_until > clock_timestamp() THEN locked_until
                    WHEN (failures % 5) + 1 >= 5 THEN clock_timestamp() + interval '15 minutes' ELSE NULL END
            WHERE username = $1
            """, connection, transaction);
        update.Parameters.AddWithValue(username); update.Parameters.AddWithValue(valid);
        await update.ExecuteNonQueryAsync(ct);
        await using var audit = new NpgsqlCommand("INSERT INTO local_account_events(subject, action) VALUES ($1, $2)", connection, transaction);
        audit.Parameters.AddWithValue(subject); audit.Parameters.AddWithValue(valid ? "login" : "denied");
        await audit.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        return valid ? new(subject, role) : null;
    }

    public async Task<bool> IsEnabledAsync(string subject, CancellationToken ct)
    {
        await using var query = source.CreateCommand("SELECT enabled FROM local_accounts WHERE subject = $1");
        query.Parameters.AddWithValue(subject);
        return await query.ExecuteScalarAsync(ct) is true;
    }
}
