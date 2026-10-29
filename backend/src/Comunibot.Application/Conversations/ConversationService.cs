using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Conversations;

public record ConversationReply(Guid ConversationId, string Response);

public sealed class ConversationService(IConversationStore store, ChatService chat)
{
    public const int MaxMessageLength = ChatMessage.MaxLength;

    public async Task<ConversationReply?> SendAsync(string? message, Guid? conversationId, CancellationToken cancellationToken)
    {
        var chatMessage = new ChatMessage(message);
        if (conversationId == Guid.Empty)
            throw new ArgumentException("El identificador de conversación no puede estar vacío.", nameof(conversationId));
        var id = conversationId ?? Guid.NewGuid();
        var content = chatMessage.Content;
        var response = chat.GenerateResponse(content);
        var saved = await store.AppendExchangeAsync(id, conversationId is null, content, response, cancellationToken);
        return saved ? new ConversationReply(id, response) : null;
    }
}
