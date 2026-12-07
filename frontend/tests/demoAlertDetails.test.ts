import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  findDemoAlert,
  sortHistoryOldestFirst,
} from '../src/features/demo/demoAlertDetailUtils.ts';
import { getDemoAlerts, type DemoAlert } from '../src/features/demo/demoAlerts.ts';
import type { Organization } from '../src/types/soc.ts';

const organizations = [
  { id: 'a', name: 'Klant A', isActive: true },
  { id: 'b', name: 'Klant B', isActive: true },
] as Organization[];

const alertsOfA = getDemoAlerts(organizations, 'a');

function byTitle(title: string): DemoAlert {
  const alert = alertsOfA.find((item) => item.title === title);
  assert.ok(alert, 'fixture not found: ' + title);
  return alert;
}

describe('findDemoAlert (unknown id)', () => {
  test('finds an alert of the current customer', () => {
    assert.equal(findDemoAlert(alertsOfA, 'demo-a-0')?.title, 'Verdachte VPN-aanmelding');
  });

  test('returns nothing for an unknown id', () => {
    assert.equal(findDemoAlert(alertsOfA, 'demo-a-999'), undefined);
    assert.equal(findDemoAlert(alertsOfA, 'bestaat-niet'), undefined);
  });

  test('returns nothing for an alert of another customer', () => {
    assert.ok(getDemoAlerts(organizations, 'b').some((alert) => alert.id === 'demo-b-0'));
    assert.equal(findDemoAlert(alertsOfA, 'demo-b-0'), undefined);
  });

  test('returns nothing when no alert is selected', () => {
    assert.equal(findDemoAlert(alertsOfA, null), undefined);
  });
});

describe('optional details (missing data)', () => {
  test('an alert without optional data leaves every optional field empty', () => {
    const alert = byTitle('Verdachte VPN-aanmelding');
    assert.equal(alert.classification, undefined);
    assert.equal(alert.owner, undefined);
    assert.equal(alert.deadline, undefined);
    assert.equal(alert.history, undefined);
  });

  test('a partially filled alert only has the fields it was given', () => {
    const alert = byTitle('Verdacht PowerShell-proces');
    assert.equal(alert.owner, 'Voorbeeldanalist A');
    assert.equal(alert.classification, undefined);
    assert.equal(alert.deadline, undefined);
    assert.equal(alert.history?.length, 2);
  });

  test('a fully filled alert has every field and a deadline after receiving it', () => {
    const alert = byTitle('Geblokkeerde verbinding');
    assert.equal(alert.classification, 'Vals positief (voorbeeld)');
    assert.equal(alert.owner, 'Voorbeeldanalist B');
    assert.equal(
      new Date(alert.deadline!).getTime() - new Date(alert.receivedAt).getTime(),
      72 * 60 * 60 * 1000,
    );
    assert.equal(alert.history?.length, 3);
  });

  test('there are examples with and without history', () => {
    assert.equal(alertsOfA.filter((alert) => alert.history?.length).length, 5);
    assert.equal(alertsOfA.filter((alert) => !alert.history).length, 3);
  });
});

describe('sortHistoryOldestFirst (timeline)', () => {
  test('orders events from old to new without changing the input', () => {
    const history = [
      { at: '2026-11-20T12:00:00.000Z', actor: 'Demo', text: 'Derde' },
      { at: '2026-11-20T10:00:00.000Z', actor: 'Demo', text: 'Eerste' },
      { at: '2026-11-20T11:00:00.000Z', actor: 'Demo', text: 'Tweede' },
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

  test('fixture history starts at the received time and ends with the current status', () => {
    const alert = byTitle('Geblokkeerde verbinding');
    const history = sortHistoryOldestFirst(alert.history);
    assert.equal(history[0].at, alert.receivedAt);
    assert.equal(history.at(-1)?.text, 'Status gewijzigd naar Afgehandeld');
  });
});
