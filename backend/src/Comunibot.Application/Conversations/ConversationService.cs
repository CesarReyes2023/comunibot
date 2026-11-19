using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Conversations;

public record ConversationReply(Guid ConversationId, string Response);

public sealed class ConversationService(IConversationStore store)
{
    public const int MaxMessageLength = ChatMessage.MaxLength;

    public async Task<ConversationReply?> SendAsync(string? message, Guid? conversationId, CancellationToken cancellationToken)
    {
        var chatMessage = new ChatMessage(message);
        if (conversationId == Guid.Empty)
            throw new ArgumentException("El identificador de conversación no puede estar vacío.", nameof(conversationId));
        var id = conversationId ?? Guid.NewGuid();
        var content = chatMessage.Content;
        return await store.AppendGuidedExchangeAsync(id, conversationId is null, content,
            (state, evidence) => CollectionIntakeFlow.Advance(state, content, DateOnly.FromDateTime(DateTime.UtcNow), evidence), cancellationToken);
    }
}
