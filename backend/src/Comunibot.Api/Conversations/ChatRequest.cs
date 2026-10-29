namespace Comunibot.Api.Conversations;

public record ChatRequest(string? Message, Guid? ConversationId = null);
