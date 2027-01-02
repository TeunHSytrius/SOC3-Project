import { useEffect, useState } from 'react';
import { ApiError } from '../../services/api';
import { loadClassification } from '../../services/classificationService';
import { loadExecution } from '../../services/executionService';
import { loadWorkQueue, loadWorkQueueDetail } from '../../services/workQueueService';
import type { AlertClassification } from './classification';
import type { TicketExecution } from './execution';
import {
  workQueuePath,
  type WorkQueueDetail,
  type WorkQueueFilterValues,
  type WorkQueuePage,
} from './workQueue';

export type LoadState<T> =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'error'; message: string; httpStatus: number }
  | { status: 'ready'; data: T };

// Loads once per key. A response for an older key is ignored.
function useLoad<T>(key: string, load: () => Promise<T>) {
  const [result, setResult] = useState<{ key: string; state: LoadState<T> }>({
    key: '',
    state: { status: 'idle' },
  });
  const [attempt, setAttempt] = useState(0);
  const fullKey = key ? `${key}#${attempt}` : '';

  useEffect(() => {
    if (!fullKey) {
      return;
    }

    let current = true;
    load().then(
      (data) => current && setResult({ key: fullKey, state: { status: 'ready', data } }),
      (error: unknown) =>
        current &&
        setResult({
          key: fullKey,
          state: {
            status: 'error',
            message: error instanceof Error ? error.message : 'Onbekende fout.',
            httpStatus: error instanceof ApiError ? error.status : 0,
          },
        }),
    );

    return () => {
      current = false;
    };
    // The key captures every input of the request.
  }, [fullKey]);

  const state: LoadState<T> = !fullKey
    ? { status: 'idle' }
    : result.key === fullKey
      ? result.state
      : { status: 'loading' };

  return { state, retry: () => setAttempt((value) => value + 1) };
}

export function useWorkQueue(
  filters: WorkQueueFilterValues,
  page: number,
  pageSize: number,
  enabled = true,
) {
  return useLoad<WorkQueuePage>(enabled ? workQueuePath(filters, page, pageSize) : '', () =>
    loadWorkQueue(filters, page, pageSize),
  );
}

export function useWorkQueueDetail(selection: { organizationId: string; alertId: string } | null) {
  return useLoad<WorkQueueDetail>(
    selection ? `detail/${selection.organizationId}/${selection.alertId}` : '',
    () => loadWorkQueueDetail(selection!.organizationId, selection!.alertId),
  );
}

export function useClassification(organizationId: string, alertId: string) {
  return useLoad<AlertClassification>(`classification/${organizationId}/${alertId}`, () =>
    loadClassification(organizationId, alertId),
  );
}

export function useExecution(organizationId: string, alertId: string) {
  return useLoad<TicketExecution>(`execution/${organizationId}/${alertId}`, () =>
    loadExecution(organizationId, alertId),
  );
}
