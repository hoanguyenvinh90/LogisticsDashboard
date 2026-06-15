using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed class GetForecastQueryHandler(ILogisticsDbContext _db)
    : IRequestHandler<GetForecastQuery, ForecastDto>
{
    public async Task<ForecastDto> Handle(GetForecastQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        var monthly = orders
            .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
            .Select(g => new
            {
                Month = g.Key,
                Value = request.Metric == "order_count"
                    ? (decimal)g.Count()
                    : g.Sum(o => o.OrderValueUsd ?? 0m)
            })
            .OrderBy(m => m.Month)
            .ToList();

        var historicalData = monthly
            .Select(m => new ForecastPoint(m.Month, Math.Round(m.Value, 2)))
            .ToList();

        int n = monthly.Count;
        double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
        for (int i = 0; i < n; i++)
        {
            sumX += i;
            sumY += (double)monthly[i].Value;
            sumXY += i * (double)monthly[i].Value;
            sumX2 += i * i;
        }

        double denom = n * sumX2 - sumX * sumX;
        double slope = denom == 0 ? 0 : (n * sumXY - sumX * sumY) / denom;
        double intercept = (sumY - slope * sumX) / n;

        var lastMonth = DateOnly.ParseExact(monthly[n - 1].Month, "yyyy-MM", null);
        var forecastPoints = new List<ForecastPoint>(request.Periods);

        for (int k = 1; k <= request.Periods; k++)
        {
            double predicted = intercept + slope * (n - 1 + k);
            var month = lastMonth.AddMonths(k);
            forecastPoints.Add(new ForecastPoint(
                month.ToString("yyyy-MM"),
                Math.Round(Math.Max(0m, (decimal)predicted), 2)));
        }

        var methodology = $"Linear regression (least-squares) on {n} monthly data points. " +
                          $"Slope: {slope:F2} per month. Forecast horizon: {request.Periods} month(s).";

        return new ForecastDto(request.Metric, historicalData, forecastPoints, methodology);
    }
}
