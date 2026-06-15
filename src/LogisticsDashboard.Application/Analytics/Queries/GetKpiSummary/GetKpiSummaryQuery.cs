using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed record GetKpiSummaryQuery : IRequest<KpiSummaryDto>;
