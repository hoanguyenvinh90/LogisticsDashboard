using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed class GetKpiSummaryQueryHandler(ILogisticsDbContext _db)
    : IRequestHandler<GetKpiSummaryQuery, KpiSummaryDto>
{
    public async Task<KpiSummaryDto> Handle(GetKpiSummaryQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        var totalRevenue = orders.Sum(o => o.OrderValueUsd ?? 0m);
        var totalOrders = orders.Count;
        var delivered = orders.Where(o => o.Status == "delivered").ToList();
        var delayed = orders.Where(o => o.Status == "delayed").ToList();
        var onTimeRate = totalOrders > 0 ? (decimal)delivered.Count / totalOrders : 0m;

        var deliveredWithDates = delivered.Where(o => o.DeliveryDate.HasValue).ToList();
        var avgDays = deliveredWithDates.Count > 0
            ? (decimal)deliveredWithDates.Average(o =>
                (o.DeliveryDate!.Value.ToDateTime(TimeOnly.MinValue)
                 - o.OrderDate.ToDateTime(TimeOnly.MinValue)).TotalDays)
            : 0m;

        return new KpiSummaryDto(
            TotalRevenue: Math.Round(totalRevenue, 2),
            TotalOrders: totalOrders,
            DeliveredOrders: delivered.Count,
            DelayedOrders: delayed.Count,
            OnTimeDeliveryRate: Math.Round(onTimeRate, 4),
            AvgDaysToDeliver: Math.Round(avgDays, 1)
        );
    }
}
