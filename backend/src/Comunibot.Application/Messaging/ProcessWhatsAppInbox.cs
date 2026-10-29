using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Messaging;

public sealed class ProcessWhatsAppInbox(IWhatsAppProcessingStore store)
{
    public Task<bool> ExecuteAsync(CancellationToken cancellationToken)
        => store.ProcessNextAsync(Prepare, cancellationToken);

    private static WhatsAppMessageDecision Prepare(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new(null, "empty_text");
        if (text.Length > ChatMessage.MaxLength) return new(null, "text_too_long");
        return new(new ChatMessage(text).Content, null);
    }
}
