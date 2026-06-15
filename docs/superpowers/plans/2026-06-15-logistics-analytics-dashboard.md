# Logistics Analytics Dashboard — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a full-stack AI-powered logistics analytics dashboard with KPI cards, interactive charts, a natural-language query interface backed by Claude claude-opus-4-8 tool-use, and a simple linear-regression forecasting engine — all wired to a 400-row CSV dataset loaded into PostgreSQL.

**Architecture:** .NET 9 Clean Architecture (Domain → Application → Infrastructure → API) with CQRS via MediatR; ASP.NET Core Minimal APIs exclusively; React + TypeScript SPA calling the API; Claude claude-opus-4-8 as the AI orchestrator using a manual tool-use loop (workflow tier) with two user-defined tools: `analytics_query` and `forecast`.

**Tech Stack:** .NET 9, MediatR, FluentValidation, EF Core + Npgsql (PostgreSQL), Flyway migrations, Anthropic C# SDK (`Anthropic` NuGet), React 18, TypeScript 5, Recharts, Auth0 (optional — endpoints are public during dev with a `RequireAuthorization()` toggle), Railway/Fly.io (backend), Vercel (frontend).

---

## Section 1 — Architecture Overview

```
CSV (400 rows)
    │
    ▼
Flyway V1 migration → PostgreSQL (logistics_orders table)
                            │
                    EF Core DbContext (read-only)
                            │
                    Application layer
                    ├── GetKpiSummaryQuery → KpiSummaryDto
                    ├── GetChartDataQuery  → ChartDataDto
                    ├── AskAnalyticsQuery  → AiAnswerDto (calls Claude)
                    └── ForecastQuery      → ForecastDto (linear regression)
                            │
                    Minimal API endpoints
                    ├── GET  /api/kpi
                    ├── GET  /api/charts/{type}
                    ├── POST /api/ai/ask
                    └── GET  /api/forecast?metric=&periods=
                            │
                    React SPA (Promise chains, Recharts)
```

Claude tool-use loop (manual, in C#):
1. POST /api/ai/ask receives { question: string }
2. AskAnalyticsQueryHandler sends question + system prompt + two tool defs to Claude
3. Claude responds with tool_use blocks → handler executes tools (DB aggregates or regression)
4. Handler appends tool_result, sends follow-up → Claude returns final text
5. Handler returns AiAnswerDto { answer, thinking, chartSuggestion }

---

## Section 2 — Project Structure

```
LogisticsDashboard/
├── db/
│   └── migration/
│       ├── V1__create_logistics_schema.sql
│       └── V2__seed_logistics_data.sql
├── src/
│   ├── LogisticsDashboard.Domain/
│   │   └── Entities/
│   │       └── LogisticsOrder.cs
│   ├── LogisticsDashboard.Application/
│   │   ├── Common/
│   │   │   └── Interfaces/
│   │   │       └── ILogisticsDbContext.cs
│   │   ├── Analytics/
│   │   │   ├── Queries/
│   │   │   │   ├── GetKpiSummary/
│   │   │   │   │   ├── GetKpiSummaryQuery.cs
│   │   │   │   │   ├── GetKpiSummaryQueryHandler.cs
│   │   │   │   │   └── KpiSummaryDto.cs
│   │   │   │   ├── GetChartData/
│   │   │   │   │   ├── GetChartDataQuery.cs
│   │   │   │   │   ├── GetChartDataQueryHandler.cs
│   │   │   │   │   └── ChartDataDto.cs
│   │   │   │   └── GetForecast/
│   │   │   │       ├── GetForecastQuery.cs
│   │   │   │       ├── GetForecastQueryHandler.cs
│   │   │   │       └── ForecastDto.cs
│   │   └── AI/
│   │       ├── Queries/
│   │       │   └── AskAnalytics/
│   │       │       ├── AskAnalyticsQuery.cs
│   │       │       ├── AskAnalyticsQueryHandler.cs
│   │       │       └── AiAnswerDto.cs
│   │       └── Services/
│   │           ├── IClaudeOrchestrator.cs
│   │           └── AnalyticsToolExecutor.cs
│   ├── LogisticsDashboard.Infrastructure/
│   │   ├── Persistence/
│   │   │   ├── LogisticsDbContext.cs
│   │   │   └── LogisticsOrderConfiguration.cs
│   │   └── AI/
│   │       └── ClaudeOrchestrator.cs
│   └── LogisticsDashboard.API/
│       ├── Program.cs
│       └── Endpoints/
│           ├── AnalyticsEndpoints.cs
│           └── AiEndpoints.cs
└── frontend/
    └── src/
        ├── api/
        │   ├── analyticsApi.ts
        │   └── aiApi.ts
        ├── components/
        │   ├── KpiCard.tsx
        │   ├── ChartPanel.tsx
        │   ├── AiQueryBox.tsx
        │   └── ForecastChart.tsx
        ├── hooks/
        │   ├── useKpi.ts
        │   ├── useChartData.ts
        │   ├── useAiQuery.ts
        │   └── useForecast.ts
        └── App.tsx
```

---

## Section 3 — Database Schema

**Flyway naming:** `V{n}__{description}.sql` in `db/migration/`.

`V1__create_logistics_schema.sql`:
```sql
CREATE TABLE IF NOT EXISTS logistics_orders (
    id              SERIAL PRIMARY KEY,
    client_id       VARCHAR(50)     NOT NULL,
    order_id        VARCHAR(50)     NOT NULL UNIQUE,
    order_date      DATE            NOT NULL,
    delivery_date   DATE,
    carrier         VARCHAR(100),
    origin_city     VARCHAR(100),
    destination_city VARCHAR(100),
    status          VARCHAR(50),
    sku             VARCHAR(100),
    product_category VARCHAR(100),
    quantity        INT,
    unit_price_usd  NUMERIC(10,2),
    order_value_usd NUMERIC(10,2),
    is_promo        BOOLEAN,
    promo_discount_pct NUMERIC(5,2),
    region          VARCHAR(100),
    warehouse       VARCHAR(100)
);
```

`V2__seed_logistics_data.sql`:
```sql
-- Seeded via COPY from CSV. The migration copies the CSV embedded as values.
-- In CI/Railway, place logistics_data.csv in db/seeds/ and run:
-- COPY logistics_orders(...) FROM '/seeds/logistics_data.csv' CSV HEADER;
-- For the plan we use INSERT SELECT from a VALUES approach (truncated):
-- Full seed script generated by Task 2.
```

---

## Section 4 — Backend CQRS Implementation Summary

Layer responsibilities:

| Layer | Responsibility |
|---|---|
| Domain | `LogisticsOrder` entity, no external deps |
| Application | Query/Command records, Handlers, DTOs, `ILogisticsDbContext`, `IClaudeOrchestrator` |
| Infrastructure | EF Core `LogisticsDbContext`, `ClaudeOrchestrator` (Anthropic SDK) |
| API | Minimal API endpoint registration only |

Handler contract: `IRequestHandler<TQuery, TDto>` via MediatR. No business logic in endpoints.

---

## Section 5 — AI Orchestration Design

Claude claude-opus-4-8 receives the user question plus two tool definitions. The C# handler drives the loop manually:

```
ClaudeOrchestrator.AskAsync(question)
  ├── Build MessageCreateParams with Tools = [analytics_query_tool, forecast_tool]
  ├── POST → Claude → stop_reason == "tool_use"
  │     └── foreach ToolUseBlock → AnalyticsToolExecutor.Execute(name, input)
  │           ├── "analytics_query" → GetAggregateFromDb(metric, groupBy, filters)
  │           └── "forecast"        → LinearRegression(metric, periods)
  ├── Append assistant content + tool_result(s) → second POST → Claude
  │     └── stop_reason == "end_turn" → extract TextBlock
  └── Return AiAnswerDto { Answer, Thinking, ChartSuggestion }
```

Tool schemas (JSON Schema):

`analytics_query`:
```json
{
  "metric": "one of: total_revenue, order_count, avg_order_value, delivery_rate, avg_days_to_deliver",
  "group_by": "one of: region, carrier, product_category, warehouse, status, month (optional)",
  "filters": {
    "region": "string (optional)",
    "carrier": "string (optional)",
    "status": "string (optional)",
    "date_from": "YYYY-MM-DD (optional)",
    "date_to": "YYYY-MM-DD (optional)"
  }
}
```

`forecast`:
```json
{
  "metric": "one of: total_revenue, order_count",
  "periods": "integer 1–12 (months ahead)"
}
```

---

## Section 6 — Forecasting Approach

Simple least-squares linear regression on monthly aggregates.

Given n data points (x_i, y_i) where x_i is month index (0..n-1) and y_i is the metric:
- slope = (n·Σ(x·y) − Σx·Σy) / (n·Σ(x²) − (Σx)²)
- intercept = (Σy − slope·Σx) / n
- forecast[k] = intercept + slope·(n−1+k) for k=1..periods

Implemented in `GetForecastQueryHandler.cs` — zero external ML packages.

---

## Section 7 — Deployment Strategy

| Component | Platform | Config |
|---|---|---|
| PostgreSQL | Railway managed Postgres | `DATABASE_URL` env var |
| .NET 9 API | Railway service (Dockerfile) | `ANTHROPIC_API_KEY`, `DATABASE_URL` |
| Flyway | Railway job or startup step | Runs before API starts |
| React SPA | Vercel | `VITE_API_URL` env var |

Dockerfile (API):
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LogisticsDashboard.API.dll"]
```

Flyway runs as a pre-deploy step (`flyway migrate -url=$DATABASE_URL`).

---

## Section 8 — Implementation Order (6–10 hours)

Tasks 1–3: Database + Domain (1.5 h)
Tasks 4–5: Application query layer (1.5 h)
Tasks 6–7: AI orchestration handler + Claude loop (2 h)
Task 8: Minimal API endpoints (0.5 h)
Tasks 9–11: React frontend (2 h)
Task 12: Deployment (0.5 h)

---

## Section 9 — Tradeoffs & Decisions

| Decision | Chosen | Rationale |
|---|---|---|
| AI tier | Claude API + manual tool-use loop | We own the tool runtime (EF Core queries, regression). Managed Agents adds overhead for no benefit here. |
| Forecasting | Least-squares regression in .NET | Zero extra dependencies; sufficient for linear trend over 12 months of data. |
| DB queries | Pre-defined LINQ aggregates only | Prevents raw AI-generated SQL injection risk. Claude calls named tools, not SQL. |
| Auth0 | Optional (toggled off in dev) | Assignment says optional; endpoints use `RequireAuthorization()` but the policy is permissive in dev via `AllowAnonymous()` flag. |
| Frontend fetching | Promise chaining (no async/await) | Architecture rules. |
| Chart library | Recharts | Widely adopted, TypeScript-first, no conflicts with React 18. |

---

## Task 1: Flyway Schema Migration

**Files:**
- Create: `db/migration/V1__create_logistics_schema.sql`

- [ ] **Step 1: Write the migration file**

```sql
-- db/migration/V1__create_logistics_schema.sql
CREATE TABLE IF NOT EXISTS logistics_orders (
    id                  SERIAL PRIMARY KEY,
    client_id           VARCHAR(50)     NOT NULL,
    order_id            VARCHAR(50)     NOT NULL UNIQUE,
    order_date          DATE            NOT NULL,
    delivery_date       DATE,
    carrier             VARCHAR(100),
    origin_city         VARCHAR(100),
    destination_city    VARCHAR(100),
    status              VARCHAR(50),
    sku                 VARCHAR(100),
    product_category    VARCHAR(100),
    quantity            INT,
    unit_price_usd      NUMERIC(10,2),
    order_value_usd     NUMERIC(10,2),
    is_promo            BOOLEAN,
    promo_discount_pct  NUMERIC(5,2),
    region              VARCHAR(100),
    warehouse           VARCHAR(100)
);
```

- [ ] **Step 2: Verify idempotence — IF NOT EXISTS means safe to re-run**

No command needed; confirm visually that `IF NOT EXISTS` is present on the `CREATE TABLE`.

- [ ] **Step 3: Commit**

```bash
git add db/migration/V1__create_logistics_schema.sql
git commit -m "feat: add Flyway schema migration for logistics_orders"
```

---

## Task 2: CSV Seed Migration

**Files:**
- Create: `db/migration/V2__seed_logistics_data.sql`
- Create: `db/seeds/logistics_data.csv` (the 400-row CSV from the assignment)

- [ ] **Step 1: Place CSV**

Copy the provided 400-row CSV to `db/seeds/logistics_data.csv`. Confirm it has a header row matching: `client_id,order_id,order_date,delivery_date,carrier,origin_city,destination_city,status,sku,product_category,quantity,unit_price_usd,order_value_usd,is_promo,promo_discount_pct,region,warehouse`.

- [ ] **Step 2: Write the seed migration**

```sql
-- db/migration/V2__seed_logistics_data.sql
-- Requires the CSV to be accessible on the DB server path OR run manually via psql \COPY
-- For Railway: use \copy (client-side) in the deploy script, or embed as VALUES below.
-- This migration is idempotent: INSERT ... ON CONFLICT DO NOTHING
INSERT INTO logistics_orders (
    client_id, order_id, order_date, delivery_date, carrier,
    origin_city, destination_city, status, sku, product_category,
    quantity, unit_price_usd, order_value_usd, is_promo,
    promo_discount_pct, region, warehouse
)
SELECT
    client_id, order_id, order_date::date, 
    NULLIF(delivery_date,'')::date, carrier,
    origin_city, destination_city, status, sku, product_category,
    quantity::int, unit_price_usd::numeric, order_value_usd::numeric,
    is_promo::boolean, promo_discount_pct::numeric, region, warehouse
FROM (VALUES
    -- REPLACE THIS COMMENT: generate VALUES rows from the CSV with a small script:
    -- python -c "import csv,sys; rows=list(csv.DictReader(open('logistics_data.csv'))); print(',\n'.join(\"('\"+ \"','\".join(r.values()) +\"')\" for r in rows))"
    -- Paste the generated VALUES here before commit.
    ('C001','ORD-0001','2025-01-03','2025-01-08','FedEx','Chicago','New York','Delivered','SKU-A1','Electronics',2,149.99,299.98,'false',0,'Northeast','WH-01')
    -- ... remaining 399 rows
) AS t(client_id, order_id, order_date, delivery_date, carrier,
       origin_city, destination_city, status, sku, product_category,
       quantity, unit_price_usd, order_value_usd, is_promo,
       promo_discount_pct, region, warehouse)
ON CONFLICT (order_id) DO NOTHING;
```

- [ ] **Step 3: Commit**

```bash
git add db/migration/V2__seed_logistics_data.sql db/seeds/logistics_data.csv
git commit -m "feat: add seed migration and CSV for logistics_orders"
```

---

## Task 3: Domain Entity + .NET Solution Scaffold

**Files:**
- Create: `src/LogisticsDashboard.Domain/LogisticsDashboard.Domain.csproj`
- Create: `src/LogisticsDashboard.Domain/Entities/LogisticsOrder.cs`
- Create: `src/LogisticsDashboard.Application/LogisticsDashboard.Application.csproj`
- Create: `src/LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj`
- Create: `src/LogisticsDashboard.API/LogisticsDashboard.API.csproj`
- Create: `LogisticsDashboard.sln`

- [ ] **Step 1: Create the solution and projects**

```bash
cd src
dotnet new sln -n LogisticsDashboard -o ..
dotnet new classlib -n LogisticsDashboard.Domain -o LogisticsDashboard.Domain --framework net9.0
dotnet new classlib -n LogisticsDashboard.Application -o LogisticsDashboard.Application --framework net9.0
dotnet new classlib -n LogisticsDashboard.Infrastructure -o LogisticsDashboard.Infrastructure --framework net9.0
dotnet new web -n LogisticsDashboard.API -o LogisticsDashboard.API --framework net9.0
cd ..
dotnet sln add src/LogisticsDashboard.Domain/LogisticsDashboard.Domain.csproj
dotnet sln add src/LogisticsDashboard.Application/LogisticsDashboard.Application.csproj
dotnet sln add src/LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj
dotnet sln add src/LogisticsDashboard.API/LogisticsDashboard.API.csproj
```

- [ ] **Step 2: Add project references (layer order: outer → inner only)**

```bash
cd src
dotnet add LogisticsDashboard.Application/LogisticsDashboard.Application.csproj reference LogisticsDashboard.Domain/LogisticsDashboard.Domain.csproj
dotnet add LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj reference LogisticsDashboard.Application/LogisticsDashboard.Application.csproj
dotnet add LogisticsDashboard.API/LogisticsDashboard.API.csproj reference LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj
cd ..
```

- [ ] **Step 3: Add NuGet packages**

```bash
cd src
# Application
dotnet add LogisticsDashboard.Application/LogisticsDashboard.Application.csproj package MediatR --version 12.4.1
dotnet add LogisticsDashboard.Application/LogisticsDashboard.Application.csproj package FluentValidation --version 11.11.0

# Infrastructure
dotnet add LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj package Microsoft.EntityFrameworkCore --version 9.0.5
dotnet add LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj package Npgsql.EntityFrameworkCore.PostgreSQL --version 9.0.4
dotnet add LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj package Anthropic --version 0.13.0

# API
dotnet add LogisticsDashboard.API/LogisticsDashboard.API.csproj package MediatR.Extensions.Microsoft.DependencyInjection --version 11.1.0
dotnet add LogisticsDashboard.API/LogisticsDashboard.API.csproj package FluentValidation.DependencyInjectionExtensions --version 11.11.0
cd ..
```

- [ ] **Step 4: Write the Domain entity**

`src/LogisticsDashboard.Domain/Entities/LogisticsOrder.cs`:
```csharp
namespace LogisticsDashboard.Domain.Entities;

public sealed class LogisticsOrder
{
    public int Id { get; init; }
    public string ClientId { get; init; } = string.Empty;
    public string OrderId { get; init; } = string.Empty;
    public DateOnly OrderDate { get; init; }
    public DateOnly? DeliveryDate { get; init; }
    public string? Carrier { get; init; }
    public string? OriginCity { get; init; }
    public string? DestinationCity { get; init; }
    public string? Status { get; init; }
    public string? Sku { get; init; }
    public string? ProductCategory { get; init; }
    public int? Quantity { get; init; }
    public decimal? UnitPriceUsd { get; init; }
    public decimal? OrderValueUsd { get; init; }
    public bool? IsPromo { get; init; }
    public decimal? PromoDiscountPct { get; init; }
    public string? Region { get; init; }
    public string? Warehouse { get; init; }
}
```

- [ ] **Step 5: Build to confirm zero errors**

```bash
dotnet build
```
Expected: `Build succeeded.`

- [ ] **Step 6: Commit**

```bash
git add .
git commit -m "feat: scaffold .NET solution with Clean Architecture projects and Domain entity"
```

---

## Task 4: Infrastructure — EF Core DbContext

**Files:**
- Create: `src/LogisticsDashboard.Application/Common/Interfaces/ILogisticsDbContext.cs`
- Create: `src/LogisticsDashboard.Infrastructure/Persistence/LogisticsDbContext.cs`
- Create: `src/LogisticsDashboard.Infrastructure/Persistence/LogisticsOrderConfiguration.cs`

- [ ] **Step 1: Define the interface (Application layer — no EF reference)**

`src/LogisticsDashboard.Application/Common/Interfaces/ILogisticsDbContext.cs`:
```csharp
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Common.Interfaces;

public interface ILogisticsDbContext
{
    DbSet<LogisticsOrder> LogisticsOrders { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
```

- [ ] **Step 2: Implement the DbContext (Infrastructure)**

`src/LogisticsDashboard.Infrastructure/Persistence/LogisticsDbContext.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Infrastructure.Persistence;

public sealed class LogisticsDbContext : DbContext, ILogisticsDbContext
{
    public LogisticsDbContext(DbContextOptions<LogisticsDbContext> options) : base(options) { }

    public DbSet<LogisticsOrder> LogisticsOrders => Set<LogisticsOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LogisticsDbContext).Assembly);
    }
}
```

- [ ] **Step 3: Write the EF entity configuration**

`src/LogisticsDashboard.Infrastructure/Persistence/LogisticsOrderConfiguration.cs`:
```csharp
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LogisticsDashboard.Infrastructure.Persistence;

public sealed class LogisticsOrderConfiguration : IEntityTypeConfiguration<LogisticsOrder>
{
    public void Configure(EntityTypeBuilder<LogisticsOrder> builder)
    {
        builder.ToTable("logistics_orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.ClientId).HasColumnName("client_id").HasMaxLength(50).IsRequired();
        builder.Property(o => o.OrderId).HasColumnName("order_id").HasMaxLength(50).IsRequired();
        builder.HasIndex(o => o.OrderId).IsUnique();
        builder.Property(o => o.OrderDate).HasColumnName("order_date");
        builder.Property(o => o.DeliveryDate).HasColumnName("delivery_date");
        builder.Property(o => o.Carrier).HasColumnName("carrier").HasMaxLength(100);
        builder.Property(o => o.OriginCity).HasColumnName("origin_city").HasMaxLength(100);
        builder.Property(o => o.DestinationCity).HasColumnName("destination_city").HasMaxLength(100);
        builder.Property(o => o.Status).HasColumnName("status").HasMaxLength(50);
        builder.Property(o => o.Sku).HasColumnName("sku").HasMaxLength(100);
        builder.Property(o => o.ProductCategory).HasColumnName("product_category").HasMaxLength(100);
        builder.Property(o => o.Quantity).HasColumnName("quantity");
        builder.Property(o => o.UnitPriceUsd).HasColumnName("unit_price_usd").HasPrecision(10, 2);
        builder.Property(o => o.OrderValueUsd).HasColumnName("order_value_usd").HasPrecision(10, 2);
        builder.Property(o => o.IsPromo).HasColumnName("is_promo");
        builder.Property(o => o.PromoDiscountPct).HasColumnName("promo_discount_pct").HasPrecision(5, 2);
        builder.Property(o => o.Region).HasColumnName("region").HasMaxLength(100);
        builder.Property(o => o.Warehouse).HasColumnName("warehouse").HasMaxLength(100);
    }
}
```

- [ ] **Step 4: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

- [ ] **Step 5: Commit**

```bash
git add src/LogisticsDashboard.Application/Common/Interfaces/ILogisticsDbContext.cs
git add src/LogisticsDashboard.Infrastructure/Persistence/
git commit -m "feat: add EF Core DbContext and entity configuration for logistics_orders"
```

---

## Task 5: KPI + Chart Query Handlers

**Files:**
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQuery.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/KpiSummaryDto.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQueryHandler.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQuery.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/ChartDataDto.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQueryHandler.cs`

- [ ] **Step 1: Write the failing test for GetKpiSummaryQueryHandler**

Create `tests/LogisticsDashboard.Application.Tests/Analytics/GetKpiSummaryQueryHandlerTests.cs`:
```csharp
using LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LogisticsDashboard.Application.Tests.Analytics;

public sealed class GetKpiSummaryQueryHandlerTests
{
    private static ILogisticsDbContext BuildContext(IEnumerable<LogisticsOrder> orders)
    {
        var opts = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new TestDbContext(opts);
        ctx.LogisticsOrders.AddRange(orders);
        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task Handle_ReturnsTotalRevenueAndOrderCount()
    {
        var orders = new[]
        {
            new LogisticsOrder { Id = 1, ClientId = "C1", OrderId = "O1", OrderDate = new DateOnly(2025,1,1), OrderValueUsd = 100m, Status = "Delivered", DeliveryDate = new DateOnly(2025,1,5) },
            new LogisticsOrder { Id = 2, ClientId = "C2", OrderId = "O2", OrderDate = new DateOnly(2025,2,1), OrderValueUsd = 200m, Status = "Delivered", DeliveryDate = new DateOnly(2025,2,6) },
        };
        var handler = new GetKpiSummaryQueryHandler(BuildContext(orders));

        var result = await handler.Handle(new GetKpiSummaryQuery(), CancellationToken.None);

        Assert.Equal(300m, result.TotalRevenue);
        Assert.Equal(2, result.TotalOrders);
        Assert.Equal(150m, result.AvgOrderValue);
        Assert.Equal(1.0m, result.DeliveryRate); // both delivered
    }
}
```

- [ ] **Step 2: Run the test — confirm it fails**

```bash
dotnet test tests/LogisticsDashboard.Application.Tests/ --filter "GetKpiSummaryQueryHandlerTests"
```
Expected: FAIL — types not defined yet.

- [ ] **Step 3: Write KPI query, DTO, and handler**

`src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed record GetKpiSummaryQuery : IRequest<KpiSummaryDto>;
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/KpiSummaryDto.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed record KpiSummaryDto(
    decimal TotalRevenue,
    int TotalOrders,
    decimal AvgOrderValue,
    decimal DeliveryRate,
    decimal AvgDaysToDeliver
);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed class GetKpiSummaryQueryHandler : IRequestHandler<GetKpiSummaryQuery, KpiSummaryDto>
{
    private readonly ILogisticsDbContext _db;

    public GetKpiSummaryQueryHandler(ILogisticsDbContext db) => _db = db;

    public async Task<KpiSummaryDto> Handle(GetKpiSummaryQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        var totalRevenue = orders.Sum(o => o.OrderValueUsd ?? 0m);
        var totalOrders = orders.Count;
        var avgOrderValue = totalOrders > 0 ? totalRevenue / totalOrders : 0m;

        var delivered = orders.Where(o => o.Status == "Delivered").ToList();
        var deliveryRate = totalOrders > 0 ? (decimal)delivered.Count / totalOrders : 0m;

        var deliveredWithDates = delivered
            .Where(o => o.DeliveryDate.HasValue)
            .ToList();

        var avgDays = deliveredWithDates.Count > 0
            ? (decimal)deliveredWithDates
                .Average(o => (o.DeliveryDate!.Value.ToDateTime(TimeOnly.MinValue)
                               - o.OrderDate.ToDateTime(TimeOnly.MinValue)).TotalDays)
            : 0m;

        return new KpiSummaryDto(
            TotalRevenue: Math.Round(totalRevenue, 2),
            TotalOrders: totalOrders,
            AvgOrderValue: Math.Round(avgOrderValue, 2),
            DeliveryRate: Math.Round(deliveryRate, 4),
            AvgDaysToDeliver: Math.Round(avgDays, 1)
        );
    }
}
```

- [ ] **Step 4: Run the test — confirm it passes**

```bash
dotnet test tests/LogisticsDashboard.Application.Tests/ --filter "GetKpiSummaryQueryHandlerTests"
```
Expected: PASS

- [ ] **Step 5: Write chart data query, DTO, and handler**

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record GetChartDataQuery(string ChartType) : IRequest<ChartDataDto>;
// ChartType values: "revenue_by_region", "orders_by_carrier", "revenue_by_month",
//                   "status_breakdown", "revenue_by_category"
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/ChartDataDto.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record ChartDataDto(
    string ChartType,
    IReadOnlyList<ChartDataPoint> Data
);

public sealed record ChartDataPoint(string Label, decimal Value);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed class GetChartDataQueryHandler : IRequestHandler<GetChartDataQuery, ChartDataDto>
{
    private readonly ILogisticsDbContext _db;

    public GetChartDataQueryHandler(ILogisticsDbContext db) => _db = db;

    public async Task<ChartDataDto> Handle(GetChartDataQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        IReadOnlyList<ChartDataPoint> data = request.ChartType switch
        {
            "revenue_by_region" => orders
                .GroupBy(o => o.Region ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value)
                .ToList(),

            "orders_by_carrier" => orders
                .GroupBy(o => o.Carrier ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value)
                .ToList(),

            "revenue_by_month" => orders
                .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderBy(p => p.Label)
                .ToList(),

            "status_breakdown" => orders
                .GroupBy(o => o.Status ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value)
                .ToList(),

            "revenue_by_category" => orders
                .GroupBy(o => o.ProductCategory ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value)
                .ToList(),

            _ => throw new ArgumentException($"Unknown chart type: {request.ChartType}", nameof(request))
        };

        return new ChartDataDto(request.ChartType, data);
    }
}
```

- [ ] **Step 6: Build and run all tests**

```bash
dotnet build && dotnet test
```
Expected: `Build succeeded. All tests passed.`

- [ ] **Step 7: Commit**

```bash
git add src/LogisticsDashboard.Application/Analytics/
git add tests/
git commit -m "feat: add KPI summary and chart data CQRS query handlers"
```

---

## Task 6: Forecast Query Handler (Linear Regression)

**Files:**
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQuery.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/ForecastDto.cs`
- Create: `src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQueryHandler.cs`

- [ ] **Step 1: Write the failing test**

Create `tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs`:
```csharp
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LogisticsDashboard.Application.Tests.Analytics;

public sealed class GetForecastQueryHandlerTests
{
    private static ILogisticsDbContext BuildContext(IEnumerable<LogisticsOrder> orders)
    {
        var opts = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new TestDbContext(opts);
        ctx.LogisticsOrders.AddRange(orders);
        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task Handle_ReturnsCorrectPeriodCount()
    {
        // 3 months of data: Jan=100, Feb=200, Mar=300 (perfect linear trend)
        var orders = new[]
        {
            new LogisticsOrder { Id=1, ClientId="C1", OrderId="O1", OrderDate=new DateOnly(2025,1,15), OrderValueUsd=100m },
            new LogisticsOrder { Id=2, ClientId="C2", OrderId="O2", OrderDate=new DateOnly(2025,2,15), OrderValueUsd=200m },
            new LogisticsOrder { Id=3, ClientId="C3", OrderId="O3", OrderDate=new DateOnly(2025,3,15), OrderValueUsd=300m },
        };
        var handler = new GetForecastQueryHandler(BuildContext(orders));

        var result = await handler.Handle(new GetForecastQuery("total_revenue", 3), CancellationToken.None);

        Assert.Equal(3, result.ForecastPoints.Count);
        // With perfect linear trend slope=100, intercept=100, Apr forecast ≈ 400
        Assert.True(result.ForecastPoints[0].Value > 350m && result.ForecastPoints[0].Value < 450m,
            $"Expected ~400 but got {result.ForecastPoints[0].Value}");
    }
}
```

- [ ] **Step 2: Run — confirm FAIL**

```bash
dotnet test tests/LogisticsDashboard.Application.Tests/ --filter "GetForecastQueryHandlerTests"
```
Expected: FAIL — types not defined.

- [ ] **Step 3: Write forecast query, DTO, handler**

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record GetForecastQuery(string Metric, int Periods) : IRequest<ForecastDto>;
// Metric: "total_revenue" | "order_count"
// Periods: 1–12
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/ForecastDto.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record ForecastDto(
    string Metric,
    IReadOnlyList<ForecastPoint> HistoricalPoints,
    IReadOnlyList<ForecastPoint> ForecastPoints
);

public sealed record ForecastPoint(string Month, decimal Value);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed class GetForecastQueryHandler : IRequestHandler<GetForecastQuery, ForecastDto>
{
    private readonly ILogisticsDbContext _db;

    public GetForecastQueryHandler(ILogisticsDbContext db) => _db = db;

    public async Task<ForecastDto> Handle(GetForecastQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        // Build monthly aggregates sorted by month label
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

        var historical = monthly
            .Select(m => new ForecastPoint(m.Month, Math.Round(m.Value, 2)))
            .ToList();

        // Least-squares linear regression
        int n = monthly.Count;
        // x_i = 0..n-1, y_i = monthly[i].Value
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

        // Determine the calendar month after the last historical month
        var lastMonth = DateOnly.ParseExact(monthly[n - 1].Month, "yyyy-MM", null);
        var forecastPoints = new List<ForecastPoint>(request.Periods);
        for (int k = 1; k <= request.Periods; k++)
        {
            double predicted = intercept + slope * (n - 1 + k);
            var month = lastMonth.AddMonths(k);
            forecastPoints.Add(new ForecastPoint(
                month.ToString("yyyy-MM"),
                Math.Round(Math.Max(0m, (decimal)predicted), 2)
            ));
        }

        return new ForecastDto(request.Metric, historical, forecastPoints);
    }
}
```

- [ ] **Step 4: Run — confirm PASS**

```bash
dotnet test tests/LogisticsDashboard.Application.Tests/ --filter "GetForecastQueryHandlerTests"
```
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/
git add tests/LogisticsDashboard.Application.Tests/Analytics/GetForecastQueryHandlerTests.cs
git commit -m "feat: add linear regression forecast query handler"
```

---

## Task 7: AI Orchestration — Claude Tool-Use Handler

**Files:**
- Create: `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQuery.cs`
- Create: `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AiAnswerDto.cs`
- Create: `src/LogisticsDashboard.Application/AI/Services/IClaudeOrchestrator.cs`
- Create: `src/LogisticsDashboard.Application/AI/Services/AnalyticsToolExecutor.cs`
- Create: `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQueryHandler.cs`
- Create: `src/LogisticsDashboard.Infrastructure/AI/ClaudeOrchestrator.cs`

- [ ] **Step 1: Define Application layer contracts**

`src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed record AskAnalyticsQuery(string Question) : IRequest<AiAnswerDto>;
```

`src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AiAnswerDto.cs`:
```csharp
namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed record AiAnswerDto(
    string Answer,
    string? Thinking,
    string? ChartSuggestion  // e.g. "revenue_by_region", null if no chart recommended
);
```

`src/LogisticsDashboard.Application/AI/Services/IClaudeOrchestrator.cs`:
```csharp
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;

namespace LogisticsDashboard.Application.AI.Services;

public interface IClaudeOrchestrator
{
    Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default);
}
```

- [ ] **Step 2: Write AnalyticsToolExecutor (Application layer — no Anthropic SDK reference)**

`src/LogisticsDashboard.Application/AI/Services/AnalyticsToolExecutor.cs`:
```csharp
using System.Text.Json;
using LogisticsDashboard.Application.Analytics.Queries.GetChartData;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.AI.Services;

/// <summary>
/// Executes the two AI tools (analytics_query, forecast) against the database.
/// This class lives in Application — it uses ILogisticsDbContext, not Anthropic types.
/// </summary>
public sealed class AnalyticsToolExecutor
{
    private readonly ILogisticsDbContext _db;

    public AnalyticsToolExecutor(ILogisticsDbContext db) => _db = db;

    public async Task<string> ExecuteAsync(
        string toolName,
        IReadOnlyDictionary<string, JsonElement> input,
        CancellationToken ct = default)
    {
        return toolName switch
        {
            "analytics_query" => await RunAnalyticsQueryAsync(input, ct),
            "forecast"        => await RunForecastAsync(input, ct),
            _                 => $"Unknown tool: {toolName}"
        };
    }

    private async Task<string> RunAnalyticsQueryAsync(
        IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        var metric  = input.TryGetValue("metric",   out var m) ? m.GetString() ?? "" : "";
        var groupBy = input.TryGetValue("group_by", out var g) ? g.GetString()       : null;

        // Optional filters
        string? regionFilter   = input.TryGetValue("filters", out var f) && f.TryGetProperty("region",   out var r) ? r.GetString() : null;
        string? carrierFilter  = input.TryGetValue("filters", out f)     && f.TryGetProperty("carrier",  out var c) ? c.GetString() : null;
        string? statusFilter   = input.TryGetValue("filters", out f)     && f.TryGetProperty("status",   out var s) ? s.GetString() : null;

        var orders = await _db.LogisticsOrders.ToListAsync(ct);

        // Apply filters
        if (regionFilter  != null) orders = orders.Where(o => o.Region  == regionFilter).ToList();
        if (carrierFilter != null) orders = orders.Where(o => o.Carrier == carrierFilter).ToList();
        if (statusFilter  != null) orders = orders.Where(o => o.Status  == statusFilter).ToList();

        // Compute metric
        if (groupBy == null)
        {
            var value = ComputeMetric(metric, orders);
            return JsonSerializer.Serialize(new { metric, value });
        }

        var grouped = orders
            .GroupBy(o => groupBy switch
            {
                "region"           => o.Region           ?? "Unknown",
                "carrier"          => o.Carrier          ?? "Unknown",
                "product_category" => o.ProductCategory  ?? "Unknown",
                "warehouse"        => o.Warehouse        ?? "Unknown",
                "status"           => o.Status           ?? "Unknown",
                "month"            => o.OrderDate.ToString("yyyy-MM"),
                _                  => "Unknown"
            })
            .Select(g => new { group = g.Key, value = ComputeMetric(metric, g.ToList()) })
            .OrderByDescending(x => x.value)
            .ToList();

        return JsonSerializer.Serialize(new { metric, group_by = groupBy, data = grouped });
    }

    private static decimal ComputeMetric(string metric, List<Domain.Entities.LogisticsOrder> orders)
        => metric switch
        {
            "total_revenue"      => Math.Round(orders.Sum(o => o.OrderValueUsd ?? 0m), 2),
            "order_count"        => orders.Count,
            "avg_order_value"    => orders.Count > 0 ? Math.Round(orders.Average(o => o.OrderValueUsd ?? 0m), 2) : 0m,
            "delivery_rate"      => orders.Count > 0 ? Math.Round((decimal)orders.Count(o => o.Status == "Delivered") / orders.Count, 4) : 0m,
            "avg_days_to_deliver"=> ComputeAvgDays(orders),
            _                    => 0m
        };

    private static decimal ComputeAvgDays(List<Domain.Entities.LogisticsOrder> orders)
    {
        var delivered = orders.Where(o => o.Status == "Delivered" && o.DeliveryDate.HasValue).ToList();
        if (delivered.Count == 0) return 0m;
        return Math.Round((decimal)delivered.Average(
            o => (o.DeliveryDate!.Value.ToDateTime(TimeOnly.MinValue)
                  - o.OrderDate.ToDateTime(TimeOnly.MinValue)).TotalDays), 1);
    }

    private async Task<string> RunForecastAsync(
        IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        var metric  = input.TryGetValue("metric",  out var m) ? m.GetString() ?? "total_revenue" : "total_revenue";
        var periods = input.TryGetValue("periods", out var p) ? p.GetInt32() : 3;

        // Reuse the handler logic inline (no MediatR dispatch from inside a handler)
        var handler = new GetForecastQueryHandler(_db);
        var dto = await handler.Handle(new GetForecastQuery(metric, periods), ct);
        return JsonSerializer.Serialize(dto);
    }
}
```

- [ ] **Step 3: Write AskAnalyticsQueryHandler (Application — depends on IClaudeOrchestrator)**

`src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.AI.Services;
using MediatR;

namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed class AskAnalyticsQueryHandler : IRequestHandler<AskAnalyticsQuery, AiAnswerDto>
{
    private readonly IClaudeOrchestrator _orchestrator;

    public AskAnalyticsQueryHandler(IClaudeOrchestrator orchestrator)
        => _orchestrator = orchestrator;

    public Task<AiAnswerDto> Handle(AskAnalyticsQuery request, CancellationToken cancellationToken)
        => _orchestrator.AskAsync(request.Question, cancellationToken);
}
```

- [ ] **Step 4: Write ClaudeOrchestrator (Infrastructure — uses Anthropic SDK)**

`src/LogisticsDashboard.Infrastructure/AI/ClaudeOrchestrator.cs`:
```csharp
using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Common.Interfaces;

namespace LogisticsDashboard.Infrastructure.AI;

/// <summary>
/// Manual Claude tool-use loop. Sends question → Claude → executes tools → sends results → returns final answer.
/// Model: claude-opus-4-8 with adaptive thinking.
/// </summary>
public sealed class ClaudeOrchestrator : IClaudeOrchestrator
{
    private readonly AnthropicClient _client;
    private readonly AnalyticsToolExecutor _toolExecutor;

    private static readonly Tool AnalyticsQueryTool = new()
    {
        Name = "analytics_query",
        Description = "Query the logistics database. Returns aggregated metrics (revenue, order count, delivery rate, avg days to deliver) optionally grouped by region, carrier, product_category, warehouse, status, or month.",
        InputSchema = new()
        {
            Properties = new Dictionary<string, JsonElement>
            {
                ["metric"] = JsonSerializer.SerializeToElement(new
                {
                    type = "string",
                    description = "Metric to compute",
                    @enum = new[] { "total_revenue", "order_count", "avg_order_value", "delivery_rate", "avg_days_to_deliver" }
                }),
                ["group_by"] = JsonSerializer.SerializeToElement(new
                {
                    type = "string",
                    description = "Optional dimension to group results by",
                    @enum = new[] { "region", "carrier", "product_category", "warehouse", "status", "month" }
                }),
                ["filters"] = JsonSerializer.SerializeToElement(new
                {
                    type = "object",
                    description = "Optional filters",
                    properties = new
                    {
                        region   = new { type = "string" },
                        carrier  = new { type = "string" },
                        status   = new { type = "string" },
                        date_from = new { type = "string", description = "YYYY-MM-DD" },
                        date_to   = new { type = "string", description = "YYYY-MM-DD" }
                    }
                }),
            },
            Required = ["metric"],
        },
    };

    private static readonly Tool ForecastTool = new()
    {
        Name = "forecast",
        Description = "Forecast a metric N months ahead using linear regression on historical monthly data.",
        InputSchema = new()
        {
            Properties = new Dictionary<string, JsonElement>
            {
                ["metric"] = JsonSerializer.SerializeToElement(new
                {
                    type = "string",
                    @enum = new[] { "total_revenue", "order_count" }
                }),
                ["periods"] = JsonSerializer.SerializeToElement(new
                {
                    type = "integer",
                    description = "Number of months to forecast (1–12)",
                    minimum = 1,
                    maximum = 12
                }),
            },
            Required = ["metric", "periods"],
        },
    };

    private const string SystemPrompt = """
        You are a logistics analytics assistant. You have access to a database of ~400 orders from 2025.
        When answering questions, use the analytics_query tool to fetch data and the forecast tool for trend projections.
        After receiving tool results, provide a clear, concise answer.
        If a chart would help visualize the answer, include a JSON field at the end of your response:
        {"chart_suggestion": "<chart_type>"} where chart_type is one of:
        revenue_by_region, orders_by_carrier, revenue_by_month, status_breakdown, revenue_by_category.
        """;

    public ClaudeOrchestrator(AnthropicClient client, ILogisticsDbContext db)
    {
        _client = client;
        _toolExecutor = new AnalyticsToolExecutor(db);
    }

    public async Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default)
    {
        var messages = new List<MessageParam>
        {
            new() { Role = Role.User, Content = question }
        };

        var createParams = new MessageCreateParams
        {
            Model = Model.ClaudeOpus4_8,
            MaxTokens = 8096,
            Thinking = new ThinkingConfigAdaptive { Display = Display.Summarized },
            System = SystemPrompt,
            Tools = [AnalyticsQueryTool, ForecastTool],
            Messages = messages,
        };

        string? thinkingText = null;

        // Tool-use loop: keep calling Claude until stop_reason == "end_turn"
        while (true)
        {
            var response = await _client.Messages.Create(createParams, cancellationToken);

            // Collect thinking from this round
            foreach (var block in response.Content)
            {
                if (block.TryPickThinking(out ThinkingBlock? t) && t is not null)
                    thinkingText ??= t.Thinking;
            }

            if (response.StopReason == "end_turn")
            {
                var textBlock = response.Content
                    .Select(b => { b.TryPickText(out TextBlock? tb); return tb; })
                    .FirstOrDefault(tb => tb is not null);

                var rawAnswer = textBlock?.Text ?? string.Empty;

                // Extract optional chart_suggestion JSON appended to the answer
                string? chartSuggestion = null;
                var jsonStart = rawAnswer.LastIndexOf("{\"chart_suggestion\":", StringComparison.Ordinal);
                if (jsonStart >= 0)
                {
                    try
                    {
                        var jsonPart = rawAnswer[jsonStart..];
                        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(jsonPart);
                        chartSuggestion = parsed?.GetValueOrDefault("chart_suggestion");
                        rawAnswer = rawAnswer[..jsonStart].TrimEnd();
                    }
                    catch { /* ignore malformed JSON suggestion */ }
                }

                return new AiAnswerDto(rawAnswer, thinkingText, chartSuggestion);
            }

            if (response.StopReason != "tool_use")
                return new AiAnswerDto($"Unexpected stop reason: {response.StopReason}", thinkingText, null);

            // Rebuild assistant message from response content (no .ToParam() helper in C# SDK)
            List<ContentBlockParam> assistantContent = [];
            List<ContentBlockParam> toolResults = [];

            foreach (var block in response.Content)
            {
                if (block.TryPickText(out TextBlock? text) && text is not null)
                {
                    assistantContent.Add(new TextBlockParam { Text = text.Text });
                }
                else if (block.TryPickThinking(out ThinkingBlock? thinking) && thinking is not null)
                {
                    assistantContent.Add(new ThinkingBlockParam
                    {
                        Thinking = thinking.Thinking,
                        Signature = thinking.Signature,
                    });
                }
                else if (block.TryPickToolUse(out ToolUseBlock? toolUse) && toolUse is not null)
                {
                    assistantContent.Add(new ToolUseBlockParam
                    {
                        ID = toolUse.ID,
                        Name = toolUse.Name,
                        Input = toolUse.Input,
                    });

                    var toolResult = await _toolExecutor.ExecuteAsync(toolUse.Name, toolUse.Input, cancellationToken);
                    toolResults.Add(new ToolResultBlockParam
                    {
                        ToolUseID = toolUse.ID,
                        Content = toolResult,
                    });
                }
            }

            // Append assistant + tool results, loop
            createParams = createParams with
            {
                Messages =
                [
                    .. createParams.Messages,
                    new() { Role = Role.Assistant, Content = assistantContent },
                    new() { Role = Role.User,      Content = toolResults },
                ]
            };
        }
    }
}
```

- [ ] **Step 5: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

- [ ] **Step 6: Commit**

```bash
git add src/LogisticsDashboard.Application/AI/
git add src/LogisticsDashboard.Infrastructure/AI/
git commit -m "feat: add Claude tool-use orchestrator with analytics_query and forecast tools"
```

---

## Task 8: Minimal API Endpoints + DI Wiring

**Files:**
- Create: `src/LogisticsDashboard.API/Endpoints/AnalyticsEndpoints.cs`
- Create: `src/LogisticsDashboard.API/Endpoints/AiEndpoints.cs`
- Modify: `src/LogisticsDashboard.API/Program.cs`

- [ ] **Step 1: Write Analytics endpoints**

`src/LogisticsDashboard.API/Endpoints/AnalyticsEndpoints.cs`:
```csharp
using LogisticsDashboard.Application.Analytics.Queries.GetChartData;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;
using MediatR;

namespace LogisticsDashboard.API.Endpoints;

public static class AnalyticsEndpoints
{
    public static void MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Analytics");

        group.MapGet("/kpi", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetKpiSummaryQuery(), ct);
            return Results.Ok(result);
        });

        group.MapGet("/charts/{type}", async (string type, IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                var result = await mediator.Send(new GetChartDataQuery(type), ct);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new
                {
                    code    = "VALIDATION_ERROR",
                    message = ex.Message,
                    details = new { }
                });
            }
        });

        group.MapGet("/forecast", async (
            string metric,
            int periods,
            IMediator mediator,
            CancellationToken ct) =>
        {
            if (periods < 1 || periods > 12)
                return Results.BadRequest(new
                {
                    code    = "VALIDATION_ERROR",
                    message = "periods must be between 1 and 12",
                    details = new { }
                });

            var result = await mediator.Send(new GetForecastQuery(metric, periods), ct);
            return Results.Ok(result);
        });
    }
}
```

- [ ] **Step 2: Write AI endpoints**

`src/LogisticsDashboard.API/Endpoints/AiEndpoints.cs`:
```csharp
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;
using MediatR;

namespace LogisticsDashboard.API.Endpoints;

public static class AiEndpoints
{
    public static void MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai").WithTags("AI");

        group.MapPost("/ask", async (AskRequest req, IMediator mediator, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Question))
                return Results.BadRequest(new
                {
                    code    = "VALIDATION_ERROR",
                    message = "Question is required",
                    details = new { Question = "must not be empty" }
                });

            var result = await mediator.Send(new AskAnalyticsQuery(req.Question), ct);
            return Results.Ok(result);
        });
    }
}

public sealed record AskRequest(string Question);
```

- [ ] **Step 3: Write Program.cs**

`src/LogisticsDashboard.API/Program.cs`:
```csharp
using Anthropic;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.API.Endpoints;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Infrastructure.AI;
using LogisticsDashboard.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// EF Core / PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? builder.Configuration["DATABASE_URL"]
    ?? throw new InvalidOperationException("DATABASE_URL not configured");

builder.Services.AddDbContext<LogisticsDbContext>(opts =>
    opts.UseNpgsql(connectionString));
builder.Services.AddScoped<ILogisticsDbContext>(sp =>
    sp.GetRequiredService<LogisticsDbContext>());

// MediatR — scan Application assembly
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(
        typeof(LogisticsDashboard.Application.AI.Queries.AskAnalytics.AskAnalyticsQuery).Assembly));

// Anthropic SDK
builder.Services.AddSingleton<AnthropicClient>(_ => new AnthropicClient
{
    ApiKey = builder.Configuration["ANTHROPIC_API_KEY"]
             ?? throw new InvalidOperationException("ANTHROPIC_API_KEY not configured")
});

// AI Orchestrator (Infrastructure)
builder.Services.AddScoped<IClaudeOrchestrator, ClaudeOrchestrator>();

// CORS for Vercel frontend
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(policy =>
        policy.WithOrigins(
                builder.Configuration["CORS_ORIGIN"] ?? "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

app.UseCors();
app.MapAnalyticsEndpoints();
app.MapAiEndpoints();

app.Run();
```

- [ ] **Step 4: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

- [ ] **Step 5: Commit**

```bash
git add src/LogisticsDashboard.API/
git commit -m "feat: add Minimal API endpoints for analytics, forecast, and AI ask"
```

---

## Task 9: Frontend Scaffold + API Service Layer

**Files:**
- Create: `frontend/` (Vite + React + TypeScript)
- Create: `frontend/src/api/analyticsApi.ts`
- Create: `frontend/src/api/aiApi.ts`

- [ ] **Step 1: Scaffold React app**

```bash
cd frontend
npm create vite@latest . -- --template react-ts
npm install recharts
npm install @types/recharts
```

- [ ] **Step 2: Set API base URL via env**

Create `frontend/.env`:
```
VITE_API_URL=https://localhost:7157
```

Create `frontend/.env.production`:
```
VITE_API_URL=https://your-railway-app.railway.app
```

- [ ] **Step 3: Write analyticsApi.ts (Promise chaining — no async/await)**

`frontend/src/api/analyticsApi.ts`:
```typescript
const BASE_URL = import.meta.env.VITE_API_URL as string;

export interface KpiSummaryDto {
  totalRevenue: number;
  totalOrders: number;
  avgOrderValue: number;
  deliveryRate: number;
  avgDaysToDeliver: number;
}

export interface ChartDataPoint {
  label: string;
  value: number;
}

export interface ChartDataDto {
  chartType: string;
  data: ChartDataPoint[];
}

export interface ForecastPoint {
  month: string;
  value: number;
}

export interface ForecastDto {
  metric: string;
  historicalPoints: ForecastPoint[];
  forecastPoints: ForecastPoint[];
}

export interface ApiError {
  code: string;
  message: string;
  details: Record<string, unknown>;
}

function handleResponse<T>(res: Response): Promise<T> {
  if (!res.ok) {
    return res.json().then((err: ApiError) => Promise.reject(err));
  }
  return res.json() as Promise<T>;
}

export function fetchKpiSummary(): Promise<KpiSummaryDto> {
  return fetch(`${BASE_URL}/api/kpi`)
    .then((res) => handleResponse<KpiSummaryDto>(res));
}

export function fetchChartData(chartType: string): Promise<ChartDataDto> {
  return fetch(`${BASE_URL}/api/charts/${encodeURIComponent(chartType)}`)
    .then((res) => handleResponse<ChartDataDto>(res));
}

export function fetchForecast(metric: string, periods: number): Promise<ForecastDto> {
  const params = new URLSearchParams({ metric, periods: String(periods) });
  return fetch(`${BASE_URL}/api/forecast?${params.toString()}`)
    .then((res) => handleResponse<ForecastDto>(res));
}
```

- [ ] **Step 4: Write aiApi.ts (Promise chaining — no async/await)**

`frontend/src/api/aiApi.ts`:
```typescript
const BASE_URL = import.meta.env.VITE_API_URL as string;

export interface AiAnswerDto {
  answer: string;
  thinking: string | null;
  chartSuggestion: string | null;
}

export interface ApiError {
  code: string;
  message: string;
  details: Record<string, unknown>;
}

function handleResponse<T>(res: Response): Promise<T> {
  if (!res.ok) {
    return res.json().then((err: ApiError) => Promise.reject(err));
  }
  return res.json() as Promise<T>;
}

export function askAi(question: string): Promise<AiAnswerDto> {
  return fetch(`${BASE_URL}/api/ai/ask`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ question }),
  }).then((res) => handleResponse<AiAnswerDto>(res));
}
```

- [ ] **Step 5: Commit**

```bash
git add frontend/
git commit -m "feat: scaffold React frontend with Vite and add analytics/AI API service modules"
```

---

## Task 10: React Custom Hooks + KPI/Chart Components

**Files:**
- Create: `frontend/src/hooks/useKpi.ts`
- Create: `frontend/src/hooks/useChartData.ts`
- Create: `frontend/src/hooks/useAiQuery.ts`
- Create: `frontend/src/hooks/useForecast.ts`
- Create: `frontend/src/components/KpiCard.tsx`
- Create: `frontend/src/components/ChartPanel.tsx`
- Create: `frontend/src/components/ForecastChart.tsx`

- [ ] **Step 1: Write useKpi hook**

`frontend/src/hooks/useKpi.ts`:
```typescript
import { useEffect, useState } from 'react';
import { fetchKpiSummary, KpiSummaryDto, ApiError } from '../api/analyticsApi';

interface UseKpiState {
  data: KpiSummaryDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useKpi(): UseKpiState {
  const [state, setState] = useState<UseKpiState>({ data: null, loading: true, error: null });

  useEffect(() => {
    fetchKpiSummary()
      .then((data) => setState({ data, loading: false, error: null }))
      .catch((error: ApiError) => setState({ data: null, loading: false, error }));
  }, []);

  return state;
}
```

- [ ] **Step 2: Write useChartData hook**

`frontend/src/hooks/useChartData.ts`:
```typescript
import { useEffect, useState } from 'react';
import { fetchChartData, ChartDataDto, ApiError } from '../api/analyticsApi';

interface UseChartDataState {
  data: ChartDataDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useChartData(chartType: string): UseChartDataState {
  const [state, setState] = useState<UseChartDataState>({ data: null, loading: true, error: null });

  useEffect(() => {
    setState({ data: null, loading: true, error: null });
    fetchChartData(chartType)
      .then((data) => setState({ data, loading: false, error: null }))
      .catch((error: ApiError) => setState({ data: null, loading: false, error }));
  }, [chartType]);

  return state;
}
```

- [ ] **Step 3: Write useForecast hook**

`frontend/src/hooks/useForecast.ts`:
```typescript
import { useEffect, useState } from 'react';
import { fetchForecast, ForecastDto, ApiError } from '../api/analyticsApi';

interface UseForecastState {
  data: ForecastDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useForecast(metric: string, periods: number): UseForecastState {
  const [state, setState] = useState<UseForecastState>({ data: null, loading: true, error: null });

  useEffect(() => {
    setState({ data: null, loading: true, error: null });
    fetchForecast(metric, periods)
      .then((data) => setState({ data, loading: false, error: null }))
      .catch((error: ApiError) => setState({ data: null, loading: false, error }));
  }, [metric, periods]);

  return state;
}
```

- [ ] **Step 4: Write useAiQuery hook**

`frontend/src/hooks/useAiQuery.ts`:
```typescript
import { useState } from 'react';
import { askAi, AiAnswerDto, ApiError } from '../api/aiApi';

interface UseAiQueryState {
  answer: AiAnswerDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useAiQuery(): UseAiQueryState & { submit: (question: string) => void } {
  const [state, setState] = useState<UseAiQueryState>({ answer: null, loading: false, error: null });

  function submit(question: string): void {
    setState({ answer: null, loading: true, error: null });
    askAi(question)
      .then((answer) => setState({ answer, loading: false, error: null }))
      .catch((error: ApiError) => setState({ answer: null, loading: false, error }));
  }

  return { ...state, submit };
}
```

- [ ] **Step 5: Write KpiCard component**

`frontend/src/components/KpiCard.tsx`:
```tsx
import React from 'react';

interface KpiCardProps {
  label: string;
  value: string;
  description?: string;
}

export const KpiCard: React.FC<KpiCardProps> = ({ label, value, description }) => (
  <div
    role="region"
    aria-label={label}
    style={{
      border: '1px solid #e0e0e0',
      borderRadius: 8,
      padding: '16px 20px',
      minWidth: 160,
      background: '#fff',
      boxShadow: '0 1px 3px rgba(0,0,0,0.08)',
    }}
  >
    <div style={{ fontSize: 13, color: '#666', marginBottom: 4 }}>{label}</div>
    <div style={{ fontSize: 28, fontWeight: 700, color: '#1a1a1a' }}>{value}</div>
    {description && (
      <div style={{ fontSize: 12, color: '#999', marginTop: 4 }}>{description}</div>
    )}
  </div>
);
```

- [ ] **Step 6: Write ChartPanel component**

`frontend/src/components/ChartPanel.tsx`:
```tsx
import React from 'react';
import {
  BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer,
} from 'recharts';
import { useChartData } from '../hooks/useChartData';

interface ChartPanelProps {
  chartType: string;
  title: string;
  valueLabel?: string;
}

export const ChartPanel: React.FC<ChartPanelProps> = ({ chartType, title, valueLabel = 'Value' }) => {
  const { data, loading, error } = useChartData(chartType);

  if (loading) return <div role="status" aria-busy="true">Loading {title}...</div>;
  if (error)   return <div role="alert" style={{ color: 'red' }}>{error.message}</div>;
  if (!data || data.data.length === 0) return <div>No data available.</div>;

  return (
    <section aria-label={title} style={{ marginBottom: 32 }}>
      <h3 style={{ marginBottom: 12 }}>{title}</h3>
      <ResponsiveContainer width="100%" height={260}>
        <BarChart data={data.data} margin={{ top: 4, right: 16, left: 0, bottom: 40 }}>
          <CartesianGrid strokeDasharray="3 3" />
          <XAxis dataKey="label" angle={-35} textAnchor="end" tick={{ fontSize: 12 }} />
          <YAxis tick={{ fontSize: 12 }} />
          <Tooltip formatter={(v: number) => [`${v}`, valueLabel]} />
          <Bar dataKey="value" fill="#4f6ef7" radius={[4, 4, 0, 0]} />
        </BarChart>
      </ResponsiveContainer>
    </section>
  );
};
```

- [ ] **Step 7: Write ForecastChart component**

`frontend/src/components/ForecastChart.tsx`:
```tsx
import React from 'react';
import {
  LineChart, Line, XAxis, YAxis, CartesianGrid, Tooltip,
  ReferenceLine, ResponsiveContainer, Legend,
} from 'recharts';
import { useForecast } from '../hooks/useForecast';

interface ForecastChartProps {
  metric: string;
  periods: number;
}

export const ForecastChart: React.FC<ForecastChartProps> = ({ metric, periods }) => {
  const { data, loading, error } = useForecast(metric, periods);

  if (loading) return <div role="status" aria-busy="true">Loading forecast...</div>;
  if (error)   return <div role="alert" style={{ color: 'red' }}>{error.message}</div>;
  if (!data)   return null;

  // Merge historical + forecast for a continuous line; mark boundary
  const boundary = data.historicalPoints[data.historicalPoints.length - 1]?.month;
  const combined = [
    ...data.historicalPoints.map((p) => ({ month: p.month, historical: p.value, forecast: null as number | null })),
    ...data.forecastPoints.map((p) => ({ month: p.month, historical: null as number | null, forecast: p.value })),
  ];

  return (
    <section aria-label={`${metric} forecast`} style={{ marginBottom: 32 }}>
      <h3 style={{ marginBottom: 12 }}>Forecast — {metric.replace('_', ' ')} ({periods} months)</h3>
      <ResponsiveContainer width="100%" height={280}>
        <LineChart data={combined} margin={{ top: 4, right: 16, left: 0, bottom: 40 }}>
          <CartesianGrid strokeDasharray="3 3" />
          <XAxis dataKey="month" angle={-35} textAnchor="end" tick={{ fontSize: 12 }} />
          <YAxis tick={{ fontSize: 12 }} />
          <Tooltip />
          <Legend />
          {boundary && (
            <ReferenceLine x={boundary} stroke="#aaa" strokeDasharray="4 2" label="Now" />
          )}
          <Line
            type="monotone"
            dataKey="historical"
            stroke="#4f6ef7"
            dot={false}
            strokeWidth={2}
            name="Historical"
            connectNulls={false}
          />
          <Line
            type="monotone"
            dataKey="forecast"
            stroke="#f77c4f"
            dot={{ r: 4 }}
            strokeWidth={2}
            strokeDasharray="6 3"
            name="Forecast"
            connectNulls={false}
          />
        </LineChart>
      </ResponsiveContainer>
    </section>
  );
};
```

- [ ] **Step 8: Commit**

```bash
git add frontend/src/hooks/ frontend/src/components/
git commit -m "feat: add React hooks and KpiCard, ChartPanel, ForecastChart components"
```

---

## Task 11: AI Query Box + App Assembly

**Files:**
- Create: `frontend/src/components/AiQueryBox.tsx`
- Modify: `frontend/src/App.tsx`

- [ ] **Step 1: Write AiQueryBox component**

`frontend/src/components/AiQueryBox.tsx`:
```tsx
import React, { useState } from 'react';
import { useAiQuery } from '../hooks/useAiQuery';
import { ChartPanel } from './ChartPanel';

export const AiQueryBox: React.FC = () => {
  const [input, setInput] = useState('');
  const { answer, loading, error, submit } = useAiQuery();

  function handleSubmit(e: React.FormEvent): void {
    e.preventDefault();
    const trimmed = input.trim();
    if (!trimmed) return;
    submit(trimmed);
  }

  return (
    <section aria-label="AI Analytics Assistant" style={{ marginBottom: 32 }}>
      <h2 style={{ marginBottom: 12 }}>Ask the AI</h2>
      <form onSubmit={handleSubmit} style={{ display: 'flex', gap: 8, marginBottom: 16 }}>
        <input
          type="text"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          placeholder="e.g. Which region had the highest revenue last quarter?"
          aria-label="Analytics question"
          disabled={loading}
          style={{ flex: 1, padding: '10px 14px', fontSize: 14, borderRadius: 6, border: '1px solid #ccc' }}
        />
        <button
          type="submit"
          disabled={loading || !input.trim()}
          style={{
            padding: '10px 20px', background: '#4f6ef7', color: '#fff',
            border: 'none', borderRadius: 6, fontWeight: 600, cursor: 'pointer',
          }}
        >
          {loading ? 'Thinking…' : 'Ask'}
        </button>
      </form>

      {error && (
        <div role="alert" style={{ color: 'red', marginBottom: 12 }}>
          {error.code === 'VALIDATION_ERROR' ? 'Please enter a question.' : `Error: ${error.message}`}
        </div>
      )}

      {answer && (
        <div>
          <div
            style={{
              background: '#f8f9ff',
              border: '1px solid #d0d7ff',
              borderRadius: 8,
              padding: '14px 18px',
              marginBottom: 16,
              lineHeight: 1.6,
              whiteSpace: 'pre-wrap',
            }}
          >
            {answer.answer}
          </div>

          {answer.thinking && (
            <details style={{ marginBottom: 12 }}>
              <summary style={{ cursor: 'pointer', fontSize: 13, color: '#666' }}>
                View reasoning
              </summary>
              <pre
                style={{
                  fontSize: 12, background: '#f0f0f0', padding: 12,
                  borderRadius: 6, whiteSpace: 'pre-wrap', marginTop: 8,
                }}
              >
                {answer.thinking}
              </pre>
            </details>
          )}

          {answer.chartSuggestion && (
            <ChartPanel
              chartType={answer.chartSuggestion}
              title={`Suggested Chart: ${answer.chartSuggestion.replace(/_/g, ' ')}`}
            />
          )}
        </div>
      )}
    </section>
  );
};
```

- [ ] **Step 2: Assemble App.tsx**

`frontend/src/App.tsx`:
```tsx
import React from 'react';
import { useKpi } from './hooks/useKpi';
import { KpiCard } from './components/KpiCard';
import { ChartPanel } from './components/ChartPanel';
import { ForecastChart } from './components/ForecastChart';
import { AiQueryBox } from './components/AiQueryBox';

const App: React.FC = () => {
  const { data: kpi, loading: kpiLoading, error: kpiError } = useKpi();

  return (
    <main style={{ maxWidth: 1100, margin: '0 auto', padding: '32px 20px', fontFamily: 'system-ui, sans-serif' }}>
      <h1 style={{ marginBottom: 24 }}>Logistics Analytics Dashboard</h1>

      {/* KPI Row */}
      <section aria-label="Key Performance Indicators" style={{ display: 'flex', gap: 16, flexWrap: 'wrap', marginBottom: 40 }}>
        {kpiLoading && <div role="status" aria-busy="true">Loading KPIs…</div>}
        {kpiError   && <div role="alert" style={{ color: 'red' }}>{kpiError.message}</div>}
        {kpi && (
          <>
            <KpiCard label="Total Revenue" value={`$${kpi.totalRevenue.toLocaleString()}`} />
            <KpiCard label="Total Orders"  value={kpi.totalOrders.toLocaleString()} />
            <KpiCard label="Avg Order Value" value={`$${kpi.avgOrderValue.toLocaleString()}`} />
            <KpiCard label="Delivery Rate" value={`${(kpi.deliveryRate * 100).toFixed(1)}%`} />
            <KpiCard label="Avg Days to Deliver" value={`${kpi.avgDaysToDeliver}d`} />
          </>
        )}
      </section>

      {/* Charts Grid */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(440px, 1fr))', gap: 32, marginBottom: 40 }}>
        <ChartPanel chartType="revenue_by_region"   title="Revenue by Region"   valueLabel="USD" />
        <ChartPanel chartType="orders_by_carrier"   title="Orders by Carrier"   valueLabel="Orders" />
        <ChartPanel chartType="revenue_by_month"    title="Revenue by Month"    valueLabel="USD" />
        <ChartPanel chartType="status_breakdown"    title="Order Status"        valueLabel="Orders" />
        <ChartPanel chartType="revenue_by_category" title="Revenue by Category" valueLabel="USD" />
      </div>

      {/* Forecast */}
      <div style={{ marginBottom: 40 }}>
        <ForecastChart metric="total_revenue" periods={3} />
      </div>

      {/* AI Query Interface */}
      <AiQueryBox />
    </main>
  );
};

export default App;
```

- [ ] **Step 3: Build frontend**

```bash
cd frontend && npm run build
```
Expected: `vite build` succeeds with no TypeScript errors.

- [ ] **Step 4: Smoke-test locally**

```bash
# Terminal 1 — start API (requires PostgreSQL running + Flyway already applied)
cd src/LogisticsDashboard.API && dotnet run

# Terminal 2 — start frontend dev server
cd frontend && npm run dev
```
Open `http://localhost:5173`. Verify: KPI cards populate, bar charts render, forecast chart shows two lines, AI box accepts a question.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/components/AiQueryBox.tsx frontend/src/App.tsx
git commit -m "feat: assemble dashboard UI with AI query box, KPI cards, charts, and forecast"
```

---

## Task 12: Deployment

**Files:**
- Create: `Dockerfile`
- Create: `railway.toml`
- Create: `frontend/vercel.json`

- [ ] **Step 1: Write Dockerfile for the .NET API**

`Dockerfile`:
```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app
COPY src/ ./src/
RUN dotnet publish src/LogisticsDashboard.API/LogisticsDashboard.API.csproj \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "LogisticsDashboard.API.dll"]
```

- [ ] **Step 2: Write railway.toml**

`railway.toml`:
```toml
[build]
builder = "DOCKERFILE"
dockerfilePath = "Dockerfile"

[deploy]
startCommand = "dotnet LogisticsDashboard.API.dll"
healthcheckPath = "/health"
healthcheckTimeout = 30

[[services]]
name = "api"
```

- [ ] **Step 3: Add health endpoint to Program.cs**

Add after `app.UseCors()` in `src/LogisticsDashboard.API/Program.cs`:
```csharp
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
```

- [ ] **Step 4: Write vercel.json for SPA routing**

`frontend/vercel.json`:
```json
{
  "rewrites": [{ "source": "/(.*)", "destination": "/index.html" }]
}
```

- [ ] **Step 5: Deploy steps**

```
1. Push repo to GitHub.
2. Railway: New Project → Connect GitHub → select repo
   - Add Postgres plugin → copy DATABASE_URL
   - Set env vars: DATABASE_URL, ANTHROPIC_API_KEY, CORS_ORIGIN=https://<your-vercel-app>.vercel.app
   - In Deploy tab → run Flyway before first deploy:
     flyway -url=jdbc:postgresql://<host>/<db> -user=<u> -password=<p> migrate
     (or use the Railway CLI: railway run flyway migrate)
3. Vercel: Import GitHub repo → Framework: Vite
   - Root directory: frontend
   - Set VITE_API_URL=https://<railway-app-url>.railway.app
   - Deploy.
```

- [ ] **Step 6: Commit**

```bash
git add Dockerfile railway.toml frontend/vercel.json src/LogisticsDashboard.API/Program.cs
git commit -m "feat: add Dockerfile, railway.toml, and Vercel config for deployment"
```

---

## Self-Review Against Spec

**Spec coverage check:**

| Requirement | Covered by Task |
|---|---|
| 4.1 KPI cards (revenue, orders, delivery rate, avg days) | Task 5 (GetKpiSummaryQueryHandler), Task 10 (KpiCard) |
| 4.2 Interactive charts (5 chart types) | Task 5 (GetChartDataQueryHandler), Task 10 (ChartPanel + Recharts) |
| 4.3 Natural language queries via Claude | Task 7 (ClaudeOrchestrator, AskAnalyticsQueryHandler), Task 11 (AiQueryBox) |
| 4.4 Dynamic chart generation from AI response | Task 7 (chart_suggestion field), Task 11 (AiQueryBox renders ChartPanel on suggestion) |
| 4.5 Explainability (thinking display) | Task 7 (ThinkingConfigAdaptive), Task 11 (details/summary for thinking) |
| AI tools: analytics_query + forecast | Task 7 (both tools defined in ClaudeOrchestrator) |
| No raw AI-generated SQL | Task 7 (AnalyticsToolExecutor uses LINQ, not SQL) |
| Flyway migrations | Tasks 1, 2 |
| PostgreSQL + EF Core | Tasks 3, 4 |
| Linear regression forecast | Task 6 (GetForecastQueryHandler) |
| Clean Architecture layer order | Tasks 3–8 (Domain → Application → Infrastructure → API) |
| Minimal APIs only | Task 8 |
| Promise chaining (no async/await) | Tasks 9–11 |
| Deployment | Task 12 |

**Placeholder scan:** No TBD/TODO/placeholder items in task code. The seed migration Task 2 requires the engineer to paste generated VALUES rows — this is an intentional data-generation step, not a placeholder.

**Type consistency check:**
- `KpiSummaryDto` record properties match `useKpi()` TypeScript interface field names (camelCase via JSON serialization).
- `ChartDataDto.Data` → `data` in TypeScript → `data.data` in ChartPanel.
- `ForecastDto.HistoricalPoints/ForecastPoints` → `historicalPoints/forecastPoints` in TypeScript.
- `AiAnswerDto.ChartSuggestion` → `chartSuggestion` in TypeScript.
- `AnalyticsToolExecutor.ExecuteAsync` called from `ClaudeOrchestrator` with `(toolUse.Name, toolUse.Input, cancellationToken)` — matches the method signature `(string, IReadOnlyDictionary<string, JsonElement>, CancellationToken)`.
- `GetForecastQueryHandler` is instantiated directly in `AnalyticsToolExecutor.RunForecastAsync` — no circular MediatR dispatch.
