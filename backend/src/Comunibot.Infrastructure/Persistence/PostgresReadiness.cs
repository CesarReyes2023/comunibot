using Comunibot.Application.Health;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

public sealed class PostgresReadiness(NpgsqlDataSource dataSource) : IDatabaseReadiness
{
    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            // Checks connectivity, migration and access to the tables used by the pilot.
            await using var command = dataSource.CreateCommand("""
                SELECT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 5)
                    AND (SELECT count(*) FROM (SELECT id FROM conversations LIMIT 0) c) = 0
                    AND (SELECT count(*) FROM (SELECT sequence FROM messages LIMIT 0) m) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM audit_events LIMIT 0) a) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_inbox LIMIT 0) w) = 0
                    AND (SELECT count(*) FROM (SELECT conversation_id FROM whatsapp_conversations LIMIT 0) wc) = 0
                    AND (SELECT count(*) FROM (SELECT inbox_id FROM whatsapp_processing_events LIMIT 0) we) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_outbox LIMIT 0) wo) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_outbox_events LIMIT 0) oe) = 0
                """);
            command.CommandTimeout = 3;
            return await command.ExecuteScalarAsync(timeout.Token) is true;
        }
        catch (NpgsqlException) { return false; }
        catch (TimeoutException) { return false; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }
}
