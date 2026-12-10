import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  DEFAULT_WORK_QUEUE_FILTERS,
  isInvalidDateRange,
  pageCount,
  priorityKind,
  priorityLabel,
  statusKind,
  statusLabel,
  workQueuePath,
  workQueuePriorities,
  workQueueStatuses,
  type WorkQueueFilterValues,
} from '../src/features/workqueue/workQueue.ts';

function filters(changes: Partial<WorkQueueFilterValues> = {}): WorkQueueFilterValues {
  return { ...DEFAULT_WORK_QUEUE_FILTERS, ...changes };
}

function params(path: string): URLSearchParams {
  assert.ok(path.startsWith('workqueue?'), path);
  return new URLSearchParams(path.slice('workqueue?'.length));
}

describe('werkvoorraad-querystring', () => {
  test('standaard: oudste eerst (FIFO), pagina 1 van 50, geen filters', () => {
    const query = params(workQueuePath(filters()));

    assert.deepEqual(Object.fromEntries(query), { sort: 'oldest', page: '1', pageSize: '50' });
  });

  test('alle filters worden gecombineerd meegestuurd', () => {
    const query = params(
      workQueuePath(
        filters({
          organizationId: 'org-1',
          status: 'UnderReview',
          priority: 'High',
          startDate: '2026-12-01',
          endDate: '2026-12-02',
          sortOrder: 'oldest',
        }),
        3,
        10,
      ),
    );

    assert.equal(query.get('organizationId'), 'org-1');
    assert.equal(query.get('status'), 'UnderReview');
    assert.equal(query.get('priority'), 'High');
    assert.equal(query.get('sort'), 'oldest');
    assert.equal(query.get('page'), '3');
    assert.equal(query.get('pageSize'), '10');
    assert.ok(query.has('from') && query.has('to'));
  });

  test('een gekozen dag beslaat die hele dag in lokale tijd', () => {
    const query = params(
      workQueuePath(filters({ startDate: '2026-03-29', endDate: '2026-03-29' })),
    );
    const from = new Date(query.get('from')!);
    const to = new Date(query.get('to')!);

    assert.deepEqual(
      [from.getFullYear(), from.getMonth(), from.getDate(), from.getHours(), from.getMinutes()],
      [2026, 2, 29, 0, 0],
    );
    assert.deepEqual(
      [
        to.getFullYear(),
        to.getMonth(),
        to.getDate(),
        to.getHours(),
        to.getMinutes(),
        to.getSeconds(),
      ],
      [2026, 2, 29, 23, 59, 59],
    );
    assert.equal(to.getMilliseconds(), 999);
  });

  test('lege filters worden weggelaten', () => {
    const query = params(workQueuePath(filters({ status: '', priority: '', organizationId: '' })));

    assert.equal(query.has('status'), false);
    assert.equal(query.has('priority'), false);
    assert.equal(query.has('organizationId'), false);
    assert.equal(query.has('from'), false);
    assert.equal(query.has('to'), false);
  });

  test('waarden worden URL-veilig gecodeerd', () => {
    const path = workQueuePath(filters({ startDate: '2026-12-01' }));

    assert.ok(!/[+:]/.test(path.slice('workqueue?'.length)), path);
  });
});

describe('werkvoorraad-weergave', () => {
  test('iedere API-status en -prioriteit heeft een Nederlands label', () => {
    for (const status of workQueueStatuses) {
      assert.notEqual(statusLabel(status), status, status);
      assert.ok(statusKind(status));
    }
    for (const priority of workQueuePriorities) {
      assert.ok(priorityLabel(priority), priority);
      assert.ok(priorityKind(priority));
    }
  });

  test('een ontbrekende prioriteit wordt niet als niveau getoond', () => {
    assert.equal(priorityLabel(null), 'Niet vastgesteld');
    assert.equal(priorityKind(null), 'neutral');
  });

  test('ongeldige periode wordt herkend', () => {
    assert.equal(
      isInvalidDateRange(filters({ startDate: '2026-12-02', endDate: '2026-12-01' })),
      true,
    );
    assert.equal(
      isInvalidDateRange(filters({ startDate: '2026-12-01', endDate: '2026-12-01' })),
      false,
    );
    assert.equal(isInvalidDateRange(filters({ startDate: '2026-12-01' })), false);
  });

  test('aantal pagina’s volgt de totale telling van de server', () => {
    assert.equal(pageCount({ items: [], page: 1, pageSize: 25, totalCount: 0 }), 1);
    assert.equal(pageCount({ items: [], page: 1, pageSize: 25, totalCount: 25 }), 1);
    assert.equal(pageCount({ items: [], page: 1, pageSize: 25, totalCount: 26 }), 2);
  });
});
