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
  if (error) return <div role="alert" style={{ color: 'red' }}>{error.message}</div>;
  if (!data) return null;

  const boundary = data.historicalPoints[data.historicalPoints.length - 1]?.month;
  const combined = [
    ...data.historicalPoints.map((p) => ({ month: p.month, historical: p.value, forecast: null as number | null })),
    ...data.forecastPoints.map((p) => ({ month: p.month, historical: null as number | null, forecast: p.value })),
  ];

  return (
    <section aria-label={`${metric} forecast`} style={{ marginBottom: 32 }}>
      <h3 style={{ marginBottom: 4 }}>Forecast — {metric.replace(/_/g, ' ')} ({periods} months ahead)</h3>
      <p style={{ fontSize: 12, color: '#888', marginTop: 0, marginBottom: 12 }}>{data.methodology}</p>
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
          <Line type="monotone" dataKey="historical" stroke="#4f6ef7" dot={false} strokeWidth={2} name="Historical" connectNulls={false} />
          <Line type="monotone" dataKey="forecast" stroke="#f77c4f" dot={{ r: 4 }} strokeWidth={2} strokeDasharray="6 3" name="Forecast" connectNulls={false} />
        </LineChart>
      </ResponsiveContainer>
    </section>
  );
};
