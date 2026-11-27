using DocAskAPI.Services;

namespace DocAskAPI.Interfaces;

public interface IAgentService
{
    const int MaxToolCalls = 8;

    IAsyncEnumerable<AgentService.AgentEvent> RunAsync(
        IEnumerable<AgentService.AgentMessage> history,
        CancellationToken ct = default);
}
