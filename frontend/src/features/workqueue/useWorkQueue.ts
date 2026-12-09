import { useEffect, useState } from 'react';
import { loadWorkQueue } from '../../services/workQueueService';
import { workQueuePath, type WorkQueueFilterValues, type WorkQueuePage } from './workQueue';

export type WorkQueueState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; data: WorkQueuePage };

// Loads one page from the API. A response for an older query is ignored.
export function useWorkQueue(
  filters: WorkQueueFilterValues,
  page: number,
  pageSize: number,
  enabled = true,
) {
  const [result, setResult] = useState<{ key: string; state: WorkQueueState }>({
    key: '',
    state: { status: 'idle' },
  });
  const [attempt, setAttempt] = useState(0);
  const key = enabled ? `${workQueuePath(filters, page, pageSize)}#${attempt}` : '';

  useEffect(() => {
    if (!key) {
      return;
    }

    let current = true;
    loadWorkQueue(filters, page, pageSize).then(
      (data) => current && setResult({ key, state: { status: 'ready', data } }),
      (error: unknown) =>
        current &&
        setResult({
          key,
          state: {
            status: 'error',
            message: error instanceof Error ? error.message : 'Onbekende fout.',
          },
        }),
    );

    return () => {
      current = false;
    };
    // The key captures every input of the request.
  }, [key]);

  const state: WorkQueueState = !key
    ? { status: 'idle' }
    : result.key === key
      ? result.state
      : { status: 'loading' };

  return { state, retry: () => setAttempt((value) => value + 1) };
}
