using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record GetForecastQuery(string Metric, int Periods) : IRequest<ForecastDto>;
// Metric: "total_revenue" | "order_count"
// Periods: 1–12
