namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed record KpiSummaryDto(
    decimal TotalRevenue,
    int TotalOrders,
    int DeliveredOrders,
    int DelayedOrders,
    decimal OnTimeDeliveryRate,
    decimal AvgDaysToDeliver
);
