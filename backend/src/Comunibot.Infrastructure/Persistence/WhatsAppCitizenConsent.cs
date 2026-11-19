using Comunibot.Application.Conversations;
using Comunibot.Domain.Conversations;
using Npgsql;

namespace Comunibot.Infrastructure.Persistence;

// Caller holds the conversation lock; decisions and reply commit with the inbox turn.
internal static class WhatsAppCitizenConsent
{
    internal static async Task<string?> RespondAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid conversationId, Guid inboxId, string content, CancellationToken ct)
    {
        string? state = null;
        await using (var query = new NpgsqlCommand("SELECT state, notice_hash FROM citizen_consent_events WHERE conversation_id=$1 ORDER BY id DESC LIMIT 1", connection, transaction))
        {
            query.Parameters.AddWithValue(conversationId);
            await using var reader = await query.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct) && reader.GetString(1) == CitizenConsentNotice.Hash) state = reader.GetString(0);
        }
        var decision = CitizenConsent.Decide(state, content);
        if (state is null) decision = "offered"; // Acceptance cannot precede the notice.
        if (decision is not null)
        {
            await using var save = new NpgsqlCommand("""
                INSERT INTO citizen_consent_events(conversation_id,inbox_id,notice_version,notice_hash,notice_text,state)
                VALUES ($1,$2,$3,$4,$5,$6)
                """, connection, transaction);
            save.Parameters.AddWithValue(conversationId); save.Parameters.AddWithValue(inboxId);
            save.Parameters.AddWithValue(CitizenConsentNotice.Version); save.Parameters.AddWithValue(CitizenConsentNotice.Hash);
            save.Parameters.AddWithValue(CitizenConsentNotice.Text); save.Parameters.AddWithValue(decision);
            await save.ExecuteNonQueryAsync(ct);
            return decision switch
            {
                "offered" => CitizenConsentNotice.Text,
                "accepted" => "Aceptación de prueba registrada. Envía de nuevo tu consulta para comenzar. Esto no autoriza envíos a instituciones.",
                "declined" => "No continuaremos la captura. El historial y la bandeja técnica no se eliminan automáticamente. Escribe privacidad si deseas revisar el aviso.",
                _ => "Consentimiento revocado. Se detiene la captura futura; esto no elimina registros anteriores. Escribe privacidad para revisar el aviso."
            };
        }
        if (state == "accepted") return null;
        return "La captura está detenida. Escribe privacidad para revisar el aviso y decidir; no se ha autorizado ningún envío.";
    }

    internal static async Task AppendReplyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid conversationId, Guid inboxId, string response, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            WITH reply AS (INSERT INTO messages(conversation_id,role,content) VALUES ($1,'assistant',$2) RETURNING sequence)
            INSERT INTO whatsapp_guided_replies(inbox_id,message_sequence) SELECT $3,sequence FROM reply
            """, connection, transaction);
        command.Parameters.AddWithValue(conversationId); command.Parameters.AddWithValue(response); command.Parameters.AddWithValue(inboxId);
        await command.ExecuteNonQueryAsync(ct);
    }
}
