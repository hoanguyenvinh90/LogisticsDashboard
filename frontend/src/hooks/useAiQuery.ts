import { useState } from 'react';
import { askAi } from '../api/aiApi';
import type { AiAnswerDto, ApiError } from '../api/aiApi';

interface UseAiQueryState {
  answer: AiAnswerDto | null;
  loading: boolean;
  error: ApiError | null;
}

export function useAiQuery(): UseAiQueryState & { submit: (question: string) => void } {
  const [state, setState] = useState<UseAiQueryState>({ answer: null, loading: false, error: null });

  function submit(question: string): void {
    setState({ answer: null, loading: true, error: null });
    askAi(question)
      .then((answer) => setState({ answer, loading: false, error: null }))
      .catch((error: ApiError) => setState({ answer: null, loading: false, error }));
  }

  return { ...state, submit };
}
