namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record ChartDataDto(
    string ChartType,
    IReadOnlyList<ChartDataPoint> Data
);
