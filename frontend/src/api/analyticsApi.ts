const BASE_URL = import.meta.env.VITE_API_URL as string;

export interface KpiSummaryDto {
  totalRevenue: number;
  totalOrders: number;
  deliveredOrders: number;
  delayedOrders: number;
  onTimeDeliveryRate: number;
  avgDaysToDeliver: number;
}

export interface ChartDataPoint {
  label: string;
  value: number;
}

export interface ChartDataDto {
  chartType: string;
  data: ChartDataPoint[];
}

export interface ForecastPoint {
  month: string;
  value: number;
}

export interface ForecastDto {
  metric: string;
  historicalPoints: ForecastPoint[];
  forecastPoints: ForecastPoint[];
  methodology: string;
}

export interface ApiError {
  code: string;
  message: string;
}

function handleResponse<T>(res: Response): Promise<T> {
  if (!res.ok) {
    return res.json().then((err: ApiError) => Promise.reject(err));
  }
  return res.json() as Promise<T>;
}

export function fetchKpiSummary(): Promise<KpiSummaryDto> {
  return fetch(`${BASE_URL}/api/kpi`)
    .then((res) => handleResponse<KpiSummaryDto>(res));
}

export function fetchChartData(chartType: string): Promise<ChartDataDto> {
  return fetch(`${BASE_URL}/api/charts/${encodeURIComponent(chartType)}`)
    .then((res) => handleResponse<ChartDataDto>(res));
}

export function fetchForecast(metric: string, periods: number): Promise<ForecastDto> {
  const params = new URLSearchParams({ metric, periods: String(periods) });
  return fetch(`${BASE_URL}/api/forecast?${params.toString()}`)
    .then((res) => handleResponse<ForecastDto>(res));
}
