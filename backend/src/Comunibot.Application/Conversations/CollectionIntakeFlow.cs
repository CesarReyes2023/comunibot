using Comunibot.Domain.Conversations;
using Comunibot.Application.Knowledge;

namespace Comunibot.Application.Conversations;

public sealed record CollectionTurn(CollectionIntake State, string Response, Guid? EvidenceId = null, string? HandoffReason = null);

public static class CollectionIntakeFlow
{
    public static CollectionTurn Advance(CollectionIntake current, string message, DateOnly today, KnowledgeEntry? evidence = null)
    {
        if (HumanHandoff.IsRequest(message))
            return new(current, "Tu solicitud queda registrada en la cola de atención humana. " +
                "Los datos de captura se conservan. Esto no inicia una conversación en vivo ni confirma un tiempo de respuesta. " +
                "No se ha enviado ninguna solicitud a una institución.", HandoffReason: "citizen_request");
        if (CollectionIntake.IsSubmissionRequest(message))
            return new(current, "No se ha registrado una autorización ni enviado una solicitud. " +
                "Este piloto todavía no dispone de un flujo de autorización ciudadana verificable sobre el borrador exacto y su destinatario. " +
                "La confirmación de datos y la revisión del operador no sustituyen esa autorización. " +
                "Tus datos de captura se conservan; puedes continuar el paso pendiente o escribir reiniciar para corregirlos.");
        var communityTurn = CommunityQuestions.TryAnswer(current, message, today, evidence);
        if (communityTurn is not null) return communityTurn;
        var state = current.Advance(message, today);
        if (evidence?.State != "approved" || evidence.Document.Material != state.Material || evidence.Document.ReviewBy < today)
            evidence = null;
        var facts = $"Tipo: {state.Material}. Barrio: {state.Neighborhood}, Queens. Intersección aproximada: {state.Intersection}. Fecha programada indicada: {state.ScheduledDate}.";
        var response = state.Step switch
        {
            "issue" or "material" => "Soy el asistente automatizado de Comunibot. Este piloto prepara borradores de recolección omitida en Queens. ¿Fue basura o reciclaje? Indica uno de los dos. No compartas nombres, teléfonos ni dirección completa. No enviamos solicitudes ni confirmamos plazos. Puedes escribir persona para solicitar atención humana o temas para consultar vivienda, salud, empleo y otros servicios.",
            "borough" => $"Registré {state.Material}. Para seguir, confirma el distrito escribiendo Queens. Este piloto no cubre otros distritos. Escribe reiniciar para corregir el tipo de residuo.",
            "neighborhood" => "¿En qué barrio de Queens ocurrió? Indica solo el barrio, entre 2 y 120 caracteres. No incluyas tu dirección completa.",
            "intersection" => "¿Cuál es la intersección aproximada? Indica las dos calles, entre 2 y 120 caracteres, sin número de vivienda ni datos personales.",
            "date" => "¿Para qué fecha estaba programada la recolección omitida? Usa AAAA-MM-DD, por ejemplo 2026-01-15. Debe ser una fecha válida que no esté en el futuro.",
            "review" => $"Revisa los datos: {facts}\nEscribe confirmar para preparar el borrador, o reiniciar para corregirlos. Confirmar estos datos no autoriza ningún envío.",
            "ready" => $"RESUMEN PARA TI\nRegistraste una recolección de {state.Material} omitida en {state.Neighborhood}, Queens, para el {state.ScheduledDate}. El siguiente paso es que un operador revise los datos y valide el procedimiento y destinatario oficial.\n\nBORRADOR PARA REVISIÓN\nDestinatario: pendiente de validación.\nAsunto: solicitud de revisión de recolección omitida en Queens.\nPor medio de la presente comunico la siguiente situación, según los datos proporcionados: {facts}\nSolicito que se revise lo ocurrido y se informe el procedimiento aplicable para atenderlo.\n\nNo enviado. Sin fundamentos legales, contactos ni plazos verificados. No se ha presentado una solicitud a NYC 311. Escribe reiniciar si necesitas corregir los datos.",
            _ => throw new InvalidOperationException("Estado de recopilación no reconocido.")
        };
        if (current.Step == "issue" && state.Step != "issue")
            response = "Soy el asistente automatizado de Comunibot. Prepararemos un borrador sin enviarlo. No compartas datos personales. " + response;
        if (state.Step == "ready" && evidence is not null)
        {
            var source = evidence.Document;
            var citation = $"Fuente revisada: {source.Title}\n{source.SourceUrl}\nRevisión: {evidence.Id}";
            response = $"RESUMEN PARA TI\nRegistraste una recolección de {state.Material} omitida en {state.Neighborhood}, Queens, para el {state.ScheduledDate}.\nOrientación aprobada: {source.Guidance}\n\nBORRADOR PARA REVISIÓN\nDestinatario validado por el revisor: {source.Recipient}\nCanal de contacto: {source.ContactUrl}\nAsunto: solicitud de revisión de recolección omitida en Queens.\nPor medio de la presente comunico la siguiente situación, según los datos proporcionados: {facts}\nSolicito que se revise lo ocurrido y se informe el procedimiento aplicable para atenderlo.\n\n{citation}\nLa fuente respalda la orientación y el destinatario, no verifica los hechos declarados.\nNo enviado. No es asesoría legal ni confirma elegibilidad o plazos. No se ha presentado una solicitud a NYC 311. Se requiere revisión y autorización ciudadana antes de cualquier envío. Escribe reiniciar para corregir los datos.";
        }
        if (state.Step == "ready" && evidence is null)
            response += "\nLa conversación queda en la cola de revisión humana por falta de evidencia aprobada. No es asesoría legal.";
        return new(state, response, state.Step == "ready" ? evidence?.Id : null, state.Step == "ready" && evidence is null ? "missing_evidence" : null);
    }
}
