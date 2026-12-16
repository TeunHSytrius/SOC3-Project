import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  auditFiltersChanged,
  auditFiltersCleared,
  auditLoadReducer,
  auditPagePresentation,
  EMPTY_AUDIT_RESPONSE,
  INITIAL_AUDIT_LOAD_STATE,
  isLatestAuditRequest,
} from '../src/features/admin/auditPageModel.ts';
import { DEFAULT_AUDIT_FILTERS } from '../src/features/admin/auditFilterUtils.ts';
import type { AuditPageResponse } from '../src/types/soc.ts';

function response(items: AuditPageResponse['items'], total = items.length): AuditPageResponse {
  return { items, page: 1, pageSize: 15, total, pageCount: total ? 1 : 0 };
}

describe('AuditPage production state and rendering model', () => {
  test('shows loading until a delayed request succeeds', () => {
    let state = auditLoadReducer(INITIAL_AUDIT_LOAD_STATE, {
      type: 'request',
      requestId: 1,
    });

    assert.equal(auditPagePresentation(false, state, false), 'loading');

    state = auditLoadReducer(state, {
      type: 'success',
      requestId: 1,
      response: response([
        {
          id: 'record-1',
          createdAt: '2026-06-01T10:00:00Z',
          actor: 'system',
          action: 'Ingest',
          organizationId: null,
          target: 'source',
        },
      ]),
    });

    assert.equal(auditPagePresentation(false, state, false), 'records');
    assert.equal(state.response.items[0].action, 'Ingest');
  });

  test('distinguishes no records from filters with no matches', () => {
    const state = {
      ...INITIAL_AUDIT_LOAD_STATE,
      status: 'ready' as const,
      response: response([], 0),
    };

    assert.equal(auditPagePresentation(false, state, false), 'empty');
    assert.equal(auditPagePresentation(false, state, true), 'filtered-empty');
  });

  test('shows errors and denied requests instead of a successful empty state', () => {
    const state = auditLoadReducer(
      { ...INITIAL_AUDIT_LOAD_STATE, status: 'ready', response: response([]) },
      { type: 'failure', requestId: 0, error: 'Je hebt geen toegang tot dit onderdeel.' },
    );

    assert.equal(auditPagePresentation(false, state, false), 'error');
    assert.notEqual(auditPagePresentation(false, state, false), 'empty');
    assert.equal(state.error, 'Je hebt geen toegang tot dit onderdeel.');
  });

  test('retry starts a new loading request and can recover', () => {
    const failed = auditLoadReducer(INITIAL_AUDIT_LOAD_STATE, {
      type: 'failure',
      requestId: 1,
      error: 'Serverfout',
    });
    const retrying = auditLoadReducer(failed, { type: 'request', requestId: 2 });
    assert.equal(auditPagePresentation(false, retrying, false), 'loading');

    const recovered = auditLoadReducer(retrying, {
      type: 'success',
      requestId: 2,
      response: response([]),
    });
    assert.equal(auditPagePresentation(false, recovered, false), 'empty');
  });

  test('late responses cannot replace a newer filter response', () => {
    const latest = auditLoadReducer(INITIAL_AUDIT_LOAD_STATE, {
      type: 'request',
      requestId: 2,
    });
    const unchanged = auditLoadReducer(latest, {
      type: 'success',
      requestId: 1,
      response: response([]),
    });

    assert.equal(isLatestAuditRequest(1, 2), false);
    assert.equal(unchanged, latest);
    assert.equal(unchanged.status, 'loading');
  });

  test('filter changes reset pagination and clearing filters resets search and values', () => {
    const changed = auditFiltersChanged(
      { ...DEFAULT_AUDIT_FILTERS, actor: 'system' },
      { action: 'Login' },
    );
    assert.equal(changed.page, 1);
    assert.equal(changed.filters.actor, 'system');
    assert.equal(changed.filters.action, 'Login');

    const cleared = auditFiltersCleared();
    assert.equal(cleared.page, 1);
    assert.equal(cleared.search, '');
    assert.deepEqual(cleared.filters, DEFAULT_AUDIT_FILTERS);
  });

  test('records with missing historical fields remain renderable', () => {
    const state = auditLoadReducer(INITIAL_AUDIT_LOAD_STATE, {
      type: 'success',
      requestId: 0,
      response: response([
        {
          id: 'historic',
          createdAt: '2024-01-01T00:00:00Z',
          actor: '',
          action: 'Legacy action',
          organizationId: null,
          target: null,
        },
      ]),
    });

    assert.equal(auditPagePresentation(false, state, false), 'records');
    assert.equal(state.response.items[0].actor, '');
    assert.equal(state.response.items[0].result, undefined);
  });
});
