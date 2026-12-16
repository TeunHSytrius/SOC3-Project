import type { AuditPageResponse } from '../../types/soc';
import { DEFAULT_AUDIT_FILTERS, type AuditFilterValues } from './auditFilterUtils';

export interface AuditLoadState {
  requestId: number;
  status: 'loading' | 'ready' | 'error';
  response: AuditPageResponse;
  error: string | null;
}

export type AuditLoadAction =
  | { type: 'request'; requestId: number }
  | { type: 'success'; requestId: number; response: AuditPageResponse }
  | { type: 'failure'; requestId: number; error: string };

export type AuditPagePresentation =
  | 'invalid-period'
  | 'loading'
  | 'error'
  | 'empty'
  | 'filtered-empty'
  | 'records';

export const EMPTY_AUDIT_RESPONSE: AuditPageResponse = {
  items: [],
  page: 1,
  pageSize: 15,
  total: 0,
  pageCount: 1,
};

export const INITIAL_AUDIT_LOAD_STATE: AuditLoadState = {
  requestId: 0,
  status: 'loading',
  response: EMPTY_AUDIT_RESPONSE,
  error: null,
};

export function auditLoadReducer(state: AuditLoadState, action: AuditLoadAction): AuditLoadState {
  if (action.type === 'request') {
    return {
      ...state,
      requestId: action.requestId,
      status: 'loading',
      error: null,
    };
  }

  if (action.requestId !== state.requestId) return state;

  if (action.type === 'success') {
    return {
      ...state,
      status: 'ready',
      response: action.response,
      error: null,
    };
  }

  return { ...state, status: 'error', error: action.error };
}

export function auditPagePresentation(
  invalidPeriod: boolean,
  state: AuditLoadState,
  hasFilters: boolean,
): AuditPagePresentation {
  if (invalidPeriod) return 'invalid-period';
  if (state.status === 'loading') return 'loading';
  if (state.status === 'error') return 'error';
  if (state.response.total > 0) return 'records';
  return hasFilters ? 'filtered-empty' : 'empty';
}

export function auditFiltersChanged(
  filters: AuditFilterValues,
  changes: Partial<AuditFilterValues>,
) {
  return { filters: { ...filters, ...changes }, page: 1 };
}

export function auditFiltersCleared() {
  return { filters: { ...DEFAULT_AUDIT_FILTERS }, page: 1, search: '' };
}

export function isLatestAuditRequest(requestId: number, latestRequestId: number): boolean {
  return requestId === latestRequestId;
}
