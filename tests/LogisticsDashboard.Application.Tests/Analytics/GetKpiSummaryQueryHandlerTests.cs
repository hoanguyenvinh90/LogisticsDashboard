using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;
using Xunit;

namespace LogisticsDashboard.Application.Tests.Analytics;

public sealed class GetKpiSummaryQueryHandlerTests
{
    private static LogisticsOrder Order(
        string orderId,
        decimal? orderValue = null,
        string? status = null,
        DateOnly? orderDate = null,
        DateOnly? deliveryDate = null) => new()
    {
        ClientId = "C1",
        OrderId = orderId,
        OrderDate = orderDate ?? new DateOnly(2025, 1, 1),
        DeliveryDate = deliveryDate,
        Status = status,
        OrderValueUsd = orderValue,
    };

    [Fact]
    public async Task TotalRevenue_IsSumOfAllOrderValues()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m),
            Order("O2", orderValue: 200m),
            Order("O3", orderValue: 50m),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.TotalRevenue.Should().Be(350m);
    }

    [Fact]
    public async Task TotalOrders_IsCountOfAllRows()
    {
        var db = DbContextFactory.Create([
            Order("O1"), Order("O2"), Order("O3"), Order("O4"), Order("O5"),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.TotalOrders.Should().Be(5);
    }

    [Fact]
    public async Task DeliveredOrders_CountsStatusDelivered()
    {
        var db = DbContextFactory.Create([
            Order("O1", status: "delivered"),
            Order("O2", status: "delivered"),
            Order("O3", status: "delayed"),
            Order("O4", status: "in_transit"),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.DeliveredOrders.Should().Be(2);
    }

    [Fact]
    public async Task DelayedOrders_CountsStatusDelayed()
    {
        var db = DbContextFactory.Create([
            Order("O1", status: "delivered"),
            Order("O2", status: "delayed"),
            Order("O3", status: "in_transit"),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.DelayedOrders.Should().Be(1);
    }

    [Fact]
    public async Task OnTimeDeliveryRate_IsDeliveredOverTotal()
    {
        var db = DbContextFactory.Create([
            Order("O1", status: "delivered"),
            Order("O2", status: "delivered"),
            Order("O3", status: "delayed"),
            Order("O4", status: "in_transit"),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.OnTimeDeliveryRate.Should().Be(0.5m);
    }

    [Fact]
    public async Task AvgDaysToDeliver_IsAverageOfDeliveredWithDates()
    {
        var db = DbContextFactory.Create([
            // 5 days
            Order("O1", status: "delivered",
                orderDate: new DateOnly(2025, 1, 1),
                deliveryDate: new DateOnly(2025, 1, 6)),
            // 3 days
            Order("O2", status: "delivered",
                orderDate: new DateOnly(2025, 2, 1),
                deliveryDate: new DateOnly(2025, 2, 4)),
            // no delivery date — excluded from average
            Order("O3", status: "delivered",
                orderDate: new DateOnly(2025, 3, 1)),
        ]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.AvgDaysToDeliver.Should().Be(4.0m);
    }

    [Fact]
    public async Task EmptyDataset_ReturnsZeroForAllMetrics()
    {
        var db = DbContextFactory.Create([]);

        var result = await new GetKpiSummaryQueryHandler(db)
            .Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        result.TotalRevenue.Should().Be(0m);
        result.TotalOrders.Should().Be(0);
        result.DeliveredOrders.Should().Be(0);
        result.DelayedOrders.Should().Be(0);
        result.OnTimeDeliveryRate.Should().Be(0m);
        result.AvgDaysToDeliver.Should().Be(0m);
    }
}
