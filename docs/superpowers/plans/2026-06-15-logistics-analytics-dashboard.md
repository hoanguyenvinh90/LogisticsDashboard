# Logistics Analytics Dashboard — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Build a full-stack AI-powered logistics analytics dashboard with KPI cards, interactive charts, a natural-language query interface backed by Semantic Kernel + Azure OpenAI tool-use, and a simple linear-regression forecasting engine — all wired to a 400-row CSV dataset loaded into PostgreSQL.

**Architecture:** .NET 9 Clean Architecture (Domain → Application → Infrastructure → API) with CQRS via MediatR; ASP.NET Core Minimal APIs exclusively; React + TypeScript SPA calling the API; Azure OpenAI (gpt-4.1-mini) via Microsoft Semantic Kernel as the AI orchestrator using `AutoInvokeKernelFunctions` with two `[KernelFunction]` tools: `analytics_query` and `forecast`.

**Tech Stack:** .NET 9, MediatR, FluentValidation, EF Core + Npgsql (PostgreSQL), Flyway migrations, Microsoft.SemanticKernel 1.67.1 + Microsoft.SemanticKernel.Connectors.OpenAI 1.67.1, React 18, TypeScript 5, Recharts, Railway/Fly.io (backend), Vercel (frontend).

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
                    ├── AskAnalyticsQuery  → AiAnswerDto (calls Azure OpenAI via SK)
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

Semantic Kernel tool-use flow (auto-invoked by SK):
1. POST /api/ai/ask receives { question: string }
2. AskAnalyticsQueryHandler delegates to IOpenAIOrchestrator
3. OpenAIOrchestrator imports LogisticsPlugin into Kernel, calls GetChatMessageContentAsync with AutoInvokeKernelFunctions
4. SK invokes analytics_query and/or forecast tool(s) as needed; Kernel functions call AnalyticsToolExecutor → DB
5. After all tool calls complete, model generates final text
6. Handler parses optional {"chart_suggestion":"<type>"} JSON suffix from response
7. Returns AiAnswerDto { answer, thinking, chartSuggestion }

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
│   │   │   └── Queries/
│   │   │       ├── GetKpiSummary/
│   │   │       │   ├── GetKpiSummaryQuery.cs
│   │   │       │   ├── GetKpiSummaryQueryHandler.cs
│   │   │       │   └── KpiSummaryDto.cs
│   │   │       ├── GetChartData/
│   │   │       │   ├── GetChartDataQuery.cs
│   │   │       │   ├── GetChartDataQueryHandler.cs
│   │   │       │   ├── ChartDataDto.cs
│   │   │       │   └── ChartDataPoint.cs
│   │   │       └── GetForecast/
│   │   │           ├── GetForecastQuery.cs
│   │   │           ├── GetForecastQueryHandler.cs
│   │   │           ├── ForecastDto.cs
│   │   │           └── ForecastPoint.cs
│   │   └── AI/
│   │       ├── Queries/
│   │       │   └── AskAnalytics/
│   │       │       ├── AskAnalyticsQuery.cs
│   │       │       ├── AskAnalyticsQueryHandler.cs
│   │       │       └── AiAnswerDto.cs
│   │       └── Services/
│   │           ├── IOpenAIOrchestrator.cs
│   │           └── AnalyticsToolExecutor.cs
│   ├── LogisticsDashboard.Infrastructure/
│   │   ├── Persistence/
│   │   │   ├── LogisticsDbContext.cs
│   │   │   └── LogisticsOrderConfiguration.cs
│   │   └── AI/
│   │       ├── Options/
│   │       │   └── OpenAIOptions.cs
│   │       ├── Plugins/
│   │       │   └── LogisticsPlugin.cs
│   │       └── OpenAIOrchestrator.cs
│   └── LogisticsDashboard.API/
│       ├── Models/
│       │   └── AskRequest.cs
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

**Status values are lowercase in the dataset:** `delivered`, `delayed`, `in_transit`. All handler filters use lowercase strings.

`V2__seed_logistics_data.sql`: seeds the 400-row CSV using `INSERT ... ON CONFLICT (order_id) DO NOTHING`.

---

## Section 4 — Backend CQRS Implementation Summary

Layer responsibilities:

| Layer | Responsibility |
|---|---|
| Domain | `LogisticsOrder` entity, no external deps |
| Application | Query/Command records, Handlers, DTOs, `ILogisticsDbContext`, `IOpenAIOrchestrator`, `AnalyticsToolExecutor` |
| Infrastructure | EF Core `LogisticsDbContext`, `OpenAIOrchestrator` (Semantic Kernel), `LogisticsPlugin` (SK [KernelFunction] wrappers), `OpenAIOptions` |
| API | Minimal API endpoint registration only; `AskRequest` model |

Handler contract: `IRequestHandler<TQuery, TDto>` via MediatR. No business logic in endpoints.

All query handlers call `_db.LogisticsOrders.ToListAsync()` and then aggregate in LINQ — intentional for the 400-row dataset.

---

## Section 5 — AI Orchestration Design

Azure OpenAI (gpt-4.1-mini) via **Microsoft Semantic Kernel** handles the tool-use loop automatically using `AutoInvokeKernelFunctions`.

```
OpenAIOrchestrator.AskAsync(question)
  ├── Create AnalyticsToolExecutor(_db)
  ├── Import LogisticsPlugin into Kernel ("Logistics" plugin name)
  ├── Build ChatHistory with SystemPrompt + user question
  ├── Call GetChatMessageContentAsync(history, AutoInvokeKernelFunctions, kernel)
  │     └── SK loop (auto, transparent):
  │           ├── LLM → tool_call(analytics_query, {metric, groupBy?, filters?})
  │           │     └── LogisticsPlugin.AnalyticsQueryAsync → AnalyticsToolExecutor.QueryAsync → JSON
  │           ├── LLM → tool_call(forecast, {metric, periods})
  │           │     └── LogisticsPlugin.ForecastAsync → AnalyticsToolExecutor.ForecastAsync → JSON
  │           └── LLM → end_turn → final text content
  ├── Parse {"chart_suggestion":"<type>"} from last line of response
  └── Return AiAnswerDto { Answer, Thinking=null, ChartSuggestion }
```

**Note:** The `Thinking` field in `AiAnswerDto` is always `null` with the SK/Azure OpenAI backend (no extended thinking support). The field is retained in the DTO for forward compatibility.

### Tool Definitions (via LogisticsPlugin)

`LogisticsPlugin` uses SK's `[KernelFunction]` + `[Description]` attributes. SK reads these at registration time to build the tool schema sent to the model.

**`analytics_query`** (`LogisticsPlugin.AnalyticsQueryAsync`):
```
Parameters:
  metric   (required): total_revenue | order_count | avg_order_value | delivery_rate | avg_days_to_deliver
  groupBy  (optional): region | carrier | product_category | warehouse | status | month
  region   (optional filter): string
  carrier  (optional filter): string
  status   (optional filter): delivered | delayed | in_transit
```

**`forecast`** (`LogisticsPlugin.ForecastAsync`):
```
Parameters:
  metric  (required): total_revenue | order_count
  periods (optional, default 3): integer 1–12
```

### AnalyticsToolExecutor (Application layer)

`AnalyticsToolExecutor` takes typed parameters (not a raw JSON dictionary) — the SK plugin layer handles deserialization:

```csharp
// analytics_query path
Task<string> QueryAsync(string metric, string? groupBy, string? region, string? carrier, string? status, CancellationToken ct)

// forecast path  
Task<string> ForecastAsync(string metric, int periods, CancellationToken ct)
//  → delegates to new GetForecastQueryHandler(_db).Handle(new GetForecastQuery(metric, periods), ct)
//  → returns JsonSerializer.Serialize(dto)
```

---

## Section 6 — Forecasting Approach

Simple least-squares linear regression on monthly aggregates.

Given n data points (x_i, y_i) where x_i is month index (0..n-1) and y_i is the metric:
- slope = (n·Σ(x·y) − Σx·Σy) / (n·Σ(x²) − (Σx)²)
- intercept = (Σy − slope·Σx) / n
- forecast[k] = intercept + slope·(n−1+k) for k=1..periods

Implemented in `GetForecastQueryHandler.cs` — zero external ML packages.

`ForecastDto` includes a human-readable `Methodology` string describing slope and horizon, e.g.:
> "Linear regression (least-squares) on 12 monthly data points. Slope: 1234.56 per month. Forecast horizon: 3 month(s)."

---

## Section 7 — Deployment Strategy

| Component | Platform | Config |
|---|---|---|
| PostgreSQL | Railway managed Postgres | `ConnectionStrings__DefaultConnection` env var |
| .NET 9 API | Railway service (Dockerfile) | `OpenAI__ApiKey`, `OpenAI__Endpoint`, `OpenAI__Model`, `ConnectionStrings__DefaultConnection`, `CORS_ORIGIN` |
| Flyway | docker-compose service (local) / Railway job (prod) | Runs before API starts |
| React SPA | Vercel | `VITE_API_URL` env var |

Dockerfile (API):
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

Flyway runs via docker-compose locally; in production run as a one-off Railway job before the API starts.

---

## Section 8 — Implementation Order (6–10 hours)

Tasks 1–3: Database + Domain (1.5 h)
Tasks 4–5: Application query layer (1.5 h)
Tasks 6–7: AI orchestration handler + SK plugin loop (2 h)
Task 8: Minimal API endpoints (0.5 h)
Tasks 9–11: React frontend (2 h)
Task 12: Deployment (0.5 h)

---

## Section 9 — Tradeoffs & Decisions

| Decision | Chosen | Rationale |
|---|---|---|
| AI tier | Semantic Kernel + Azure OpenAI (gpt-4.1-mini) | SK handles the tool-use loop automatically via `AutoInvokeKernelFunctions`, reducing boilerplate vs. a manual loop. Azure OpenAI provides a managed endpoint. |
| Forecasting | Least-squares regression in .NET | Zero extra dependencies; sufficient for linear trend over months of data. |
| DB queries | Pre-defined LINQ aggregates only | Prevents raw AI-generated SQL injection risk. The model calls named tools, not SQL. |
| In-memory aggregation | `ToListAsync()` + LINQ | Simple and fast for 400 rows; avoids complex EF Core expression trees per query type. |
| Auth | None (endpoints public) | Assignment marks Auth0 as optional; endpoints are open during dev and deploy. |
| Frontend fetching | Promise chaining (no async/await) | Architecture requirement. |
| Chart library | Recharts | Widely adopted, TypeScript-first, no conflicts with React 18. |
| `Thinking` field | Always null (SK backend) | Azure OpenAI does not expose extended thinking. Field retained in `AiAnswerDto` for forward compatibility if switching to an Anthropic model. |

---

## Task 1: Flyway Schema Migration

**Files:**
- Create: `db/migration/V1__create_logistics_schema.sql`

- [x] **Step 1: Write the migration file**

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

- [x] **Step 2: Verify idempotence — IF NOT EXISTS means safe to re-run**

- [x] **Step 3: Commit**

---

## Task 2: CSV Seed Migration

**Files:**
- Create: `db/migration/V2__seed_logistics_data.sql`

- [x] **Step 1: Write the seed migration**

```sql
-- db/migration/V2__seed_logistics_data.sql
INSERT INTO logistics_orders (
    client_id, order_id, order_date, delivery_date, carrier,
    origin_city, destination_city, status, sku, product_category,
    quantity, unit_price_usd, order_value_usd, is_promo,
    promo_discount_pct, region, warehouse
)
VALUES
    -- 400 rows seeded from mock_logistics_data.csv
    ...
ON CONFLICT (order_id) DO NOTHING;
```

Status values in the CSV are lowercase: `delivered`, `delayed`, `in_transit`.

- [x] **Step 2: Commit**

---

## Task 3: Domain Entity + .NET Solution Scaffold

**Files:**
- `src/LogisticsDashboard.Domain/Entities/LogisticsOrder.cs`
- `Directory.Build.props` — global build settings
- `Directory.Packages.props` — centralized package versions

- [x] **Step 1: Create the solution and projects**

```bash
dotnet new sln -n LogisticsDashboard
dotnet new classlib -n LogisticsDashboard.Domain -o src/LogisticsDashboard.Domain --framework net9.0
dotnet new classlib -n LogisticsDashboard.Application -o src/LogisticsDashboard.Application --framework net9.0
dotnet new classlib -n LogisticsDashboard.Infrastructure -o src/LogisticsDashboard.Infrastructure --framework net9.0
dotnet new web -n LogisticsDashboard.API -o src/LogisticsDashboard.API --framework net9.0
dotnet sln add src/LogisticsDashboard.Domain/LogisticsDashboard.Domain.csproj
dotnet sln add src/LogisticsDashboard.Application/LogisticsDashboard.Application.csproj
dotnet sln add src/LogisticsDashboard.Infrastructure/LogisticsDashboard.Infrastructure.csproj
dotnet sln add src/LogisticsDashboard.API/LogisticsDashboard.API.csproj
```

- [x] **Step 2: Add project references**

```bash
dotnet add src/LogisticsDashboard.Application reference src/LogisticsDashboard.Domain
dotnet add src/LogisticsDashboard.Infrastructure reference src/LogisticsDashboard.Application
dotnet add src/LogisticsDashboard.API reference src/LogisticsDashboard.Infrastructure
```

- [x] **Step 3: Write Directory.Build.props**

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <WarningsNotAsErrors>SKEXP0010</WarningsNotAsErrors>
  </PropertyGroup>
</Project>
```

`SKEXP0010` is the SK experimental API warning raised by `Microsoft.SemanticKernel.Connectors.OpenAI`. It is suppressed project-wide while `TreatWarningsAsErrors=true` remains in force.

- [x] **Step 4: Write Directory.Packages.props (centralized version management)**

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup Label="Validation">
    <PackageVersion Include="FluentValidation" Version="11.11.0" />
    <PackageVersion Include="FluentValidation.DependencyInjectionExtensions" Version="11.11.0" />
  </ItemGroup>
  <ItemGroup Label="Mediator">
    <PackageVersion Include="MediatR" Version="12.4.1" />
  </ItemGroup>
  <ItemGroup Label="Hosting">
    <PackageVersion Include="Microsoft.Extensions.Hosting.Abstractions" Version="9.0.5" />
    <PackageVersion Include="Microsoft.Extensions.Options.ConfigurationExtensions" Version="9.0.5" />
  </ItemGroup>
  <ItemGroup Label="EntityFramework">
    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="9.0.5" />
    <PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="9.0.4" />
  </ItemGroup>
  <ItemGroup Label="AI">
    <PackageVersion Include="Microsoft.SemanticKernel" Version="1.67.1" />
    <PackageVersion Include="Microsoft.SemanticKernel.Connectors.OpenAI" Version="1.67.1" />
  </ItemGroup>
</Project>
```

- [x] **Step 5: Add NuGet packages to projects**

```bash
# Application
dotnet add src/LogisticsDashboard.Application package MediatR
dotnet add src/LogisticsDashboard.Application package FluentValidation
dotnet add src/LogisticsDashboard.Application package Microsoft.EntityFrameworkCore

# Infrastructure
dotnet add src/LogisticsDashboard.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add src/LogisticsDashboard.Infrastructure package Microsoft.SemanticKernel
dotnet add src/LogisticsDashboard.Infrastructure package Microsoft.SemanticKernel.Connectors.OpenAI
dotnet add src/LogisticsDashboard.Infrastructure package Microsoft.Extensions.Hosting.Abstractions
dotnet add src/LogisticsDashboard.Infrastructure package Microsoft.Extensions.Options.ConfigurationExtensions

# API
dotnet add src/LogisticsDashboard.API package MediatR
dotnet add src/LogisticsDashboard.API package FluentValidation.DependencyInjectionExtensions
```

- [x] **Step 6: Write the Domain entity**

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

- [x] **Step 7: Build to confirm zero errors**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 4: Infrastructure — EF Core DbContext

**Files:**
- `src/LogisticsDashboard.Application/Common/Interfaces/ILogisticsDbContext.cs`
- `src/LogisticsDashboard.Infrastructure/Persistence/LogisticsDbContext.cs`
- `src/LogisticsDashboard.Infrastructure/Persistence/LogisticsOrderConfiguration.cs`

- [x] **Step 1: Define the interface (Application layer)**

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

- [x] **Step 2: Implement the DbContext (Infrastructure)**

`src/LogisticsDashboard.Infrastructure/Persistence/LogisticsDbContext.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Infrastructure.Persistence;

public sealed class LogisticsDbContext(DbContextOptions<LogisticsDbContext> options)
    : DbContext(options), ILogisticsDbContext
{
    public DbSet<LogisticsOrder> LogisticsOrders => Set<LogisticsOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(LogisticsDbContext).Assembly);
}
```

- [x] **Step 3: Write the EF entity configuration**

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

- [x] **Step 4: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 5: KPI + Chart Query Handlers

**Files:**
- `src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/`
- `src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/`

- [x] **Step 1: Write KPI query, DTO, and handler**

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
    int DeliveredOrders,
    int DelayedOrders,
    decimal OnTimeDeliveryRate,
    decimal AvgDaysToDeliver
);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetKpiSummary/GetKpiSummaryQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;

public sealed class GetKpiSummaryQueryHandler(ILogisticsDbContext _db)
    : IRequestHandler<GetKpiSummaryQuery, KpiSummaryDto>
{
    public async Task<KpiSummaryDto> Handle(GetKpiSummaryQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        var totalRevenue = orders.Sum(o => o.OrderValueUsd ?? 0m);
        var totalOrders = orders.Count;
        var delivered = orders.Where(o => o.Status == "delivered").ToList();
        var delayed = orders.Where(o => o.Status == "delayed").ToList();
        var onTimeRate = totalOrders > 0 ? (decimal)delivered.Count / totalOrders : 0m;

        var deliveredWithDates = delivered.Where(o => o.DeliveryDate.HasValue).ToList();
        var avgDays = deliveredWithDates.Count > 0
            ? (decimal)deliveredWithDates.Average(o =>
                (o.DeliveryDate!.Value.ToDateTime(TimeOnly.MinValue)
                 - o.OrderDate.ToDateTime(TimeOnly.MinValue)).TotalDays)
            : 0m;

        return new KpiSummaryDto(
            TotalRevenue: Math.Round(totalRevenue, 2),
            TotalOrders: totalOrders,
            DeliveredOrders: delivered.Count,
            DelayedOrders: delayed.Count,
            OnTimeDeliveryRate: Math.Round(onTimeRate, 4),
            AvgDaysToDeliver: Math.Round(avgDays, 1)
        );
    }
}
```

- [x] **Step 2: Write chart data query, DTO, and handler**

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record GetChartDataQuery(string ChartType) : IRequest<ChartDataDto>;
// ChartType values: "revenue_by_region", "orders_by_carrier", "revenue_by_month",
//                   "status_breakdown", "revenue_by_category"
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/ChartDataPoint.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record ChartDataPoint(string Label, decimal Value);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/ChartDataDto.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed record ChartDataDto(
    string ChartType,
    IReadOnlyList<ChartDataPoint> Data
);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetChartData/GetChartDataQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LogisticsDashboard.Application.Analytics.Queries.GetChartData;

public sealed class GetChartDataQueryHandler(ILogisticsDbContext _db)
    : IRequestHandler<GetChartDataQuery, ChartDataDto>
{
    public async Task<ChartDataDto> Handle(GetChartDataQuery request, CancellationToken cancellationToken)
    {
        var orders = await _db.LogisticsOrders.ToListAsync(cancellationToken);

        IReadOnlyList<ChartDataPoint> data = request.ChartType switch
        {
            "revenue_by_region" => orders
                .GroupBy(o => o.Region ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value).ToList(),

            "orders_by_carrier" => orders
                .GroupBy(o => o.Carrier ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value).ToList(),

            "revenue_by_month" => orders
                .GroupBy(o => o.OrderDate.ToString("yyyy-MM"))
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderBy(p => p.Label).ToList(),

            "status_breakdown" => orders
                .GroupBy(o => o.Status ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, g.Count()))
                .OrderByDescending(p => p.Value).ToList(),

            "revenue_by_category" => orders
                .GroupBy(o => o.ProductCategory ?? "Unknown")
                .Select(g => new ChartDataPoint(g.Key, Math.Round(g.Sum(o => o.OrderValueUsd ?? 0m), 2)))
                .OrderByDescending(p => p.Value).ToList(),

            _ => throw new ArgumentException($"Unknown chart type: {request.ChartType}", nameof(request))
        };

        return new ChartDataDto(request.ChartType, data);
    }
}
```

- [x] **Step 3: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 6: Forecast Query Handler (Linear Regression)

**Files:**
- `src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/`

- [x] **Step 1: Write forecast query, DTO, handler**

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQuery.cs`:
```csharp
using MediatR;

namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record GetForecastQuery(string Metric, int Periods) : IRequest<ForecastDto>;
// Metric: "total_revenue" | "order_count"
// Periods: 1–12
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/ForecastPoint.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record ForecastPoint(string Month, decimal Value);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/ForecastDto.cs`:
```csharp
namespace LogisticsDashboard.Application.Analytics.Queries.GetForecast;

public sealed record ForecastDto(
    string Metric,
    IReadOnlyList<ForecastPoint> HistoricalPoints,
    IReadOnlyList<ForecastPoint> ForecastPoints,
    string Methodology
);
```

`src/LogisticsDashboard.Application/Analytics/Queries/GetForecast/GetForecastQueryHandler.cs`:
```csharp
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
```

- [x] **Step 2: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 7: AI Orchestration — Semantic Kernel + Azure OpenAI

**Files:**
- `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQuery.cs`
- `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AiAnswerDto.cs`
- `src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQueryHandler.cs`
- `src/LogisticsDashboard.Application/AI/Services/IOpenAIOrchestrator.cs`
- `src/LogisticsDashboard.Application/AI/Services/AnalyticsToolExecutor.cs`
- `src/LogisticsDashboard.Infrastructure/AI/Options/OpenAIOptions.cs`
- `src/LogisticsDashboard.Infrastructure/AI/Plugins/LogisticsPlugin.cs`
- `src/LogisticsDashboard.Infrastructure/AI/OpenAIOrchestrator.cs`

- [x] **Step 1: Define Application layer contracts**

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
    string? Thinking,      // always null with SK/Azure OpenAI; retained for forward compatibility
    string? ChartSuggestion
);
```

`src/LogisticsDashboard.Application/AI/Services/IOpenAIOrchestrator.cs`:
```csharp
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;

namespace LogisticsDashboard.Application.AI.Services;

public interface IOpenAIOrchestrator
{
    Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default);
}
```

`src/LogisticsDashboard.Application/AI/Queries/AskAnalytics/AskAnalyticsQueryHandler.cs`:
```csharp
using LogisticsDashboard.Application.AI.Services;
using MediatR;

namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed class AskAnalyticsQueryHandler(IOpenAIOrchestrator _orchestrator)
    : IRequestHandler<AskAnalyticsQuery, AiAnswerDto>
{
    public Task<AiAnswerDto> Handle(AskAnalyticsQuery request, CancellationToken cancellationToken)
        => _orchestrator.AskAsync(request.Question, cancellationToken);
}
```

- [x] **Step 2: Write AnalyticsToolExecutor (Application layer — no SK reference)**

`src/LogisticsDashboard.Application/AI/Services/AnalyticsToolExecutor.cs`:
```csharp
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
```

- [x] **Step 3: Write OpenAIOptions (Infrastructure)**

`src/LogisticsDashboard.Infrastructure/AI/Options/OpenAIOptions.cs`:
```csharp
using System.ComponentModel.DataAnnotations;

namespace LogisticsDashboard.Infrastructure.AI.Options;

public sealed class OpenAIOptions
{
    [Required] public string ApiKey  { get; init; } = string.Empty;
    [Required] public string Endpoint { get; init; } = "https://api.openai.com/v1";
    [Required] public string Model   { get; init; } = "gpt-4.1-mini";
}
```

- [x] **Step 4: Write LogisticsPlugin (Infrastructure)**

`src/LogisticsDashboard.Infrastructure/AI/Plugins/LogisticsPlugin.cs`:
```csharp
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
```

- [x] **Step 5: Write OpenAIOrchestrator (Infrastructure)**

`src/LogisticsDashboard.Infrastructure/AI/OpenAIOrchestrator.cs`:
```csharp
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Infrastructure.AI.Plugins;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text.Json;

namespace LogisticsDashboard.Infrastructure.AI;

public sealed class OpenAIOrchestrator(
    Kernel kernel,
    ILogisticsDbContext _db) : IOpenAIOrchestrator
{
    private const string SystemPrompt = """
        You are a logistics analytics assistant with access to a database of approximately 400 orders from 2025.
        Always call a tool before answering — never generate data from memory.
        Use the analytics_query tool for dashboard queries, KPI calculations and breakdowns.
        Use the forecast tool to predict future demand using linear regression.
        After receiving tool results, provide a clear, concise answer.
        If a chart would help visualize the answer, append this JSON on its own line at the very end of your response:
        {"chart_suggestion":"<chart_type>"}
        where chart_type is one of: revenue_by_region, orders_by_carrier, revenue_by_month, status_breakdown, revenue_by_category
        """;

    public async Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default)
    {
        var executor = new AnalyticsToolExecutor(_db);
        kernel.ImportPluginFromObject(new LogisticsPlugin(executor), "Logistics");

        var chatService = kernel.GetRequiredService<IChatCompletionService>();

        var history = new ChatHistory(SystemPrompt);
        history.AddUserMessage(question);

        var settings = new OpenAIPromptExecutionSettings
        {
            ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions
        };

        var response = await chatService.GetChatMessageContentAsync(
            history, settings, kernel, cancellationToken);

        var answerText = response.Content ?? string.Empty;

        string? chartSuggestion = null;
        var lines = answerText.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var lastLine = lines.LastOrDefault()?.Trim();
        if (lastLine != null && lastLine.StartsWith("{\"chart_suggestion\"", StringComparison.Ordinal))
        {
            try
            {
                using var doc = JsonDocument.Parse(lastLine);
                if (doc.RootElement.TryGetProperty("chart_suggestion", out var cs))
                    chartSuggestion = cs.GetString();
                answerText = string.Join('\n', lines[..^1]).Trim();
            }
            catch (JsonException) { }
        }

        return new AiAnswerDto(answerText, null, chartSuggestion);
    }
}
```

- [x] **Step 6: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 8: Minimal API Endpoints + DI Wiring

**Files:**
- `src/LogisticsDashboard.API/Models/AskRequest.cs`
- `src/LogisticsDashboard.API/Endpoints/AnalyticsEndpoints.cs`
- `src/LogisticsDashboard.API/Endpoints/AiEndpoints.cs`
- `src/LogisticsDashboard.Application/DependencyInjection.cs`
- `src/LogisticsDashboard.Infrastructure/DependencyInjection.cs`
- `src/LogisticsDashboard.API/Program.cs`

- [x] **Step 1: Write AskRequest model**

`src/LogisticsDashboard.API/Models/AskRequest.cs`:
```csharp
namespace LogisticsDashboard.API.Models;

public sealed record AskRequest(string Question);
```

- [x] **Step 2: Write Analytics endpoints**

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
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = ex.Message });
            }
        });

        group.MapGet("/forecast", async (string metric, int periods, IMediator mediator, CancellationToken ct) =>
        {
            if (periods < 1 || periods > 12)
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = "periods must be between 1 and 12" });

            var result = await mediator.Send(new GetForecastQuery(metric, periods), ct);
            return Results.Ok(result);
        });
    }
}
```

- [x] **Step 3: Write AI endpoint**

`src/LogisticsDashboard.API/Endpoints/AiEndpoints.cs`:
```csharp
using LogisticsDashboard.API.Models;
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
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = "Question is required" });

            var result = await mediator.Send(new AskAnalyticsQuery(req.Question), ct);
            return Results.Ok(result);
        });
    }
}
```

- [x] **Step 4: Write Application DependencyInjection**

`src/LogisticsDashboard.Application/DependencyInjection.cs`:
```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Reflection;

namespace LogisticsDashboard.Application;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
    }
}
```

- [x] **Step 5: Write Infrastructure DependencyInjection**

`src/LogisticsDashboard.Infrastructure/DependencyInjection.cs`:
```csharp
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Infrastructure.AI;
using LogisticsDashboard.Infrastructure.AI.Options;
using LogisticsDashboard.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel;

namespace LogisticsDashboard.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<OpenAIOptions>()
            .Bind(configuration.GetRequiredSection("OpenAI"))
            .ValidateOnStart();

        var openAIOptions = configuration
            .GetRequiredSection("OpenAI")
            .Get<OpenAIOptions>()!;

        services.AddKernel()
            .AddAzureOpenAIChatCompletion(openAIOptions.Model, openAIOptions.Endpoint, openAIOptions.ApiKey);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<LogisticsDbContext>(opts =>
            opts.UseNpgsql(connectionString));
        services.TryAddScoped<ILogisticsDbContext>(sp =>
            sp.GetRequiredService<LogisticsDbContext>());

        services.TryAddScoped<IOpenAIOrchestrator, OpenAIOrchestrator>();
    }
}
```

- [x] **Step 6: Write Program.cs**

`src/LogisticsDashboard.API/Program.cs`:
```csharp
using LogisticsDashboard.API.Endpoints;
using LogisticsDashboard.Application;
using LogisticsDashboard.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

var allowedOrigin = builder.Configuration["CORS_ORIGIN"];
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(policy =>
    {
        if (allowedOrigin is not null)
            policy.WithOrigins(allowedOrigin);
        else
            policy.SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Host == "localhost");

        policy.AllowAnyHeader().AllowAnyMethod();
    }));

var app = builder.Build();

app.UseCors();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapAnalyticsEndpoints();
app.MapAiEndpoints();

app.Run();
```

- [x] **Step 7: Build**

```bash
dotnet build
```
Expected: `Build succeeded.`

---

## Task 9: Frontend Scaffold + API Service Layer

**Files:**
- `frontend/` (Vite + React + TypeScript)
- `frontend/src/api/analyticsApi.ts`
- `frontend/src/api/aiApi.ts`

- [x] **Step 1: Scaffold React app**

```bash
cd frontend
npm create vite@latest . -- --template react-ts
npm install recharts @types/recharts
```

- [x] **Step 2: Set API base URL via env**

`frontend/.env`:
```
VITE_API_URL=http://localhost:5000
```

- [x] **Step 3: Write analyticsApi.ts (Promise chaining — no async/await)**

`frontend/src/api/analyticsApi.ts`:
```typescript
const BASE_URL = import.meta.env.VITE_API_URL as string;

export interface KpiSummaryDto {
  totalRevenue: number;
  totalOrders: number;
  deliveredOrders: number;
  delayedOrders: number;
  onTimeDeliveryRate: number;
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
  methodology: string;
}

export interface ApiError {
  code: string;
  message: string;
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

- [x] **Step 4: Write aiApi.ts (Promise chaining — no async/await)**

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

---

## Task 10: React Custom Hooks + KPI/Chart Components

- [x] **Step 1: Write hooks** (useKpi, useChartData, useForecast, useAiQuery — standard useState + useEffect pattern, Promise chaining, no async/await)

- [x] **Step 2: Write KpiCard, ChartPanel (Recharts BarChart), ForecastChart (Recharts LineChart with historical + forecast lines separated by a ReferenceLine)**

- [x] **Step 3: Build frontend**

```bash
cd frontend && npm run build
```
Expected: `vite build` succeeds with no TypeScript errors.

---

## Task 11: AI Query Box + App Assembly

- [x] **Step 1: Write AiQueryBox component**

`frontend/src/components/AiQueryBox.tsx` — renders a text input + submit button; on answer, displays the text and, if `chartSuggestion` is present, renders a `<ChartPanel chartType={answer.chartSuggestion} />`.

- [x] **Step 2: Assemble App.tsx**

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
    <main style={{ maxWidth: 1200, margin: '0 auto', padding: '32px 20px', fontFamily: 'system-ui, sans-serif' }}>
      <h1 style={{ marginBottom: 8 }}>Logistics Analytics Dashboard</h1>
      <p style={{ color: '#666', marginBottom: 32 }}>
        Explore order data through KPIs, charts, and natural-language queries.
      </p>

      {/* KPI Row */}
      <section aria-label="Key Performance Indicators" style={{ display: 'flex', gap: 16, flexWrap: 'wrap', marginBottom: 40 }}>
        {kpiLoading && <div role="status" aria-busy="true">Loading KPIs…</div>}
        {kpiError && <div role="alert" style={{ color: 'red' }}>{kpiError.message}</div>}
        {kpi && (
          <>
            <KpiCard label="Total Revenue" value={`$${kpi.totalRevenue.toLocaleString()}`} />
            <KpiCard label="Total Orders" value={kpi.totalOrders.toLocaleString()} />
            <KpiCard label="Delivered" value={kpi.deliveredOrders.toLocaleString()} />
            <KpiCard label="Delayed" value={kpi.delayedOrders.toLocaleString()} />
            <KpiCard label="On-Time Rate" value={`${(kpi.onTimeDeliveryRate * 100).toFixed(1)}%`} />
            <KpiCard label="Avg Days to Deliver" value={`${kpi.avgDaysToDeliver}d`} />
          </>
        )}
      </section>

      {/* Charts Grid */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(440px, 1fr))', gap: 32, marginBottom: 40 }}>
        <ChartPanel chartType="revenue_by_region" title="Revenue by Region" valueLabel="USD" />
        <ChartPanel chartType="orders_by_carrier" title="Orders by Carrier" valueLabel="Orders" />
        <ChartPanel chartType="revenue_by_month" title="Revenue by Month" valueLabel="USD" />
        <ChartPanel chartType="status_breakdown" title="Order Status Breakdown" valueLabel="Orders" />
        <ChartPanel chartType="revenue_by_category" title="Revenue by Category" valueLabel="USD" />
      </div>

      {/* Demand Forecast */}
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

- [x] **Step 3: Smoke-test locally**

```bash
# Terminal 1
docker-compose up -d
dotnet run --project src/LogisticsDashboard.API

# Terminal 2
cd frontend && npm run dev
```
Open `http://localhost:5173`. Verify: KPI cards populate, bar charts render, forecast chart shows two lines, AI box accepts a question.

---

## Task 12: Deployment

- [x] **Step 1: Dockerfile** — see Section 7 above (already committed)

- [x] **Step 2: railway.toml**

```toml
[build]
builder = "DOCKERFILE"
dockerfilePath = "Dockerfile"

[deploy]
startCommand = "dotnet LogisticsDashboard.API.dll"
healthcheckPath = "/health"
healthcheckTimeout = 30
```

- [x] **Step 3: Deploy steps**

```
1. Push repo to GitHub.
2. Railway: New Project → Connect GitHub → select repo
   - Add Postgres plugin → copy connection string
   - Set env vars:
       ConnectionStrings__DefaultConnection=<postgres connection string>
       OpenAI__ApiKey=<azure openai api key>
       OpenAI__Endpoint=https://<resource>.openai.azure.com/
       OpenAI__Model=gpt-4.1-mini
       CORS_ORIGIN=https://<your-vercel-app>.vercel.app
   - Run Flyway migrations before first deploy:
       flyway -url=jdbc:postgresql://<host>/<db> -user=<u> -password=<p> migrate
3. Vercel: Import GitHub repo → Framework: Vite
   - Root directory: frontend
   - Set VITE_API_URL=https://<railway-app-url>.railway.app
   - Deploy.
```

---

## Self-Review Against Spec

**Spec coverage check:**

| Requirement | Covered by |
|---|---|
| 4.1 KPI cards (revenue, orders, delivered, delayed, on-time rate, avg days) | Task 5 (GetKpiSummaryQueryHandler), Task 10 (KpiCard) |
| 4.2 Interactive charts (5 chart types) | Task 5 (GetChartDataQueryHandler), Task 10 (ChartPanel + Recharts) |
| 4.3 Natural language queries via Azure OpenAI / SK | Task 7 (OpenAIOrchestrator, LogisticsPlugin, AskAnalyticsQueryHandler), Task 11 (AiQueryBox) |
| 4.4 Dynamic chart generation from AI response | Task 7 (chart_suggestion suffix), Task 11 (AiQueryBox renders ChartPanel on suggestion) |
| AI tools: analytics_query + forecast | Task 7 (LogisticsPlugin [KernelFunction] methods) |
| No raw AI-generated SQL | Task 7 (AnalyticsToolExecutor uses LINQ, not SQL) |
| Flyway migrations | Tasks 1, 2 |
| PostgreSQL + EF Core | Tasks 3, 4 |
| Linear regression forecast | Task 6 (GetForecastQueryHandler) |
| Clean Architecture layer order | Tasks 3–8 (Domain → Application → Infrastructure → API) |
| Minimal APIs only | Task 8 |
| Promise chaining (no async/await) | Tasks 9–11 |
| Deployment | Task 12 |

**Type consistency check:**
- `KpiSummaryDto` record properties (`TotalRevenue`, `TotalOrders`, `DeliveredOrders`, `DelayedOrders`, `OnTimeDeliveryRate`, `AvgDaysToDeliver`) → camelCase JSON → TypeScript `KpiSummaryDto` interface fields match.
- `ChartDataDto.Data` → `data` in TypeScript → `data.data` in ChartPanel.
- `ForecastDto.HistoricalPoints/ForecastPoints/Methodology` → `historicalPoints/forecastPoints/methodology` in TypeScript `ForecastDto`.
- `AiAnswerDto.Answer/Thinking/ChartSuggestion` → `answer/thinking/chartSuggestion` in TypeScript `AiAnswerDto`.
- `AnalyticsToolExecutor.QueryAsync` and `ForecastAsync` are called from `LogisticsPlugin` with typed SK-deserialized parameters — no manual JSON dictionary parsing.
- `GetForecastQueryHandler` is instantiated directly in `AnalyticsToolExecutor.ForecastAsync` — no circular MediatR dispatch.
- Status filter values passed to `QueryAsync` must match lowercase DB values (`delivered`, `delayed`, `in_transit`).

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
