import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  SLOW_LOAD_MS,
  detailLoadingLabel,
  historyOriginLabel,
  investigationStatusLabel,
  ocsfFieldLabel,
  ocsfTimestamp,
  isBeyondResultWindow,
  pageCount,
  parseSelection,
  responsibleLabel,
  selectionKey,
  sortHistoryOldestFirst,
  ticketStatusLabel,
} from '../src/features/workqueue/workQueue.ts';

// Migrated from the US-05A demo tests (demoAlertDetails.test.ts). Lookup by unknown ID and
// customer isolation moved to the backend: see WorkQueueTests in Soc.Tests.

const org = '11111111-2222-3333-4444-555555555555';
const alert = 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee';

describe('sortHistoryOldestFirst (timeline)', () => {
  test('orders events from old to new without changing the input', () => {
    const history = [
      { at: '2026-11-20T12:00:00.000Z', actor: 'Analist', text: 'Derde' },
      { at: '2026-11-20T10:00:00.000Z', actor: 'Systeem', text: 'Eerste' },
      { at: '2026-11-20T11:00:00.000Z', actor: 'Analist', text: 'Tweede' },
    ];

    assert.deepEqual(
      sortHistoryOldestFirst(history).map((event) => event.text),
      ['Eerste', 'Tweede', 'Derde'],
    );
    assert.equal(history[0].text, 'Derde');
  });

  test('returns an empty list when there is no history', () => {
    assert.deepEqual(sortHistoryOldestFirst(undefined), []);
    assert.deepEqual(sortHistoryOldestFirst([]), []);
  });
});

describe('detailselectie (onafhankelijk van lijst en paginering)', () => {
  test('selectie bevat klant en melding en is terug te lezen', () => {
    const key = selectionKey({ organizationId: org, id: alert });
    assert.deepEqual(parseSelection(key), { organizationId: org, alertId: alert });
  });

  test('ongeldige selecties geven geen verzoek maar "niet gevonden"', () => {
    for (const value of [
      null,
      '',
      alert,
      `${org}/`,
      `${org}/geen-guid`,
      `${org}/${alert}/extra`,
      '../users',
    ]) {
      assert.equal(parseSelection(value), null, String(value));
    }
  });
});

describe('paginering binnen het resultaatvenster', () => {
  const page = (totalCount: number, pageSize = 50) => ({
    items: [],
    page: 1,
    pageSize,
    totalCount,
  });

  test('biedt geen pagina’s aan die de backend weigert', () => {
    assert.equal(pageCount(page(10_000)), 200);
    assert.equal(pageCount(page(50_000)), 200);
    assert.equal(pageCount(page(50_000, 100)), 100);
    assert.equal(pageCount(page(60)), 2);
  });

  test('meldt wanneer er meer resultaten zijn dan te bladeren', () => {
    assert.equal(isBeyondResultWindow(page(10_000)), false);
    assert.equal(isBeyondResultWindow(page(10_001)), true);
  });
});

describe('weergave van verantwoordelijkheid en procesvelden', () => {
  test('leidende entiteit en statussen krijgen Nederlandse labels', () => {
    assert.equal(responsibleLabel('Alert'), 'melding');
    assert.equal(responsibleLabel('Ticket'), 'ticket');
    assert.equal(responsibleLabel('Investigation'), 'onderzoek');
    assert.equal(ticketStatusLabel('UnderInvestigation'), 'In onderzoek');
    assert.equal(ticketStatusLabel(null), null);
    assert.equal(investigationStatusLabel('InProgress'), 'Bezig');
    assert.equal(investigationStatusLabel(null), null);
  });
});

// US-05: merged alert and ticket history, OCSF labels and the slow loading state.
describe('US-05 alert and ticket details', () => {
  test('keeps the merged alert and ticket history oldest first with its origin', () => {
    const history = [
      {
        at: '2026-12-01T08:30:00.000Z',
        actor: 'Coordinator',
        text: 'Ticket aangemaakt',
        origin: 'Ticket' as const,
      },
      {
        at: '2026-12-01T08:00:00.000Z',
        actor: 'Systeem',
        text: 'Melding ontvangen',
        origin: 'Alert' as const,
      },
      {
        at: '2026-12-01T08:10:00.000Z',
        actor: 'Coordinator',
        text: 'Voorbereid',
        origin: 'Ticket' as const,
      },
    ];

    assert.deepEqual(
      sortHistoryOldestFirst(history).map((event) => [
        event.text,
        historyOriginLabel(event.origin),
      ]),
      [
        ['Melding ontvangen', 'Melding'],
        ['Voorbereid', 'Ticket'],
        ['Ticket aangemaakt', 'Ticket'],
      ],
    );
  });

  test('treats history without an origin as alert history', () => {
    assert.equal(historyOriginLabel(undefined), 'Melding');
  });

  test('labels known OCSF fields and shows unknown paths as they are', () => {
    assert.equal(ocsfFieldLabel('src_endpoint.ip'), 'Bron-IP');
    assert.equal(ocsfFieldLabel('class_name'), 'Klasse');
    assert.equal(ocsfFieldLabel('unmapped.vendor_field'), 'unmapped.vendor_field');
  });

  test('shows the OCSF epoch time as a date and leaves other values alone', () => {
    assert.equal(ocsfTimestamp('time', '1795525200000'), '2026-11-24T13:00:00.000Z');
    assert.equal(ocsfTimestamp('time', 'gisteren'), null);
    assert.equal(ocsfTimestamp('severity', '1795525200000'), null);
  });

  test('reports a slow load after the threshold instead of failing', () => {
    assert.ok(SLOW_LOAD_MS > 0);
    assert.equal(detailLoadingLabel(false), 'Melding laden...');
    assert.match(detailLoadingLabel(true), /langer dan verwacht/);
  });
});
