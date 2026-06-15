import { useEffect, useState } from 'react';
import { fetchChartData } from '../api/analyticsApi';
import type { ChartDataDto, ApiError } from '../api/analyticsApi';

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
