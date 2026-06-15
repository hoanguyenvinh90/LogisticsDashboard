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
