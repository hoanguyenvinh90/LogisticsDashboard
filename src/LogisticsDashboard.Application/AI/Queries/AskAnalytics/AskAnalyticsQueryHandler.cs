using LogisticsDashboard.Application.AI.Services;
using MediatR;

namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed class AskAnalyticsQueryHandler(IOpenAIOrchestrator _orchestrator)
    : IRequestHandler<AskAnalyticsQuery, AiAnswerDto>
{
    public Task<AiAnswerDto> Handle(AskAnalyticsQuery request, CancellationToken cancellationToken)
        => _orchestrator.AskAsync(request.Question, cancellationToken);
}
