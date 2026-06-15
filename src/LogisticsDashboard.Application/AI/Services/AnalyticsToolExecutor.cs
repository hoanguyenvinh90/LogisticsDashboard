using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace LogisticsDashboard.Application.AI.Services;

public sealed class AnalyticsToolExecutor(ILogisticsDbContext _db)
{
    public async Task<string> QueryAsync(
        string metric,
        string? groupBy = null,
        string? region = null,
        string? carrier = null,
        string? status = null,
        CancellationToken ct = default)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(ct);

        if (region != null)  orders = [.. orders.Where(o => o.Region == region)];
        if (carrier != null) orders = [.. orders.Where(o => o.Carrier == carrier)];
        if (status != null)  orders = [.. orders.Where(o => o.Status == status)];

        if (groupBy == null)
        {
            var value = ComputeMetric(metric, orders);
            return JsonSerializer.Serialize(new { metric, value });
        }

        var grouped = orders
            .GroupBy(o => groupBy switch
            {
                "region"           => o.Region          ?? "Unknown",
                "carrier"          => o.Carrier         ?? "Unknown",
                "product_category" => o.ProductCategory ?? "Unknown",
                "warehouse"        => o.Warehouse       ?? "Unknown",
                "status"           => o.Status          ?? "Unknown",
                "month"            => o.OrderDate.ToString("yyyy-MM"),
                _                  => "Unknown"
            })
            .Select(g => new { group = g.Key, value = ComputeMetric(metric, [.. g]) })
            .OrderByDescending(x => x.value)
            .ToList();

        return JsonSerializer.Serialize(new { metric, group_by = groupBy, data = grouped });
    }

    public async Task<string> ForecastAsync(
        string metric,
        int periods,
        CancellationToken ct = default)
    {
        var dto = await new GetForecastQueryHandler(_db)
            .Handle(new GetForecastQuery(metric, periods), ct);
        return JsonSerializer.Serialize(dto);
    }

    private static decimal ComputeMetric(string metric, IReadOnlyCollection<LogisticsOrder> orders)
        => metric switch
        {
            "total_revenue"       => Math.Round(orders.Sum(o => o.OrderValueUsd ?? 0m), 2),
            "order_count"         => orders.Count,
            "avg_order_value"     => orders.Count > 0 ? Math.Round(orders.Average(o => o.OrderValueUsd ?? 0m), 2) : 0m,
            "delivery_rate"       => orders.Count > 0 ? Math.Round((decimal)orders.Count(o => o.Status == "delivered") / orders.Count, 4) : 0m,
            "avg_days_to_deliver" => ComputeAvgDays(orders),
            _                     => 0m
        };

    private static decimal ComputeAvgDays(IReadOnlyCollection<LogisticsOrder> orders)
    {
        var delivered = orders.Where(o => o.Status == "delivered" && o.DeliveryDate.HasValue).ToList();
        if (delivered.Count == 0) return 0m;
        return Math.Round((decimal)delivered.Average(
            o => (o.DeliveryDate!.Value.ToDateTime(TimeOnly.MinValue)
                  - o.OrderDate.ToDateTime(TimeOnly.MinValue)).TotalDays), 1);
    }
}
