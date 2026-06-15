import { useEffect, useState } from 'react';
import { fetchKpiSummary } from '../api/analyticsApi';
import type { KpiSummaryDto, ApiError } from '../api/analyticsApi';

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
