namespace Comunibot.Application.Conversations;

public interface IConversationAssignments
{
    // Administrator-only; null identity removes assignment. Both identity fields must be present together.
    Task<bool> SetAsync(Guid conversationId, string? subject, string? issuer, CancellationToken cancellationToken);
}
