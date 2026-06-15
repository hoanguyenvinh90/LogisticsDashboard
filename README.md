# Logistics Analytics Dashboard

An AI-powered analytics dashboard for logistics data. Users can explore order metrics through KPI cards and charts, ask natural-language questions, and view demand forecasts — all backed by a 400-row dataset loaded into PostgreSQL.

**Live app:** `[deployed frontend URL]`  
**API:** `[deployed API URL]`

---

## Setup

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9)
- [Node.js 20+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for local Postgres)

### 1. Clone and configure environment

```bash
git clone https://github.com/hoanguyenvinh90/LogisticsDashboard.git
cd logistics-dashboard
cp .env.example .env
```

Edit `.env` and fill in the required values (see [Environment Variables](#environment-variables) below).

### 2. Start the database

```bash
docker-compose up -d
```

This starts a Postgres instance on port 5433 and automatically runs the two Flyway migrations:
- `V1__create_logistics_schema.sql` — creates the `logistics_orders` table
- `V2__seed_logistics_data.sql` — seeds all 400 orders

Wait for the `flyway` container to exit successfully before starting the API.

### 3. Run the backend API

```bash
dotnet run --project src/LogisticsDashboard.API
```

The API listens on `https://localhost:7157`. Health check: `GET /health`.

### 4. Run the frontend

```bash
cd frontend
npm install
npm run dev
```

Opens at `http://localhost:5173`. Set `VITE_API_URL=https://localhost:7157` in `frontend/.env`.

### 5. Run the tests

```bash
dotnet test tests/LogisticsDashboard.Application.Tests
```

Tests use EF Core InMemory — no database or Azure OpenAI credentials required. Covers all Application-layer aggregation logic (KPI, charts, forecast) and the `AnalyticsToolExecutor` JSON output (28 tests).

---

## Environment Variables

### Backend (`.env` / environment)

| Variable | Description | Example |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Npgsql connection string | `Host=localhost;Port=5433`;Database=logistics_db;Username=logistics;Password=logistics123` |
| `OpenAI__ApiKey` | Azure OpenAI API key | `sk-...` |
| `OpenAI__Endpoint` | Azure OpenAI endpoint URL | `https://{resource}.openai.azure.com/` |
| `OpenAI__Model` | Azure OpenAI deployment name | `gpt-4.1-mini` |
| `CORS_ORIGIN` | Allowed frontend origin | `https://your-app.vercel.app` |

### Frontend (`frontend/.env`)

| Variable | Description | Example |
|---|---|---|
| `VITE_API_URL` | Backend API base URL | `http://localhost:5000` |

---

## Architecture

### System Overview

```
CSV Dataset (400 rows)
       │
       ▼
Flyway Migrations → PostgreSQL (logistics_orders)
                           │
                    EF Core (read-only)
                           │
             .NET 9 Application Layer (CQRS / MediatR)
             ├── GetKpiSummaryQuery     → KpiSummaryDto
             ├── GetChartDataQuery      → ChartDataDto
             ├── GetForecastQuery       → ForecastDto
             └── AskAnalyticsQuery      → AiAnswerDto
                           │
             ASP.NET Core Minimal API
             ├── GET  /api/kpi
             ├── GET  /api/charts/{type}
             ├── GET  /api/forecast?metric=&periods=
             └── POST /api/ai/ask
                           │
             React + TypeScript SPA (Recharts)
```

### Key Design Decisions

**Clean Architecture with CQRS.** The backend is split into four projects — Domain, Application, Infrastructure, API — with dependency flow strictly from outer to inner. No business logic lives in endpoints; endpoints are thin wrappers that dispatch MediatR queries and return the result.

**Flyway over EF Migrations.** Schema is owned by versioned SQL scripts (`db/migration/`), not by EF Core. EF Core is used only for querying. This keeps the migration history auditable and independent of the ORM.

**In-memory aggregation.** All query handlers load the full `logistics_orders` table and aggregate in LINQ. For this 400-row dataset, a single `ToListAsync()` is faster and simpler than composing complex EF Core expressions per query type. This would change at scale.

**Semantic Kernel for AI orchestration.** The AI layer uses Microsoft Semantic Kernel with Azure OpenAI (gpt-4.1-mini). Two Kernel functions (`analytics_query`, `forecast`) are registered as a plugin. When the user asks a question, SK's auto-invoke loop calls the appropriate functions and feeds results back to the model for synthesis. The model is instructed never to generate data from memory.

**Public endpoints.** Authentication is not implemented. All API routes are open. Auth0 was considered (the project references it) but not enabled.

### Data Flow

**Dashboard load:**
```
Browser → GET /api/kpi, /api/charts/{type}, /api/forecast
       → MediatR dispatches query handlers
       → EF Core loads orders from Postgres
       → LINQ aggregation → DTO → JSON response
       → React renders KPI cards, bar charts, line chart
```

**AI question:**
```
User types question → POST /api/ai/ask { question }
    → AskAnalyticsQueryHandler → OpenAIOrchestrator.AskAsync
    → Semantic Kernel sends question + tool definitions to Azure OpenAI
    → Model issues function call(s): analytics_query and/or forecast
    → SK auto-invokes LogisticsPlugin → AnalyticsToolExecutor → EF Core
    → Tool results appended to conversation
    → Model generates final text answer
    → Response parsed for optional chart suggestion JSON suffix
    → AiAnswerDto { answer, thinking, chartSuggestion } → frontend
    → If chartSuggestion present: ChartPanel fetches chart data from /api/charts/{type}
```

---

## AI Approach

### How Questions Are Interpreted

The model receives a system prompt establishing its role as a logistics analytics assistant with access to a ~400-order dataset. The prompt instructs it to always call a tool before answering and never fabricate data.

Two tools are exposed via Semantic Kernel's `LogisticsPlugin`:

**`analytics_query`** — for any descriptive or diagnostic question:
- Parameters: `metric` (required), `group_by` (optional), plus filters `region`, `carrier`, `status`
- Supported metrics: `total_revenue`, `order_count`, `avg_order_value`, `delivery_rate`, `avg_days_to_deliver`
- Supported group-by dimensions: `region`, `carrier`, `product_category`, `warehouse`, `status`, `month`
- Returns aggregated JSON; the model narrates the result

**`forecast`** — for predictive questions:
- Parameters: `metric` (`total_revenue` or `order_count`), `periods` (1–12 months)
- Computes least-squares linear regression on monthly aggregates
- Returns historical points, forecast points, and a methodology description

### How Tools Are Selected

Semantic Kernel uses `AutoInvokeKernelFunctions` — the model decides which tools to call based on the question. For compound questions (e.g., "top carriers by revenue and forecast for next 3 months"), the model can call multiple tools in a single conversation turn before composing the final answer.

After answering, the model may append a `{"chart_suggestion": "<type>"}` JSON tag to indicate which pre-built chart best visualizes the result. The frontend detects this suffix, strips it from the displayed answer, and renders the corresponding chart panel.

---

## Assumptions & Simplifications

- **Single static dataset.** All data is from 2025. No ingestion pipeline; the seed migration is the data source.
- **Status values are lowercase.** The dataset uses `delivered`, `delayed`, `in_transit` — not title-case. KPI calculations filter on lowercase strings.
- **No date-range filtering in AI tools.** The `analytics_query` tool supports filtering by region, carrier, and status but not by date. Date-based questions (e.g., "orders last month") require the model to rely on the full dataset being from 2025.
- **In-memory aggregation.** No database-side aggregation; all LINQ runs after loading the full table.
- **No authentication.** All endpoints are public.
- **Five fixed chart types.** Chart panels are pre-defined; the AI selects among them via `chart_suggestion`. It cannot render arbitrary chart configurations.
- **`orders_by_carrier` chart shows order count, not revenue.** When the AI answers a revenue-by-carrier question, it may suggest this chart, which renders a count-based bar chart — a semantic mismatch between the answer and the visualization.

---

## Limitations

- Date range filtering is not supported in AI tool calls. Questions like "delayed orders in Q2" return results across the full 2025 dataset.
- The forecast uses simple linear regression; it does not account for seasonality, promotions, or external factors.
- The forecast tool supports only `total_revenue` and `order_count` metrics.
- No inventory recommendations are generated from the forecast output.
- AI answers may suggest a chart that only partially represents the answer (e.g., `orders_by_carrier` for a revenue query).
- No query history, caching, or streaming — each question starts a fresh conversation.
- No handling for ambiguous queries; the model does its best but may call the wrong tool or metric.
- The `Methodology` field in forecast responses is informational only; no confidence intervals are computed.

---

## Future Improvements

- **Date filtering in AI tools.** Add `date_from` / `date_to` parameters to `analytics_query` so the model can answer time-bounded questions accurately.
- **`revenue_by_carrier` chart type.** The current `orders_by_carrier` chart shows order count. A revenue-by-carrier variant would align better with the AI's most common carrier queries.
- **Inventory recommendations.** Extend the `forecast` tool to return a recommended buffer stock quantity based on the projected demand plus a configurable safety margin.
- **Query history.** Persist AI questions and answers per session so users can scroll back through prior results.
- **Caching.** Cache KPI, chart, and forecast responses (short TTL) to avoid repeated full-table scans.
- **Auth0 integration.** The infrastructure DI is structured to support `RequireAuthorization()` on endpoint groups; adding Auth0 would require wiring `AddAuthentication().AddJwtBearer(...)` and providing test credentials.
- **Streaming AI responses.** Replace `GetChatMessageContentAsync` with a streaming variant so long answers appear progressively in the UI.
- **Seasonal forecasting.** Replace linear regression with an exponential smoothing or Holt-Winters model to capture seasonality in the order data.
