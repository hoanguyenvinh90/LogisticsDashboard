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
