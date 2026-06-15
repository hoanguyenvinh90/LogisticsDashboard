const BASE_URL = import.meta.env.VITE_API_URL as string;

export interface AiAnswerDto {
  answer: string;
  thinking: string | null;
  chartSuggestion: string | null;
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

export function askAi(question: string): Promise<AiAnswerDto> {
  return fetch(`${BASE_URL}/api/ai/ask`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ question }),
  }).then((res) => handleResponse<AiAnswerDto>(res));
}
