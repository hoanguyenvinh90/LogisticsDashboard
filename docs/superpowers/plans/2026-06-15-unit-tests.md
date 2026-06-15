# Unit Tests — Application Layer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a `tests/LogisticsDashboard.Application.Tests` project covering all Application-layer query handlers and `AnalyticsToolExecutor` using EF Core InMemory + xUnit + FluentAssertions, then update CLAUDE.md, README.md, and the main implementation plan to reflect the test project.

**Architecture:** One test project referencing only `LogisticsDashboard.Application`. Tests instantiate handlers directly (no DI), backed by a `TestDbContext` (defined in the test project) that implements `ILogisticsDbContext` using the EF Core InMemory provider. Each test gets an isolated in-memory store via `Guid.NewGuid()` as the database name.

**Tech Stack:** .NET 9, xUnit 2.9.3, xunit.runner.visualstudio 2.8.2, Microsoft.NET.Test.Sdk 17.12.0, FluentAssertions 6.12.0, Microsoft.EntityFrameworkCore.InMemory 9.0.5.

---

## File Map

| Path | Action | Purpose |
|---|---|---|
| `Directory.Packages.props` | Modify | Add 5 test package versions |
| `tests/LogisticsDashboard.Application.Tests/LogisticsDashboard.Application.Tests.csproj` | Create | Test project definition |
| `tests/LogisticsDashboard.Application.Tests/Helpers/TestDbContext.cs` | Create | Minimal DbContext implementing ILogisticsDbContext for tests |
| `tests/LogisticsDashboard.Application.Tests/Helpers/DbContextFactory.cs` | Create | Static factory: seeded ILogisticsDbContext per test |
| `tests/LogisticsDashboard.Application.Tests/Analytics/GetKpiSummaryQueryHandlerTests.cs` | Create | 7 tests for KPI aggregation |
| `tests/LogisticsDashboard.Application.Tests/Analytics/GetChartDataQueryHandlerTests.cs` | Create | 7 tests for chart grouping |
| `tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs` | Create | 6 tests for linear regression forecast |
| `tests/LogisticsDashboard.Application.Tests/AI/AnalyticsToolExecutorTests.cs` | Create | 8 tests for executor JSON output |
| `CLAUDE.md` | Modify | Replace placeholder test command with real commands |
| `README.md` | Modify | Add test step to setup; update future improvements |
| `docs/superpowers/plans/2026-06-15-logistics-analytics-dashboard.md` | Modify | Add test project to Section 2 structure; add Task 13 |

---

## Task 1: Scaffold Test Project

**Files:**
- Modify: `Directory.Packages.props`
- Create: `tests/LogisticsDashboard.Application.Tests/LogisticsDashboard.Application.Tests.csproj`
- Create: `tests/LogisticsDashboard.Application.Tests/Helpers/TestDbContext.cs`
- Create: `tests/LogisticsDashboard.Application.Tests/Helpers/DbContextFactory.cs`

- [ ] **Step 1: Add test package versions to Directory.Packages.props**

Add a new `Testing` item group after the `AI` group:

```xml
  <ItemGroup Label="Testing">
    <PackageVersion Include="FluentAssertions" Version="6.12.0" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.InMemory" Version="9.0.5" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>
```

- [ ] **Step 2: Create the test project csproj**

Create `tests/LogisticsDashboard.Application.Tests/LogisticsDashboard.Application.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <PackageReference Include="FluentAssertions" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio">
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </PackageReference>
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\LogisticsDashboard.Application\LogisticsDashboard.Application.csproj" />
  </ItemGroup>

</Project>
```

No `Version` attributes on `PackageReference` — versions come from `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`).

- [ ] **Step 3: Add the project to the solution**

Run:
```powershell
dotnet sln LogisticsDashboard.slnx add tests/LogisticsDashboard.Application.Tests/LogisticsDashboard.Application.Tests.csproj
```

Expected output: `Project 'tests/...' added to the solution.`

If `dotnet sln` rejects the `.slnx` extension (older SDK), add the project via Visual Studio Solution Explorer instead, then continue.

- [ ] **Step 4: Create TestDbContext**

Create `tests/LogisticsDashboard.Application.Tests/Helpers/TestDbContext.cs`:

```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Tests.Helpers;

internal sealed class TestDbContext(DbContextOptions<TestDbContext> options)
    : DbContext(options), ILogisticsDbContext
{
    public DbSet<LogisticsOrder> LogisticsOrders => Set<LogisticsOrder>();
}
```

`DbContext` provides `SaveChangesAsync(CancellationToken)`, satisfying the interface. No Infrastructure dependency required.

- [ ] **Step 5: Create DbContextFactory**

Create `tests/LogisticsDashboard.Application.Tests/Helpers/DbContextFactory.cs`:

```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Tests.Helpers;

internal static class DbContextFactory
{
    internal static ILogisticsDbContext Create(IEnumerable<LogisticsOrder> orders)
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new TestDbContext(options);
        context.LogisticsOrders.AddRange(orders);
        context.SaveChanges();
        return context;
    }
}
```

Each call uses a unique database name — tests never share state.

- [ ] **Step 6: Verify the project builds**

Run:
```powershell
dotnet build tests/LogisticsDashboard.Application.Tests
```

Expected: `Build succeeded. 0 Error(s)  0 Warning(s)`

`TreatWarningsAsErrors=true` (from `Directory.Build.props`) applies here. Fix any unused `using` warnings before proceeding.

---

## Task 2: GetKpiSummaryQueryHandlerTests

**Files:**
- Create: `tests/LogisticsDashboard.Application.Tests/Analytics/GetKpiSummaryQueryHandlerTests.cs`

The handler under test: `src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQueryHandler.cs`

Key implementation details:
- `TotalRevenue` = `Sum(o.OrderValueUsd ?? 0m)` rounded to 2 decimal places
- `OnTimeDeliveryRate` = `delivered.Count / totalOrders` rounded to 4 decimal places
- `AvgDaysToDeliver` counts only delivered orders **with a non-null `DeliveryDate`**, rounded to 1 decimal place
- Status strings are lowercase: `"delivered"`, `"delayed"`, `"in_transit"`

- [ ] **Step 1: Create the test file**

Create `tests/LogisticsDashboard.Application.Tests/Analytics/GetKpiSummaryQueryHandlerTests.cs`:

```csharp
using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;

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
```

- [ ] **Step 2: Run the tests and verify all 7 pass**

Run:
```powershell
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetKpiSummaryQueryHandlerTests" -v
```

Expected: `7 passed, 0 failed, 0 skipped`

---

## Task 3: GetChartDataQueryHandlerTests

**Files:**
- Create: `tests/LogisticsDashboard.Application.Tests/Analytics/GetChartDataQueryHandlerTests.cs`

The handler under test: `src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQueryHandler.cs`

Key implementation details:
- All chart types order descending by value except `revenue_by_month`, which orders ascending by `Label` (the `"yyyy-MM"` string)
- `orders_by_carrier` and `status_breakdown` return **count** as the value (not revenue)
- Null grouping keys fall back to `"Unknown"` via `?? "Unknown"` in the handler
- An unknown `ChartType` throws `ArgumentException`

- [ ] **Step 1: Create the test file**

Create `tests/LogisticsDashboard.Application.Tests/Analytics/GetChartDataQueryHandlerTests.cs`:

```csharp
using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetChartData;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;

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
        result.Data.Should().ContainSingle(p => p.Label == "delivered" && p.Value == 3m);
        result.Data.Should().ContainSingle(p => p.Label == "delayed"   && p.Value == 2m);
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
```

- [ ] **Step 2: Run the tests and verify all 7 pass**

Run:
```powershell
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetChartDataQueryHandlerTests" -v
```

Expected: `7 passed, 0 failed, 0 skipped`

---

## Task 4: GetForecastQueryHandlerTests

**Files:**
- Create: `tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs`

The handler under test: `src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQueryHandler.cs`

Key implementation details:
- Monthly grouping uses `o.OrderDate.ToString("yyyy-MM")` — one `HistoricalPoint` per distinct month regardless of order count
- With `"order_count"` metric the monthly value is the row count, not `OrderValueUsd`
- Regression: `slope = (n·ΣXY − ΣX·ΣY) / (n·ΣX² − (ΣX)²)`, x-values are 0-based indices
- Forecast: `value = intercept + slope × (n − 1 + k)` for `k = 1..Periods`, clamped to `Math.Max(0m, ...)`
- For a perfect +100/month series (Jan=100, Feb=200, Mar=300): `slope=100`, `intercept=100`, April forecast = `100 + 100×3 = 400`

- [ ] **Step 1: Create the test file**

Create `tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs`:

```csharp
using FluentAssertions;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;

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
```

- [ ] **Step 2: Run the tests and verify all 6 pass**

Run:
```powershell
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetForecastQueryHandlerTests" -v
```

Expected: `6 passed, 0 failed, 0 skipped`

---

## Task 5: AnalyticsToolExecutorTests

**Files:**
- Create: `tests/LogisticsDashboard.Application.Tests/AI/AnalyticsToolExecutorTests.cs`

The class under test: `src/LogisticsDashboard.Application/AI/Services/AnalyticsToolExecutor.cs`

Key implementation details:
- `QueryAsync` without `groupBy` serializes `new { metric, value }` → `{"metric":"...","value":0.00}`
- `QueryAsync` with `groupBy` serializes `new { metric, group_by, data }` where `data` is an array of `{ group, value }` ordered **descending by value**
- Filters (`region`, `carrier`, `status`) are applied **after** `ToListAsync()` — order matters for assertions
- `ForecastAsync` serializes a `ForecastDto` using `JsonSerializer.Serialize(dto)` with default (PascalCase) options
- Metric `"unknown_metric"` maps to `0m` in `ComputeMetric` (the `_` switch arm)

- [ ] **Step 1: Create the test file**

Create `tests/LogisticsDashboard.Application.Tests/AI/AnalyticsToolExecutorTests.cs`:

```csharp
using FluentAssertions;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Tests.Helpers;
using LogisticsDashboard.Domain.Entities;
using System.Text.Json;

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
```

- [ ] **Step 2: Run the tests and verify all 8 pass**

Run:
```powershell
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=AnalyticsToolExecutorTests" -v
```

Expected: `8 passed, 0 failed, 0 skipped`

- [ ] **Step 3: Run the full test suite**

Run:
```powershell
dotnet test tests/LogisticsDashboard.Application.Tests -v
```

Expected: `28 passed, 0 failed, 0 skipped`

---

## Task 6: Update MD Files

**Files:**
- Modify: `CLAUDE.md`
- Modify: `README.md`
- Modify: `docs/superpowers/plans/2026-06-15-logistics-analytics-dashboard.md`

- [ ] **Step 1: Update CLAUDE.md — test commands**

In `CLAUDE.md`, replace the existing test line in the `Backend (.NET 9)` commands block:

Old:
```
dotnet test                                           # run tests (no test project exists yet)
```

New:
```
dotnet test tests/LogisticsDashboard.Application.Tests                                        # run all 28 unit tests
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetForecastQueryHandlerTests"  # single class
dotnet test tests/LogisticsDashboard.Application.Tests --filter "FullyQualifiedName~LinearTrend"          # single test
```

- [ ] **Step 2: Update CLAUDE.md — note test infrastructure**

After the `### Key Data Contracts` section, add a new section:

```markdown
### Test Project

`tests/LogisticsDashboard.Application.Tests` covers all Application-layer query handlers and `AnalyticsToolExecutor` (28 tests total).

- **Test double:** `TestDbContext` (defined in the test project) implements `ILogisticsDbContext` using the EF Core InMemory provider — no mocking library, no Infrastructure dependency.
- **Isolation:** `DbContextFactory.Create(orders)` seeds a fresh in-memory store per test (`Guid.NewGuid()` database name).
- `OpenAIOrchestrator` and `LogisticsPlugin` are not tested here (require live Azure OpenAI).
```

- [ ] **Step 3: Update README.md — add test step to Setup**

In `README.md`, after `### 4. Run the frontend` and before `---`, add:

```markdown
### 5. Run the tests

```bash
dotnet test tests/LogisticsDashboard.Application.Tests
```

Tests use EF Core InMemory — no database or Azure OpenAI credentials required. Covers all Application-layer aggregation logic (KPI, charts, forecast) and the `AnalyticsToolExecutor` JSON output (28 tests).
```

- [ ] **Step 4: Update README.md — remove stale Future Improvements bullet**

In `README.md`, in the `## Future Improvements` section, remove this bullet:

```
- **Tests.** Application-layer handlers (`GetKpiSummaryQueryHandler`, `GetForecastQueryHandler`) are fully testable without infrastructure; an xUnit project with an in-memory EF provider would validate aggregation logic.
```

This is now implemented and no longer a future improvement.

- [ ] **Step 5: Update the implementation plan — add test project to Section 2 structure**

In `docs/superpowers/plans/2026-06-15-logistics-analytics-dashboard.md`, in `Section 2 — Project Structure`, add the `tests/` directory to the tree after `frontend/`:

```
└── tests/
    └── LogisticsDashboard.Application.Tests/
        ├── LogisticsDashboard.Application.Tests.csproj
        ├── Helpers/
        │   ├── TestDbContext.cs
        │   └── DbContextFactory.cs
        ├── Analytics/
        │   ├── GetKpiSummaryQueryHandlerTests.cs
        │   ├── GetChartDataQueryHandlerTests.cs
        │   └── GetForecastQueryHandlerTests.cs
        └── AI/
            └── AnalyticsToolExecutorTests.cs
```

- [ ] **Step 6: Update the implementation plan — add Task 13**

At the end of `docs/superpowers/plans/2026-06-15-logistics-analytics-dashboard.md`, append:

```markdown
---

### Task 13: Application Layer Unit Tests — COMPLETED

**Files created:**
- `tests/LogisticsDashboard.Application.Tests/LogisticsDashboard.Application.Tests.csproj`
- `tests/LogisticsDashboard.Application.Tests/Helpers/TestDbContext.cs`
- `tests/LogisticsDashboard.Application.Tests/Helpers/DbContextFactory.cs`
- `tests/LogisticsDashboard.Application.Tests/Analytics/GetKpiSummaryQueryHandlerTests.cs` (7 tests)
- `tests/LogisticsDashboard.Application.Tests/Analytics/GetChartDataQueryHandlerTests.cs` (7 tests)
- `tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs` (6 tests)
- `tests/LogisticsDashboard.Application.Tests/AI/AnalyticsToolExecutorTests.cs` (8 tests)

**Stack:** xUnit 2.9.3 · FluentAssertions 6.12.0 · EF Core InMemory 9.0.5

**Scope:** Application layer only. `OpenAIOrchestrator` and `LogisticsPlugin` excluded (require live Azure OpenAI).
```

---

## Self-Review

**Spec coverage check:**

| Spec requirement | Task |
|---|---|
| `tests/` per-layer project structure | Task 1 |
| `DbContextFactory` with `Guid.NewGuid()` isolation | Task 1 |
| `GetKpiSummaryQueryHandlerTests` — 7 tests | Task 2 |
| `GetChartDataQueryHandlerTests` — 7 tests | Task 3 |
| `GetForecastQueryHandlerTests` — 6 tests | Task 4 |
| `AnalyticsToolExecutorTests` — 8 tests | Task 5 |
| CLAUDE.md test commands | Task 6, Step 1–2 |
| README.md test step | Task 6, Step 3 |
| Plan doc Task 13 | Task 6, Step 5–6 |

**Placeholder scan:** None found. Every step contains complete file contents or exact diff text.

**Type consistency:**
- `DbContextFactory.Create` returns `ILogisticsDbContext` — consumed by all handler constructors ✓
- `GetKpiSummaryQueryHandler(db)` takes `ILogisticsDbContext` ✓
- `GetChartDataQueryHandler(db)` takes `ILogisticsDbContext` ✓
- `GetForecastQueryHandler(db)` takes `ILogisticsDbContext` ✓
- `AnalyticsToolExecutor(db)` takes `ILogisticsDbContext` ✓
- `ForecastDto` fields: `Metric`, `HistoricalPoints`, `ForecastPoints`, `Methodology` — all accessed with `PropertyNameCaseInsensitive = true` ✓
- Status strings throughout: `"delivered"`, `"delayed"`, `"in_transit"` (lowercase) ✓
