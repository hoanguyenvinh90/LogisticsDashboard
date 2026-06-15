using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;
using Xunit;

namespace LogisticsDashboard.Application.Tests.Analytics;

public sealed class GetForecastQueryHandlerTests
{
    private static LogisticsOrder Order(
        string orderId,
        DateOnly orderDate,
        decimal orderValue = 100m) => new()
    {
        ClientId = "C1",
        OrderId = orderId,
        OrderDate = orderDate,
        OrderValueUsd = orderValue,
    };

    [Fact]
    public async Task ForecastPoints_CountMatchesRequestedPeriods()
    {
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 1)),
            Order("O2", new DateOnly(2025, 2, 1)),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("total_revenue", 3), CancellationToken.None);

        result.ForecastPoints.Should().HaveCount(3);
    }

    [Fact]
    public async Task HistoricalPoints_ContainsOneEntryPerMonth()
    {
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 1)),
            Order("O2", new DateOnly(2025, 1, 15)),   // same month as O1
            Order("O3", new DateOnly(2025, 2, 1)),
            Order("O4", new DateOnly(2025, 3, 1)),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("total_revenue", 1), CancellationToken.None);

        result.HistoricalPoints.Should().HaveCount(3);
    }

    [Fact]
    public async Task LinearTrend_ForecastApproximatesExpected()
    {
        // Perfect +100/month series: slope=100, intercept=100
        // April forecast (k=1): 100 + 100×(2+1) = 400
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 1), orderValue: 100m),
            Order("O2", new DateOnly(2025, 2, 1), orderValue: 200m),
            Order("O3", new DateOnly(2025, 3, 1), orderValue: 300m),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("total_revenue", 1), CancellationToken.None);

        result.ForecastPoints[0].Value.Should().BeInRange(350m, 450m);
    }

    [Fact]
    public async Task Methodology_IsPopulated()
    {
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 1)),
            Order("O2", new DateOnly(2025, 2, 1)),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("total_revenue", 1), CancellationToken.None);

        result.Methodology.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task OrderCountMetric_UsesCountNotRevenue()
    {
        // 2 orders in Jan, 3 in Feb — OrderValueUsd is intentionally large to catch revenue leakage
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 5),  orderValue: 999m),
            Order("O2", new DateOnly(2025, 1, 15), orderValue: 999m),
            Order("O3", new DateOnly(2025, 2, 5),  orderValue: 999m),
            Order("O4", new DateOnly(2025, 2, 15), orderValue: 999m),
            Order("O5", new DateOnly(2025, 2, 25), orderValue: 999m),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("order_count", 1), CancellationToken.None);

        result.HistoricalPoints[0].Value.Should().Be(2m);
        result.HistoricalPoints[1].Value.Should().Be(3m);
    }

    [Fact]
    public async Task ForecastValues_AreNonNegative()
    {
        // Decreasing series: slope = -100, April forecast = 0, May onward < 0 → clamped to 0
        var db = DbContextFactory.Create([
            Order("O1", new DateOnly(2025, 1, 1), orderValue: 300m),
            Order("O2", new DateOnly(2025, 2, 1), orderValue: 200m),
            Order("O3", new DateOnly(2025, 3, 1), orderValue: 100m),
        ]);

        var result = await new GetForecastQueryHandler(db)
            .Handle(new GetForecastQuery("total_revenue", 6), CancellationToken.None);

        result.ForecastPoints.Should()
            .AllSatisfy(p => p.Value.Should().BeGreaterThanOrEqualTo(0m));
    }
}
