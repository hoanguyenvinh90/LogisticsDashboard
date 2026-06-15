using System.ComponentModel;
using LogisticsDashboard.Application.AI.Services;
using Microsoft.SemanticKernel;

namespace LogisticsDashboard.Infrastructure.AI.Plugins;

internal sealed class LogisticsPlugin(AnalyticsToolExecutor _executor)
{
    [KernelFunction("analytics_query")]
    [Description("Query the logistics orders database. Returns aggregated metrics optionally grouped by a dimension. " +
                 "Supported metrics: total_revenue, order_count, avg_order_value, delivery_rate, avg_days_to_deliver. " +
                 "Supported group_by values: region, carrier, product_category, warehouse, status, month.")]
    public Task<string> AnalyticsQueryAsync(
        [Description("The metric to compute: total_revenue | order_count | avg_order_value | delivery_rate | avg_days_to_deliver")]
        string metric,
        [Description("Optional dimension to group results by: region | carrier | product_category | warehouse | status | month")]
        string? groupBy = null,
        [Description("Optional filter: region name")]
        string? region = null,
        [Description("Optional filter: carrier name")]
        string? carrier = null,
        [Description("Optional filter: status value (e.g. delivered, delayed, in_transit)")]
        string? status = null,
        CancellationToken cancellationToken = default)
        => _executor.QueryAsync(metric, groupBy, region, carrier, status, cancellationToken);

    [KernelFunction("forecast")]
    [Description("Forecast a metric N months ahead using linear regression on historical monthly data.")]
    public Task<string> ForecastAsync(
        [Description("The metric to forecast: total_revenue | order_count")]
        string metric,
        [Description("Number of months to forecast (1–12)")]
        int periods = 3,
        CancellationToken cancellationToken = default)
        => _executor.ForecastAsync(metric, periods, cancellationToken);
}
