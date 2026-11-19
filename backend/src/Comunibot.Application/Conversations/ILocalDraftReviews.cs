using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Conversations;

public sealed record LocalDraftReview(long MessageSequence, string Content, string ContentHash,
    Guid EvidenceId, string State, long Version, bool IsCurrent, bool EvidenceAvailable)
{
    public bool CanSend => false;
    public bool ApprovalEffective => State == "approved" && IsCurrent && EvidenceAvailable;
    public string ApprovalScope => "local_operator_test";
}
public enum DraftReviewResultKind { Success, NotFound, Conflict }
public sealed record DraftReviewResult(DraftReviewResultKind Kind, LocalDraftReview? Review = null);

public interface ILocalDraftReviews
{
    Task<LocalDraftReview?> GetAsync(Guid conversationId, CancellationToken ct);
    Task<DraftReviewResult> DecideAsync(Guid conversationId, long messageSequence, string contentHash,
        long version, string decision, CancellationToken ct);
}

public static class LocalDraftReviewInput
{
    public static bool IsValid(long sequence, string? hash, long version, string? decision) =>
        sequence > 0 && version >= 0 && hash is { Length: 64 } && hash.All(Uri.IsHexDigit)
        && DraftReview.IsDecision(decision);
}
