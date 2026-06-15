using FluentAssertions;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;
using System.Text.Json;
using Xunit;

namespace LogisticsDashboard.Application.Tests.AI;

public sealed class AnalyticsToolExecutorTests
{
    private static LogisticsOrder Order(
        string orderId,
        decimal? orderValue = null,
        string? carrier = null,
        string? region = null,
        string? status = null,
        DateOnly? orderDate = null) => new()
    {
        ClientId = "C1",
        OrderId = orderId,
        OrderDate = orderDate ?? new DateOnly(2025, 1, 1),
        OrderValueUsd = orderValue,
        Carrier = carrier,
        Region = region,
        Status = status,
    };

    [Fact]
    public async Task QueryAsync_Ungrouped_ReturnsMetricAndValue()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m),
            Order("O2", orderValue: 200m),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("total_revenue", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("metric").GetString().Should().Be("total_revenue");
        doc.RootElement.GetProperty("value").GetDecimal().Should().Be(300m);
    }

    [Fact]
    public async Task QueryAsync_GroupedByCarrier_ReturnsOrderedData()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 200m, carrier: "FedEx"),
            Order("O2", orderValue: 100m, carrier: "UPS"),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("total_revenue", groupBy: "carrier", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data").EnumerateArray().ToList();
        data.Should().HaveCount(2);
        data[0].GetProperty("group").GetString().Should().Be("FedEx");
        data[0].GetProperty("value").GetDecimal()
            .Should().BeGreaterThan(data[1].GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task QueryAsync_WithCarrierFilter_FiltersBeforeAggregation()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 200m, carrier: "FedEx"),
            Order("O2", orderValue: 100m, carrier: "UPS"),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("total_revenue", carrier: "FedEx", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("value").GetDecimal().Should().Be(200m);
    }

    [Fact]
    public async Task QueryAsync_WithRegionFilter_FiltersCorrectly()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 150m, region: "North"),
            Order("O2", orderValue: 50m,  region: "South"),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("total_revenue", region: "North", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("value").GetDecimal().Should().Be(150m);
    }

    [Fact]
    public async Task QueryAsync_WithStatusFilter_FiltersCorrectly()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m, status: "delivered"),
            Order("O2", orderValue: 50m,  status: "delayed"),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("total_revenue", status: "delivered", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("value").GetDecimal().Should().Be(100m);
    }

    [Fact]
    public async Task QueryAsync_UnknownMetric_ReturnsZero()
    {
        var db = DbContextFactory.Create([Order("O1", orderValue: 100m)]);

        var json = await new AnalyticsToolExecutor(db)
            .QueryAsync("unknown_metric", ct: CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("value").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task ForecastAsync_ReturnsValidJson()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m, orderDate: new DateOnly(2025, 1, 1)),
            Order("O2", orderValue: 200m, orderDate: new DateOnly(2025, 2, 1)),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .ForecastAsync("total_revenue", 3, CancellationToken.None);

        var dto = JsonSerializer.Deserialize<ForecastDto>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        dto.Should().NotBeNull();
        dto!.Metric.Should().Be("total_revenue");
    }

    [Fact]
    public async Task ForecastAsync_ForecastPointsCountMatchesPeriods()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m, orderDate: new DateOnly(2025, 1, 1)),
            Order("O2", orderValue: 200m, orderDate: new DateOnly(2025, 2, 1)),
        ]);

        var json = await new AnalyticsToolExecutor(db)
            .ForecastAsync("total_revenue", 4, CancellationToken.None);

        var dto = JsonSerializer.Deserialize<ForecastDto>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        dto!.ForecastPoints.Should().HaveCount(4);
    }
}
