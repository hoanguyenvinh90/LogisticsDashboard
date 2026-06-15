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
          placeholder="e.g. Which carrier has the highest delay rate?"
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
          <div style={{
            background: '#f8f9ff',
            border: '1px solid #d0d7ff',
            borderRadius: 8,
            padding: '14px 18px',
            marginBottom: 16,
            lineHeight: 1.6,
            whiteSpace: 'pre-wrap',
          }}>
            {answer.answer}
          </div>

          {answer.thinking && (
            <details style={{ marginBottom: 12 }}>
              <summary style={{ cursor: 'pointer', fontSize: 13, color: '#666' }}>
                View reasoning
              </summary>
              <pre style={{
                fontSize: 12, background: '#f0f0f0', padding: 12,
                borderRadius: 6, whiteSpace: 'pre-wrap', marginTop: 8,
              }}>
                {answer.thinking}
              </pre>
            </details>
          )}

          {answer.chartSuggestion && (
            <ChartPanel
              chartType={answer.chartSuggestion}
              title={`Chart: ${answer.chartSuggestion.replace(/_/g, ' ')}`}
            />
          )}
        </div>
      )}
    </section>
  );
};
