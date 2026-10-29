using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class DatabaseMigrator(NpgsqlDataSource dataSource)
{
    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var migrationLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(481726001)", connection, transaction);
        await migrationLock.ExecuteNonQueryAsync(cancellationToken);
        foreach (var file in new[] { "001_conversations.sql", "002_audit.sql", "003_whatsapp_inbox.sql", "004_whatsapp_processing.sql", "005_whatsapp_outbox.sql" })
        {
            using var stream = typeof(DatabaseMigrator).Assembly.GetManifestResourceStream(
                $"Comunibot.Infrastructure.Persistence.{file}")!;
            using var reader = new StreamReader(stream);
            await using var command = new NpgsqlCommand(await reader.ReadToEndAsync(cancellationToken), connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
