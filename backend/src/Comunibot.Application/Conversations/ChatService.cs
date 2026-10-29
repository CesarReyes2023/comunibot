namespace Comunibot.Application.Conversations;

public class ChatService
{
    private static readonly string[] MissedCollectionTerms =
    [
        "basura",
        "reciclaje",
        "recolección",
        "recoleccion",
        "recogida",
        "trash",
        "garbage",
        "missed pickup",
        "missed collection",
        "recycling"
    ];

    public string GenerateResponse(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Hola. Este piloto ayuda con reportes de recolección de basura omitida en Queens. ¿Qué ocurrió?";
        }

        if (MissedCollectionTerms.Any(term => message.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            return "Puedo ayudarte a preparar un borrador sobre una recolección omitida en Queens. Comparte solo el barrio, una intersección aproximada, la fecha programada y si era basura o reciclaje. No compartas una dirección completa ni datos personales. Este prototipo no envía reportes a NYC 311 y no confirma plazos; cualquier dato oficial debe verificarse antes de actuar.";
        }

        return "Por ahora, este piloto solo cubre recolecciones de basura o reciclaje omitidas en Queens. ¿Tu consulta trata de ese problema?";
    }
}
