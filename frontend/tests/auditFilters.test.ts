import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  buildAuditQueryParams,
  DEFAULT_AUDIT_FILTERS,
  filterAuditEntries,
} from '../src/features/admin/auditFilterUtils.ts';
import type { AuditRow } from '../src/types/soc.ts';

describe('audit filter API parameters', () => {
  test('combined filters and pagination are sent to the backend', () => {
    const params = buildAuditQueryParams(
      'login',
      {
        ...DEFAULT_AUDIT_FILTERS,
        actor: 'system',
        action: 'Login',
        customer: '00000000-0000-0000-0000-000000000001',
        result: 'denied',
        startDate: '2026-01-01',
        endDate: '2026-01-31',
        sortOrder: 'oldest',
      },
      3,
      25,
    );

    assert.equal(params.get('search'), 'login');
    assert.equal(params.get('actor'), 'system');
    assert.equal(params.get('action'), 'Login');
    assert.equal(params.get('organization'), '00000000-0000-0000-0000-000000000001');
    assert.equal(params.get('result'), 'denied');
    assert.equal(params.get('startDate'), '2026-01-01');
    assert.equal(params.get('endDate'), '2026-01-31');
    assert.equal(params.get('sort'), 'oldest');
    assert.equal(params.get('page'), '3');
    assert.equal(params.get('pageSize'), '25');
  });

  test('empty filters omit optional API parameters', () => {
    const params = buildAuditQueryParams('', DEFAULT_AUDIT_FILTERS, 1, 15);
    assert.deepEqual([...params.keys()], ['page', 'pageSize', 'sort']);
  });
});

describe('historical audit result filtering', () => {
  test('missing historical results are shown as unknown', () => {
    const entry: AuditRow = {
      id: '1',
      createdAt: '2026-01-01T00:00:00Z',
      actor: 'unknown',
      action: 'Historisch',
      organizationId: null,
      target: null,
      result: null,
    };

    assert.equal(
      filterAuditEntries([entry], '', { ...DEFAULT_AUDIT_FILTERS, result: 'unknown' }, () => '')
        .length,
      1,
    );
  });
});
