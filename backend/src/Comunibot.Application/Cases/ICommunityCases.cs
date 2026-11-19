using Comunibot.Domain.Cases;

namespace Comunibot.Application.Cases;

public sealed record CaseSnapshot(string Material, string Neighborhood, string Intersection, string ScheduledDate);
public sealed record CommunityCase(Guid Id, Guid ConversationId, CaseSnapshot Snapshot, string State,
    string? Outcome, DateTimeOffset? FollowUpAt, long Version, DateTime UpdatedAt);
public sealed record CaseQueueEntry(Guid Id, Guid ConversationId, string State, DateTimeOffset? FollowUpAt, long Version);
public sealed record CaseEvent(long Id, string Action, string State, string? Outcome, DateTimeOffset? FollowUpAt,
    long Version, DateTime CreatedAt);
public sealed record CaseUpdate(string State, string? Outcome, DateTimeOffset? FollowUpAt, long Version)
{
    public bool IsValid() => Version > 0 && CaseLifecycle.IsValidUpdate(State, Outcome, FollowUpAt);
}
public enum CaseResultKind { Success, NotFound, Conflict }
public sealed record CaseResult(CaseResultKind Kind, CommunityCase? Entry = null);

public interface ICommunityCases
{
    Task<CaseResult> CreateAsync(Guid conversationId, CancellationToken ct);
    Task<CommunityCase?> GetAsync(Guid conversationId, CancellationToken ct);
    Task<CaseResult> UpdateAsync(Guid conversationId, CaseUpdate input, CancellationToken ct);
    Task<IReadOnlyList<CaseQueueEntry>> ListAsync(Guid? after, int limit, bool dueOnly, CancellationToken ct);
    Task<IReadOnlyList<CaseEvent>?> HistoryAsync(Guid conversationId, long after, int limit, CancellationToken ct);
}
