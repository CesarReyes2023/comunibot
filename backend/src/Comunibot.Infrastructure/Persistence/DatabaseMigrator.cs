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
        foreach (var file in new[] { "001_conversations.sql", "002_audit.sql", "003_whatsapp_inbox.sql", "004_whatsapp_processing.sql", "005_whatsapp_outbox.sql", "006_conversation_assignments.sql", "007_operator_directory.sql", "008_whatsapp_dispatch.sql", "009_whatsapp_delivery.sql", "010_local_accounts.sql", "011_human_handoffs.sql", "012_collection_intake.sql", "013_curated_knowledge.sql", "014_local_draft_reviews.sql", "015_community_cases.sql", "016_whatsapp_guided_replies.sql", "017_community_questions.sql", "018_citizen_consent.sql", "019_submission_authorization.sql" })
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
