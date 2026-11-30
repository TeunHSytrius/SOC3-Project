import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  DEFAULT_AUDIT_FILTERS,
  filterAuditEntries,
} from '../src/features/admin/auditFilterUtils.ts';
import type { AuditRow } from '../src/types/soc.ts';
import { localDate } from '../src/utils/date.ts';

describe('localDate', () => {
  test('returns the local calendar date as yyyy-mm-dd', () => {
    assert.equal(localDate(new Date(2026, 0, 5, 23, 59).toISOString()), '2026-01-05');
    assert.equal(localDate(new Date(2026, 11, 31, 0, 0).toISOString()), '2026-12-31');
  });
});

describe('filterAuditEntries date filters', () => {
  function entry(id: string, day: number, hour: number): AuditRow {
    return {
      id,
      createdAt: new Date(2026, 10, day, hour, 0).toISOString(),
      actor: 'teun@soc.demo',
      action: 'Login',
      organizationId: null,
      target: null,
    };
  }

  const entries = [
    entry('E1', 25, 9),
    entry('E2', 24, 23),
    entry('E3', 24, 0),
    entry('E4', 22, 12),
  ];

  function run(startDate: string, endDate: string): string[] {
    return filterAuditEntries(
      entries,
      '',
      { ...DEFAULT_AUDIT_FILTERS, startDate, endDate },
      () => '',
    ).map((result) => result.id);
  }

  test('start date is inclusive', () => {
    assert.deepEqual(run('2026-11-24', ''), ['E1', 'E2', 'E3']);
  });

  test('end date includes the whole day', () => {
    assert.deepEqual(run('', '2026-11-24'), ['E2', 'E3', 'E4']);
  });

  test('same start and end date returns that single day', () => {
    assert.deepEqual(run('2026-11-24', '2026-11-24'), ['E2', 'E3']);
  });
});
