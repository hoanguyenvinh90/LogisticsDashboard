using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetChartData;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;
using Xunit;

namespace LogisticsDashboard.Application.Tests.Analytics;

public sealed class GetChartDataQueryHandlerTests
{
    private static LogisticsOrder Order(
        string orderId,
        decimal? orderValue = null,
        string? region = null,
        string? carrier = null,
        string? status = null,
        string? productCategory = null,
        DateOnly? orderDate = null) => new()
    {
        ClientId = "C1",
        OrderId = orderId,
        OrderDate = orderDate ?? new DateOnly(2025, 1, 1),
        Region = region,
        Carrier = carrier,
        Status = status,
        ProductCategory = productCategory,
        OrderValueUsd = orderValue,
    };

    [Fact]
    public async Task RevenueByRegion_GroupsAndOrdersDescending()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m, region: "South"),
            Order("O2", orderValue: 300m, region: "North"),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("revenue_by_region"), CancellationToken.None);

        result.Data.Should().HaveCount(2);
        result.Data[0].Label.Should().Be("North");
        result.Data[0].Value.Should().Be(300m);
        result.Data[1].Label.Should().Be("South");
    }

    [Fact]
    public async Task OrdersByCarrier_GroupsAndReturnsCount()
    {
        var db = DbContextFactory.Create([
            Order("O1", carrier: "FedEx"),
            Order("O2", carrier: "FedEx"),
            Order("O3", carrier: "FedEx"),
            Order("O4", carrier: "UPS"),
            Order("O5", carrier: "UPS"),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("orders_by_carrier"), CancellationToken.None);

        result.Data.Should().HaveCount(2);
        result.Data[0].Label.Should().Be("FedEx");
        result.Data[0].Value.Should().Be(3m);
        result.Data[1].Value.Should().Be(2m);
    }

    [Fact]
    public async Task RevenueByMonth_GroupsChronologically()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 200m, orderDate: new DateOnly(2025, 2, 1)),
            Order("O2", orderValue: 100m, orderDate: new DateOnly(2025, 1, 1)),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("revenue_by_month"), CancellationToken.None);

        result.Data.Should().HaveCount(2);
        result.Data[0].Label.Should().Be("2025-01");
        result.Data[1].Label.Should().Be("2025-02");
    }

    [Fact]
    public async Task StatusBreakdown_GroupsByStatus()
    {
        var db = DbContextFactory.Create([
            Order("O1", status: "delivered"),
            Order("O2", status: "delivered"),
            Order("O3", status: "delivered"),
            Order("O4", status: "delayed"),
            Order("O5", status: "delayed"),
            Order("O6", status: "in_transit"),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("status_breakdown"), CancellationToken.None);

        result.Data.Should().HaveCount(3);
        result.Data.Should().ContainSingle(p => p.Label == "delivered"  && p.Value == 3m);
        result.Data.Should().ContainSingle(p => p.Label == "delayed"    && p.Value == 2m);
        result.Data.Should().ContainSingle(p => p.Label == "in_transit" && p.Value == 1m);
    }

    [Fact]
    public async Task RevenueByCategory_GroupsAndOrdersDescending()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 500m, productCategory: "Electronics"),
            Order("O2", orderValue: 200m, productCategory: "Clothing"),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("revenue_by_category"), CancellationToken.None);

        result.Data.Should().HaveCount(2);
        result.Data[0].Label.Should().Be("Electronics");
        result.Data[0].Value.Should().Be(500m);
    }

    [Fact]
    public async Task UnknownChartType_ThrowsArgumentException()
    {
        var db = DbContextFactory.Create([Order("O1")]);

        var act = async () => await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("bad_type"), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task NullDimension_FallsBackToUnknown()
    {
        var db = DbContextFactory.Create([
            Order("O1", orderValue: 100m, region: null),
        ]);

        var result = await new GetChartDataQueryHandler(db)
            .Handle(new GetChartDataQuery("revenue_by_region"), CancellationToken.None);

        result.Data.Should().ContainSingle(p => p.Label == "Unknown");
    }
}
