import { useEffect, useState } from 'react';
import { fetchForecast } from '../api/analyticsApi';
import type { ForecastDto, ApiError } from '../api/analyticsApi';

interface UseForecastState {
  data: ForecastDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useForecast(metric: string, periods: number): UseForecastState {
  const [state, setState] = useState<UseForecastState>({ data: null, loading: true, error: null });

  useEffect(() => {
    setState({ data: null, loading: true, error: null });
    fetchForecast(metric, periods)
      .then((data) => setState({ data, loading: false, error: null }))
      .catch((error: ApiError) => setState({ data: null, loading: false, error }));
  }, [metric, periods]);

  return state;
}
