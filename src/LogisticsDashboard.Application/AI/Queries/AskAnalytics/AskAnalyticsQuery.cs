using MediatR;

namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed record AskAnalyticsQuery(string Question) : IRequest<AiAnswerDto>;
