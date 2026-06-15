using LogisticsDashboard.Application.AI.Queries.AskAnalytics;

namespace LogisticsDashboard.Application.AI.Services;

public interface IOpenAIOrchestrator
{
    Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default);
}
