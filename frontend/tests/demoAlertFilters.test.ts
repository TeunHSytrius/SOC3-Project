import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  demoAlertPriorities,
  demoAlertStatuses,
  getDemoAlerts,
  type DemoAlert,
} from '../src/features/demo/demoAlerts.ts';
import {
  DEFAULT_DEMO_ALERT_FILTERS,
  filterAndSortDemoAlerts,
  isInvalidDateRange,
  type DemoAlertFilterValues,
} from '../src/features/demo/demoAlertFilterUtils.ts';
import type { Organization } from '../src/types/soc.ts';

// Local-time timestamps, so the date filters behave the same in every time zone.
function alert(
  number: string,
  priority: DemoAlert['priority'],
  status: DemoAlert['status'],
  [day, hour, minute]: [number, number, number],
  title = 'Melding ' + number,
): DemoAlert {
  return {
    id: number,
    number,
    organizationId: 'org-1',
    organizationName: 'Klant Noord',
    title,
    description: '',
    source: number === 'A3' ? 'Suricata' : 'Microsoft Sentinel',
    priority,
    status,
    receivedAt: new Date(2026, 10, day, hour, minute).toISOString(),
    sourceIp: '192.0.2.1',
  };
}

const alerts: DemoAlert[] = [
  alert('A1', 'Hoog', 'Nieuw', [25, 9, 0], 'Verdachte VPN-aanmelding'),
  alert('A2', 'Kritiek', 'Nieuw', [24, 23, 30]),
  alert('A3', 'Gemiddeld', 'In beoordeling', [24, 0, 15]),
  alert('A4', 'Hoog', 'Afgehandeld', [22, 12, 0]),
  alert('A5', 'Laag', 'Afgehandeld', [20, 8, 0]),
];

function run(search: string, changes: Partial<DemoAlertFilterValues> = {}): string[] {
  return filterAndSortDemoAlerts(alerts, search, { ...DEFAULT_DEMO_ALERT_FILTERS, ...changes }).map(
    (result) => result.number,
  );
}

describe('filterAndSortDemoAlerts', () => {
  test('returns all alerts newest first without filters', () => {
    assert.deepEqual(run(''), ['A1', 'A2', 'A3', 'A4', 'A5']);
  });

  test('searches number, title, organization and source, ignoring case and spaces', () => {
    assert.deepEqual(run('a4'), ['A4']);
    assert.deepEqual(run('  vpn-AANMELDING '), ['A1']);
    assert.deepEqual(run('suricata'), ['A3']);
    assert.equal(run('klant noord').length, 5);
  });

  test('filters on priority', () => {
    assert.deepEqual(run('', { priority: 'Hoog' }), ['A1', 'A4']);
  });

  test('filters on status', () => {
    assert.deepEqual(run('', { status: 'Nieuw' }), ['A1', 'A2']);
    assert.deepEqual(run('', { status: 'In beoordeling' }), ['A3']);
    assert.deepEqual(run('', { status: 'Afgehandeld' }), ['A4', 'A5']);
  });

  test('start date is inclusive from the start of the day', () => {
    assert.deepEqual(run('', { startDate: '2026-11-24' }), ['A1', 'A2', 'A3']);
  });

  test('end date includes the whole day', () => {
    assert.deepEqual(run('', { endDate: '2026-11-24' }), ['A2', 'A3', 'A4', 'A5']);
  });

  test('same start and end date returns that single day', () => {
    assert.deepEqual(run('', { startDate: '2026-11-24', endDate: '2026-11-24' }), ['A2', 'A3']);
  });

  test('combines search, priority, status and period', () => {
    assert.deepEqual(
      run('sentinel', {
        priority: 'Hoog',
        status: 'Afgehandeld',
        startDate: '2026-11-21',
        endDate: '2026-11-25',
      }),
      ['A4'],
    );
  });

  test('returns an empty list when nothing matches', () => {
    assert.deepEqual(run('', { priority: 'Laag', status: 'Nieuw' }), []);
  });

  test('sorts oldest first', () => {
    assert.deepEqual(run('', { sortOrder: 'oldest' }), ['A5', 'A4', 'A3', 'A2', 'A1']);
  });

  test('sorts by priority, newest first within the same priority', () => {
    assert.deepEqual(run('', { sortOrder: 'priority' }), ['A2', 'A1', 'A4', 'A3', 'A5']);
  });

  test('does not change the input list', () => {
    const before = alerts.map((item) => item.number);
    run('', { sortOrder: 'oldest' });
    assert.deepEqual(
      alerts.map((item) => item.number),
      before,
    );
  });
});

describe('isInvalidDateRange', () => {
  test('is invalid only when the end date is before the start date', () => {
    const range = (startDate: string, endDate: string) =>
      isInvalidDateRange({ ...DEFAULT_DEMO_ALERT_FILTERS, startDate, endDate });

    assert.equal(range('2026-11-25', '2026-11-24'), true);
    assert.equal(range('2026-11-24', '2026-11-24'), false);
    assert.equal(range('2026-11-24', ''), false);
    assert.equal(range('', '2026-11-24'), false);
  });
});

describe('catalogs', () => {
  test('cannot be changed at runtime', () => {
    assert.throws(() => (demoAlertPriorities as unknown as string[]).push('Extra'));
    assert.throws(() => (demoAlertStatuses as unknown as string[]).push('Extra'));
    assert.throws(() => {
      (DEFAULT_DEMO_ALERT_FILTERS as DemoAlertFilterValues).sortOrder = 'oldest';
    });
  });
});

describe('getDemoAlerts', () => {
  const organizations = [
    { id: 'a', name: 'Klant A', isActive: true },
    { id: 'b', name: 'Klant B', isActive: true },
    { id: 'c', name: 'Inactief', isActive: false },
  ] as Organization[];

  test('skips inactive organizations and respects the selected organization', () => {
    const all = getDemoAlerts(organizations, '');
    assert.equal(all.length, 16);
    assert.deepEqual([...new Set(all.map((item) => item.organizationId))], ['a', 'b']);

    const selected = getDemoAlerts(organizations, 'b');
    assert.equal(selected.length, 8);
    assert.ok(selected.every((item) => item.organizationId === 'b'));
  });

  test('stays recognizable as demo data and covers every status', () => {
    const all = getDemoAlerts(organizations, '');
    assert.equal(all.length, 16);
    assert.ok(all.every((item) => item.number.startsWith('DEMO-')));
    assert.deepEqual(new Set(all.map((item) => item.status)), new Set(demoAlertStatuses));
  });
});
