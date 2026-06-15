using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed class GetChartDataQueryHandler(ILogisticsDbContext _db)
    : IRequestHandler<GetChartDataQuery, ChartDataDto>
{
    public async Task<ChartDataDto> Handle(GetChartDataQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        IReadOnlyList<ChartDataPoint> data = request.ChartType switch
        {
            "revenue_by_region" => orders
                .GroupBy(o => o.Region ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value).ToList(),

            "orders_by_carrier" => orders
                .GroupBy(o => o.Carrier ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value).ToList(),

            "revenue_by_month" => orders
                .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderBy(p => p.Label).ToList(),

            "status_breakdown" => orders
                .GroupBy(o => o.Status ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value).ToList(),

            "revenue_by_category" => orders
                .GroupBy(o => o.ProductCategory ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value).ToList(),

            _ => throw new ArgumentException($"Unknown chart type: {request.ChartType}", nameof(request))
        };

        return new ChartDataDto(request.ChartType, data);
    }
}
