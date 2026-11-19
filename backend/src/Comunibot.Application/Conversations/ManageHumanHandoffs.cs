using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Conversations;

public sealed class ManageHumanHandoffs(IHumanHandoffs store)
{
    public static bool IsReason(string? reason) => HumanHandoff.IsReason(reason);
    public static bool IsState(string? state) => HumanHandoff.IsState(state);
    public Task<HandoffResult> RequestAsync(Guid id, string reason, CancellationToken ct)
    {
        if (id == Guid.Empty || !HumanHandoff.IsReason(reason)) throw new ArgumentException("Derivación inválida.");
        return store.RequestAsync(id, reason, ct);
    }

    public Task<HandoffResult> TransitionAsync(Guid id, string state, long version, CancellationToken ct)
    {
        if (id == Guid.Empty || !HumanHandoff.IsState(state) || version < 1) throw new ArgumentException("Transición inválida.");
        return store.TransitionAsync(id, state, version, ct);
    }

    public Task<HandoffEntry?> GetAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) throw new ArgumentException("Identificador inválido.");
        return store.GetAsync(id, ct);
    }

    public Task<IReadOnlyList<HandoffEntry>> ListOpenAsync(Guid? after, int limit, CancellationToken ct)
    {
        if (after == Guid.Empty || limit is < 1 or > 100) throw new ArgumentException("Paginación inválida.");
        return store.ListOpenAsync(after, limit, ct);
    }
}
