# Unit Tests Design — LogisticsDashboard Application Layer

**Date:** 2026-06-15  
**Scope:** Application layer unit tests only (no API, no AI orchestrator)  
**Status:** Approved

---

## Goal

Add a unit test project covering all Application-layer query handlers and `AnalyticsToolExecutor`. Tests use the EF Core InMemory provider (no mocking library) and FluentAssertions. The structure is intentionally per-layer so a future `LogisticsDashboard.Infrastructure.Tests` project can be added without restructuring.

---

## Project Structure

```
tests/
└── LogisticsDashboard.Application.Tests/
    ├── LogisticsDashboard.Application.Tests.csproj
    ├── Helpers/
    │   └── DbContextFactory.cs
    ├── Analytics/
    │   ├── GetKpiSummaryQueryHandlerTests.cs
    │   ├── GetChartDataQueryHandlerTests.cs
    │   └── GetForecastQueryHandlerTests.cs
    └── AI/
        └── AnalyticsToolExecutorTests.cs
```

The test project references `LogisticsDashboard.Application` only. No Infrastructure or API dependency.

---

## Packages

| Package | Purpose |
|---|---|
| `xunit` | Test framework |
| `xunit.runner.visualstudio` | IDE/CLI test runner integration |
| `Microsoft.NET.Test.Sdk` | Required for `dotnet test` |
| `FluentAssertions` | Readable assertion chains |
| `Microsoft.EntityFrameworkCore.InMemory` | In-memory EF Core provider |

---

## Shared Test Infrastructure

### `DbContextFactory`

```
Helpers/DbContextFactory.cs
```

- Static helper with a single method: `Create(IEnumerable<LogisticsOrder> orders) → ILogisticsDbContext`
- Each call uses `Guid.NewGuid().ToString()` as the database name so every test gets an isolated in-memory store
- Seeds the provided orders and returns the context ready for handler use
- All test data uses lowercase status values: `"delivered"`, `"delayed"`, `"in_transit"`

No shared global seed file — each test declares exactly the rows it needs, keeping tests self-documenting and free of inter-test state.

---

## Coverage Plan

### `GetKpiSummaryQueryHandlerTests`

| Test | What it verifies |
|---|---|
| `TotalRevenue_IsSumOfAllOrderValues` | `TotalRevenue` equals sum of `OrderValueUsd` across all orders |
| `TotalOrders_IsCountOfAllRows` | `TotalOrders` equals row count |
| `DeliveredOrders_CountsStatusDelivered` | Only lowercase `"delivered"` status counted |
| `DelayedOrders_CountsStatusDelayed` | Only lowercase `"delayed"` status counted |
| `OnTimeDeliveryRate_IsDeliveredOverTotal` | Rate = delivered count / total orders, rounded to 4 decimal places |
| `AvgDaysToDeliver_IsAverageOfDeliveredWithDates` | Average of `(DeliveryDate - OrderDate).TotalDays` for delivered orders that have a delivery date |
| `EmptyDataset_ReturnsZeroForAllMetrics` | Handles empty table without divide-by-zero |

### `GetChartDataQueryHandlerTests`

| Test | What it verifies |
|---|---|
| `RevenueByRegion_GroupsAndOrdersDescending` | Groups by `Region`, sums `OrderValueUsd`, orders highest first |
| `OrdersByCarrier_GroupsAndReturnsCount` | Groups by `Carrier`, returns order count (not revenue) |
| `RevenueByMonth_GroupsChronologically` | Groups by `yyyy-MM` string, orders ascending by label |
| `StatusBreakdown_GroupsByStatus` | Groups by `Status`, returns count per status |
| `RevenueByCategory_GroupsAndOrdersDescending` | Groups by `ProductCategory`, sums revenue, orders highest first |
| `UnknownChartType_ThrowsArgumentException` | Passing an unrecognised `ChartType` throws `ArgumentException` |
| `NullDimension_FallsBackToUnknown` | Null `Region`/`Carrier`/etc. maps to `"Unknown"` group |

### `GetForecastQueryHandlerTests`

| Test | What it verifies |
|---|---|
| `ForecastPoints_CountMatchesRequestedPeriods` | Returns exactly `Periods` forecast points |
| `HistoricalPoints_ContainsOneEntryPerMonth` | Historical list matches number of distinct months in seed data |
| `LinearTrend_ForecastApproximatesExpected` | With a perfect linear seed (Jan=100, Feb=200, Mar=300), slope=100, first forecast point (April) should be between 350 and 450 |
| `Methodology_IsPopulated` | `Methodology` string is non-null and non-empty |
| `OrderCountMetric_UsesCountNotRevenue` | Passing `"order_count"` aggregates by row count per month |
| `ForecastValues_AreNonNegative` | All forecast values are ≥ 0 (clamped by `Math.Max(0m, ...)`) |

### `AnalyticsToolExecutorTests`

| Test | What it verifies |
|---|---|
| `QueryAsync_Ungrouped_ReturnsMetricAndValue` | JSON contains `metric` and `value` keys when no `groupBy` |
| `QueryAsync_GroupedByCarrier_ReturnsOrderedData` | JSON `data` array is ordered descending by value |
| `QueryAsync_WithCarrierFilter_FiltersBeforeAggregation` | Only rows matching `carrier` filter are included |
| `QueryAsync_WithRegionFilter_FiltersCorrectly` | Only rows matching `region` filter are included |
| `QueryAsync_WithStatusFilter_FiltersCorrectly` | Only rows matching `status` filter are included |
| `QueryAsync_UnknownMetric_ReturnsZero` | Unrecognised metric returns `value: 0` without throwing |
| `ForecastAsync_ReturnsValidJson` | Return value deserializes to a non-null `ForecastDto` |
| `ForecastAsync_ForecastPointsCountMatchesPeriods` | Deserialized `ForecastPoints` count equals requested periods |

---

## Commands

```bash
# Run all tests
dotnet test tests/LogisticsDashboard.Application.Tests

# Run a single test class
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetForecastQueryHandlerTests"

# Run a single test by name
dotnet test tests/LogisticsDashboard.Application.Tests --filter "FullyQualifiedName~LinearTrend_ForecastApproximatesExpected"
```

---

## MD Files to Update

| File | Change |
|---|---|
| `CLAUDE.md` | Add test commands; note test project and in-memory provider |
| `README.md` | Add test step to local setup; mention xUnit + FluentAssertions |
| `docs/superpowers/plans/2026-06-15-logistics-analytics-dashboard.md` | Add Task 13 covering test project scaffold and all test files |

---

## Out of Scope

- `OpenAIOrchestrator` — requires live Azure OpenAI; excluded by design
- `LogisticsPlugin` — thin SK wrapper, no logic to test independently
- API endpoint integration tests — deferred to a future `LogisticsDashboard.API.Tests` project
- Infrastructure tests (EF Core config, connection) — deferred to a future `LogisticsDashboard.Infrastructure.Tests` project
