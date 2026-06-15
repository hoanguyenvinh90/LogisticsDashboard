using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record GetChartDataQuery(string ChartType) : IRequest<ChartDataDto>;
