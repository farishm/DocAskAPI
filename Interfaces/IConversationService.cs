using static DocAskAPI.Models.ConversationModel;

namespace DocAskAPI.Interfaces;

public interface IConversationService
{
    Task<ConversationResponse> ChatAsync(string sessionId, string userMessage);
    bool ClearConversationHistory(string sessionId);
    ConversationSummary GetConversationSummary(string sessionId);
    IAsyncEnumerable<string> ChatStreamAsync(
        string sessionId,
        string userMessage,
        CancellationToken ct = default);
}
