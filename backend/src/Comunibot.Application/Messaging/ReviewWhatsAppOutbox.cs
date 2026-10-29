using Comunibot.Domain.Messaging;

namespace Comunibot.Application.Messaging;

public sealed class ReviewWhatsAppOutbox(IWhatsAppOutbox store)
{
    public const string Acknowledgement = "Hola, soy el asistente automatizado de Comunibot. Recibimos tu mensaje. Este piloto cubre recolecciones de basura y reciclaje omitidas en Queens. No hemos enviado ninguna solicitud a NYC 311 ni confirmado plazos. Evita compartir datos personales.";

    public Task<OutboxResult> PrepareAsync(Guid inboxId, CancellationToken ct)
    {
        RequireId(inboxId);
        return store.PrepareAsync(inboxId, Acknowledgement, ct);
    }

    public Task<OutboxEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        RequireId(id);
        return store.GetAsync(id, ct);
    }

    public Task<OutboxResult> ReviewAsync(Guid id, bool approve, CancellationToken ct)
    {
        RequireId(id);
        return store.ReviewAsync(id, current => OutboxReview.Decide(current, approve), ct);
    }

    private static void RequireId(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException("El identificador no puede estar vacío.", nameof(id));
    }
}
