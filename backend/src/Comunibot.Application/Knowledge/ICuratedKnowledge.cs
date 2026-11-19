using Comunibot.Domain.Knowledge;

namespace Comunibot.Application.Knowledge;

// Immutable, reviewed guidance scoped to a collection material or community question.
public sealed record KnowledgeDraft(string Material, string Title, string SourceUrl, string Guidance,
    string Recipient, string ContactUrl, DateOnly ReviewBy)
{
    public bool IsValid() => KnowledgeRules.IsMaterial(Material) && KnowledgeRules.IsText(Title, 120)
        && KnowledgeRules.IsUrl(SourceUrl) && KnowledgeRules.IsText(Guidance, 600)
        && KnowledgeRules.IsText(Recipient, 120) && KnowledgeRules.IsUrl(ContactUrl)
        && ReviewBy != default;
}

public sealed record KnowledgeEntry(Guid Id, KnowledgeDraft Document, string State, long Version);
public enum KnowledgeResultKind { Success, NotFound, Conflict }
public sealed record KnowledgeResult(KnowledgeResultKind Kind, KnowledgeEntry? Entry = null);

public interface ICuratedKnowledge
{
    Task<KnowledgeEntry> CreateAsync(KnowledgeDraft document, CancellationToken ct);
    Task<KnowledgeEntry?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeEntry>> ListAsync(Guid? after, int limit, CancellationToken ct);
    Task<KnowledgeResult> ReviewAsync(Guid id, string state, long version, CancellationToken ct);
}
