using System.Security.Cryptography;
using System.Text;
using Comunibot.Application.Conversations;
using Comunibot.Domain.Conversations;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

// Conversation lock held by the inbox consumer. Prepares local responses, never dispatches.
internal static class WhatsAppSubmissionAuthorization
{
    internal static async Task<string?> RespondAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid conversationId, Guid inboxId, string content, CancellationToken ct)
    {
        var decision = SubmissionAuthorization.Parse(content);
        if (decision is not null)
            return await DecideAsync(connection, transaction, conversationId, inboxId, decision, ct);
        if (!content.Trim().Equals("autorizar borrador", StringComparison.OrdinalIgnoreCase)) return null;
        var draft = await ReadDraftAsync(connection, transaction, conversationId, ct);
        if (draft is null || !draft.Current || !draft.EvidenceAvailable || !draft.Reviewed)
            return "No hay un borrador actual con fuente vigente y revisión local aprobada. Solicita revisión del operador; no se registra autorización ni envío.";
        var consentId = await ConsentAsync(connection, transaction, conversationId, ct);
        if (consentId is null) return "No hay aceptación de datos vigente. Escribe privacidad. No se registra autorización.";
        var id = Guid.NewGuid();
        await using var save = new NpgsqlCommand("""
            INSERT INTO citizen_submission_offers(id,conversation_id,inbox_id,message_sequence,content_hash,evidence_id,consent_event_id)
            VALUES ($1,$2,$3,$4,$5,$6,$7)
            """, connection, transaction);
        save.Parameters.AddWithValue(id); save.Parameters.AddWithValue(conversationId); save.Parameters.AddWithValue(inboxId);
        save.Parameters.AddWithValue(draft.Sequence); save.Parameters.AddWithValue(draft.Hash);
        save.Parameters.AddWithValue(draft.EvidenceId); save.Parameters.AddWithValue(consentId.Value);
        await save.ExecuteNonQueryAsync(ct);
        return $"REVISIÓN CIUDADANA — PRUEBA LOCAL\n{draft.Content}\n\nReferencia: {id:D}\nPara autorizar exclusivamente este texto y destinatario escribe AUTORIZO ENVIO {id:D}. Para rechazar: RECHAZO ENVIO {id:D}. " +
            "El registro es una prueba del canal; no habilita transporte ni presenta solicitudes. Cualquier cambio exige una revisión nueva.";
    }

    private static async Task<string> DecideAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid conversationId, Guid inboxId, SubmissionDecision decision, CancellationToken ct)
    {
        long sequence, consentId, previewSequence;
        Guid evidenceId;
        string hash, state;
        await using (var query = new NpgsqlCommand("""
            SELECT o.message_sequence,o.content_hash,o.evidence_id,o.consent_event_id,r.message_sequence,
                COALESCE((SELECT decision FROM citizen_submission_decisions WHERE offer_id=o.id ORDER BY id DESC LIMIT 1),'pending')
            FROM citizen_submission_offers o JOIN whatsapp_guided_replies r ON r.inbox_id=o.inbox_id
            WHERE o.id=$1 AND o.conversation_id=$2
            """, connection, transaction))
        {
            query.Parameters.AddWithValue(decision.OfferId); query.Parameters.AddWithValue(conversationId);
            await using var reader = await query.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return "Referencia no disponible para esta conversación. No se registra autorización ni envío.";
            sequence=reader.GetInt64(0); hash=reader.GetString(1); evidenceId=reader.GetGuid(2);
            consentId=reader.GetInt64(3); previewSequence=reader.GetInt64(4); state=reader.GetString(5);
        }
        if (!SubmissionAuthorization.CanTransition(state, decision.Decision))
            return "La decisión ya fue registrada o no admite esa transición. No se realiza ningún envío.";
        if (decision.Decision == "approved")
        {
            var draft = await ReadDraftAsync(connection, transaction, conversationId, ct);
            await using var latest = new NpgsqlCommand("SELECT max(sequence) FROM messages WHERE conversation_id=$1",connection,transaction);
            latest.Parameters.AddWithValue(conversationId);
            if (draft is null || draft.Sequence!=sequence || draft.Hash!=hash || draft.EvidenceId!=evidenceId
                || !draft.EvidenceAvailable || !draft.Reviewed
                || await ConsentAsync(connection,transaction,conversationId,ct)!=consentId
                || (long)(await latest.ExecuteScalarAsync(ct))! != previewSequence)
                return "El contexto, consentimiento, revisión o fuente cambió. Debes preparar y revisar un nuevo borrador. No se registra autorización ni envío.";
        }
        await using var save = new NpgsqlCommand("INSERT INTO citizen_submission_decisions(offer_id,inbox_id,decision) VALUES ($1,$2,$3)",connection,transaction);
        save.Parameters.AddWithValue(decision.OfferId); save.Parameters.AddWithValue(inboxId); save.Parameters.AddWithValue(decision.Decision);
        await save.ExecuteNonQueryAsync(ct);
        return decision.Decision switch
        {
            "approved" => $"Autorización de prueba registrada para {decision.OfferId:D}. No se ha enviado ninguna solicitud. Para revocar: REVOCO ENVIO {decision.OfferId:D}.",
            "rejected" => "Borrador rechazado. No se envía ninguna solicitud.",
            _ => "Autorización revocada. Se conserva el registro histórico. No se envía ninguna solicitud."
        };
    }

    private static async Task<long?> ConsentAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,Guid id,CancellationToken ct)
    {
        await using var query=new NpgsqlCommand("SELECT id,state,notice_hash FROM citizen_consent_events WHERE conversation_id=$1 ORDER BY id DESC LIMIT 1",connection,transaction);
        query.Parameters.AddWithValue(id);
        await using var reader=await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) && reader.GetString(1)=="accepted" && reader.GetString(2)==CitizenConsentNotice.Hash ? reader.GetInt64(0) : null;
    }

    private sealed record Draft(long Sequence,string Content,string Hash,Guid EvidenceId,bool Current,bool EvidenceAvailable,bool Reviewed);
    private static async Task<Draft?> ReadDraftAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,Guid id,CancellationToken ct)
    {
        await using var topic=new NpgsqlCommand("""
            SELECT k.material FROM messages m JOIN message_knowledge mk ON mk.message_sequence=m.sequence
            JOIN knowledge_revisions k ON k.id=mk.revision_id
            WHERE m.conversation_id=$1 AND k.material IN ('basura','reciclaje') ORDER BY m.sequence DESC LIMIT 1
            """,connection,transaction);
        topic.Parameters.AddWithValue(id);
        if(await topic.ExecuteScalarAsync(ct) is not string material) return null;
        await PostgresCuratedKnowledge.LockTopicAsync(connection,transaction,material,true,ct);
        await using var query=new NpgsqlCommand("""
            SELECT m.sequence,m.content,k.id,
                NOT EXISTS(SELECT 1 FROM messages newer WHERE newer.conversation_id=m.conversation_id AND newer.sequence>m.sequence),
                k.state='approved' AND k.review_by >= $2,
                COALESCE(e.decision='approved',false),e.content_hash
            FROM messages m JOIN message_knowledge mk ON mk.message_sequence=m.sequence
            JOIN knowledge_revisions k ON k.id=mk.revision_id
            LEFT JOIN LATERAL (SELECT decision,content_hash FROM local_draft_review_events WHERE message_sequence=m.sequence ORDER BY version DESC LIMIT 1) e ON true
            WHERE m.conversation_id=$1 AND k.material IN ('basura','reciclaje') ORDER BY m.sequence DESC LIMIT 1
            """,connection,transaction);
        query.Parameters.AddWithValue(id);query.Parameters.AddWithValue(DateOnly.FromDateTime(DateTime.UtcNow));
        await using var reader=await query.ExecuteReaderAsync(ct);
        if(!await reader.ReadAsync(ct))return null;
        var content=reader.GetString(1);
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        return new(reader.GetInt64(0),content,hash,reader.GetGuid(2),reader.GetBoolean(3),reader.GetBoolean(4),
            reader.GetBoolean(5) && !reader.IsDBNull(6) && reader.GetString(6)==hash);
    }
}
