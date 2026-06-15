# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

### Backend (.NET 9)
```bash
dotnet build                                          # build all projects
dotnet run --project src/LogisticsDashboard.API      # run the API (http://localhost:5000)
dotnet test tests/LogisticsDashboard.Application.Tests                                               # run all 28 unit tests
dotnet test tests/LogisticsDashboard.Application.Tests --filter "ClassName=GetForecastQueryHandlerTests"   # single class
dotnet test tests/LogisticsDashboard.Application.Tests --filter "FullyQualifiedName~LinearTrend"           # single test
```

### Frontend (React + TypeScript)
```bash
cd frontend
npm install        # install dependencies
npm run dev        # Vite dev server (http://localhost:5173)
npm run build      # tsc + vite build
```

### Local Database
```bash
docker-compose up -d      # starts Postgres on :5432 and runs Flyway migrations automatically
docker-compose down       # stop
```

The API needs these env vars (copy `.env.example` to `.env`):
- `ConnectionStrings__DefaultConnection` — Postgres connection string
- `OpenAI__ApiKey` — Azure OpenAI API key
- `OpenAI__Endpoint` — Azure OpenAI endpoint (default in `appsettings.json`: `https://openai-agi-dev.openai.azure.com/`)
- `OpenAI__Model` — deployment name (default: `gpt-4.1-mini`)
- `CORS_ORIGIN` — frontend origin for CORS (optional; defaults to `localhost`)

Frontend needs `VITE_API_URL` in `frontend/.env`.

## Architecture

```
CSV (400 rows)
    │
    ▼
Flyway migrations (db/migration/) → PostgreSQL (logistics_orders table)
                        │
                EF Core (read-only, no EF migrations)
                        │
              Application layer (CQRS via MediatR)
              ├── Analytics/Queries: GetKpiSummary, GetChartData, GetForecast
              └── AI/Queries: AskAnalytics → IOpenAIOrchestrator
                        │
              Minimal API endpoints (no controllers)
              ├── GET  /api/kpi
              ├── GET  /api/charts/{type}
              ├── GET  /api/forecast?metric=&periods=
              └── POST /api/ai/ask
                        │
              React SPA (Promise chains, Recharts)
```

**Layer rules:** Domain ← Application ← Infrastructure ← API. The Application layer defines `ILogisticsDbContext` and `IOpenAIOrchestrator`; Infrastructure implements them. No business logic in endpoints.

### AI Orchestration (Semantic Kernel)

The AI flow uses **Semantic Kernel with Azure OpenAI**, not the Anthropic SDK (the `docs/` plan describes Claude but the implementation diverged to SK).

`OpenAIOrchestrator` (Infrastructure) → registered as `IOpenAIOrchestrator` (scoped):
1. Imports `LogisticsPlugin` into the SK `Kernel` on every `AskAsync` call
2. Sends the question to the model with `ToolCallBehavior.AutoInvokeKernelFunctions`
3. SK auto-invokes `analytics_query` and/or `forecast` tools as needed
4. Parses the final response for an optional `{"chart_suggestion":"<type>"}` JSON suffix

`LogisticsPlugin` (Infrastructure) wraps `AnalyticsToolExecutor` (Application):
- `analytics_query(metric, groupBy?, region?, carrier?, status?)` — LINQ aggregates over all orders
- `forecast(metric, periods)` — delegates to `GetForecastQueryHandler` (linear regression)

`AnalyticsToolExecutor` lives in Application (no SK dependency) and is safe to call directly from tests.

### Database & Migrations

Schema is managed **exclusively by Flyway** (`db/migration/V{n}__{desc}.sql`). Never run `dotnet ef migrations add`. EF Core is used for querying only; `LogisticsOrderConfiguration` maps to the existing `logistics_orders` table.

All query handlers call `_db.LogisticsOrders.ToListAsync()` and then filter/aggregate in-memory — intentional for this 400-row dataset, not a bug.

### Key Data Contracts

**Status values in the database are lowercase:** `delivered`, `delayed`, `in_transit`. The KPI handler filters on `"delivered"` and `"delayed"` (lowercase).

**`KpiSummaryDto`** fields: `TotalRevenue`, `TotalOrders`, `DeliveredOrders`, `DelayedOrders`, `OnTimeDeliveryRate`, `AvgDaysToDeliver`.

**`ForecastDto`** fields: `Metric`, `HistoricalPoints`, `ForecastPoints`, `Methodology`. The `Methodology` string describes the regression parameters.

**Chart types** accepted by `GET /api/charts/{type}` and by the AI's `chart_suggestion`:
`revenue_by_region`, `orders_by_carrier`, `revenue_by_month`, `status_breakdown`, `revenue_by_category`.
Note: `orders_by_carrier` returns **order count** (not revenue) — relevant when the AI suggests it in response to a revenue-by-carrier question.

### Test Project

`tests/LogisticsDashboard.Application.Tests` covers all Application-layer query handlers and `AnalyticsToolExecutor` (28 tests total).

- **Test double:** `TestDbContext` (defined in the test project) implements `ILogisticsDbContext` using the EF Core InMemory provider — no mocking library, no Infrastructure dependency.
- **Isolation:** `DbContextFactory.Create(orders)` seeds a fresh in-memory store per test (`Guid.NewGuid()` database name).
- `OpenAIOrchestrator` and `LogisticsPlugin` are not tested here (require live Azure OpenAI).

### Frontend Conventions

- **No `async/await`** anywhere in the frontend — use `.then()/.catch()` Promise chains exclusively.
- All API calls go through `frontend/src/api/analyticsApi.ts` and `aiApi.ts`.
- Hooks (`useKpi`, `useChartData`, `useForecast`, `useAiQuery`) own loading/error state and call the API modules.
- Components are purely presentational; they receive data via hooks.

### Build Constraints

`Directory.Build.props` sets `TreatWarningsAsErrors=true` for all projects. The only suppressed warning is `SKEXP0010` (SK experimental API). Unused `using` directives will break the build.

### Deployment

- **Backend:** Railway via `Dockerfile` (publishes `LogisticsDashboard.API`), listens on port 8080
- **Database:** Railway managed Postgres + Flyway run as a pre-deploy step
- **Frontend:** Vercel, set `VITE_API_URL` to the Railway service URL
- Health check: `GET /health` → `{ status: "healthy" }`
