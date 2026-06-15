namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record ForecastDto(
    string Metric,
    IReadOnlyList<ForecastPoint> HistoricalPoints,
    IReadOnlyList<ForecastPoint> ForecastPoints,
    string Methodology
);
