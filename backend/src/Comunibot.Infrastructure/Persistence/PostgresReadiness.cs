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
                SELECT EXISTS (SELECT 1 FROM schema_migrations WHERE version = 19) AND (SELECT count(*) FROM (SELECT id FROM citizen_submission_offers LIMIT 0) so) = 0 AND (SELECT count(*) FROM (SELECT id FROM citizen_submission_decisions LIMIT 0) sd) = 0 AND (SELECT count(*) FROM (SELECT id FROM citizen_consent_events LIMIT 0) consent) = 0 AND (SELECT count(*) FROM (SELECT inbox_id FROM whatsapp_guided_replies LIMIT 0) gr) = 0 AND (SELECT count(*) FROM (SELECT id FROM community_cases LIMIT 0) cc) = 0 AND (SELECT count(*) FROM (SELECT id FROM community_case_events LIMIT 0) ce) = 0 AND (SELECT count(*) FROM (SELECT id FROM local_draft_review_events LIMIT 0) dr) = 0 AND (SELECT count(*) FROM (SELECT id FROM knowledge_revisions LIMIT 0) kr) = 0 AND (SELECT count(*) FROM (SELECT id FROM knowledge_events LIMIT 0) ke) = 0 AND (SELECT count(*) FROM (SELECT message_sequence FROM message_knowledge LIMIT 0) mk) = 0 AND (SELECT count(*) FROM knowledge_topics WHERE material IN ('basura', 'reciclaje')) = 2 AND (SELECT count(*) FROM knowledge_topics WHERE material LIKE 'faq-%') = 50
                    AND (SELECT count(*) FROM (SELECT conversation_id FROM collection_intakes LIMIT 0) ci) = 0
                    AND (SELECT count(*) FROM (SELECT conversation_id FROM human_handoffs LIMIT 0) hh) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM human_handoff_events LIMIT 0) he) = 0
                    AND (SELECT count(*) FROM (SELECT username FROM local_accounts LIMIT 0) la) = 0
                    AND (SELECT count(*) FROM (SELECT status FROM whatsapp_delivery_events LIMIT 0) de) = 0
                    AND (SELECT count(*) FROM (SELECT id, assigned_subject, assigned_issuer FROM conversations LIMIT 0) c) = 0
                    AND (SELECT count(*) FROM (SELECT sequence FROM messages LIMIT 0) m) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM audit_events LIMIT 0) a) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_inbox LIMIT 0) w) = 0
                    AND (SELECT count(*) FROM (SELECT conversation_id FROM whatsapp_conversations LIMIT 0) wc) = 0
                    AND (SELECT count(*) FROM (SELECT inbox_id FROM whatsapp_processing_events LIMIT 0) we) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_outbox LIMIT 0) wo) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM whatsapp_outbox_events LIMIT 0) oe) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM conversation_assignment_events LIMIT 0) ca) = 0
                    AND (SELECT count(*) FROM (SELECT subject FROM operators LIMIT 0) op) = 0
                    AND (SELECT count(*) FROM (SELECT id FROM operator_events LIMIT 0) oe2) = 0
                    AND (SELECT count(*) FROM (SELECT attempt_id FROM whatsapp_dispatch_attempts LIMIT 0) wd) = 0
                """);
            command.CommandTimeout = 3;
            return await command.ExecuteScalarAsync(timeout.Token) is true;
        }
        catch (NpgsqlException) { return false; }
        catch (TimeoutException) { return false; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }
}
