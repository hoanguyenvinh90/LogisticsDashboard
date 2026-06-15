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
  if (error) return <div role="alert" style={{ color: 'red' }}>{error.message}</div>;
  if (!data || data.data.length === 0) return <div>No data available.</div>;

  return (
    <section aria-label={title} style={{ marginBottom: 32 }}>
      <h3 style={{ marginBottom: 12 }}>{title}</h3>
      <ResponsiveContainer width="100%" height={260}>
        <BarChart data={data.data} margin={{ top: 4, right: 16, left: 0, bottom: 40 }}>
          <CartesianGrid strokeDasharray="3 3" />
          <XAxis dataKey="label" angle={-35} textAnchor="end" tick={{ fontSize: 12 }} />
          <YAxis tick={{ fontSize: 12 }} />
          <Tooltip formatter={(v) => [`${v}`, valueLabel]} />
          <Bar dataKey="value" fill="#4f6ef7" radius={[4, 4, 0, 0]} />
        </BarChart>
      </ResponsiveContainer>
    </section>
  );
};
