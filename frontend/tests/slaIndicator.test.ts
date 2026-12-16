import assert from 'node:assert/strict';
import { test } from 'node:test';
import { remainingTimeLabel, slaIndicatorSections } from '../src/features/shared/slaIndicatorData';

test('shows independent SLA information when only the response clock has started', () => {
  const startedAt = '2026-12-16T08:00:00Z';
  const deadline = '2026-12-16T08:30:00Z';
  const [response, resolution] = slaIndicatorSections({
    response: { startedAt, completedAt: null, deadline, remainingSeconds: 240, status: 'Warning' },
    resolution: {
      startedAt: null,
      completedAt: null,
      deadline: null,
      remainingSeconds: null,
      status: 'NotStarted',
    },
  });

  assert.equal(response.completionLabel, 'Eerste behandeling');
  assert.equal(response.startedAt, startedAt);
  assert.equal(response.deadline, deadline);
  assert.equal(response.statusLabel, 'Deadline nadert');
  assert.equal(response.remainingLabel, '4 min');
  assert.equal(resolution.deadline, null);
  assert.equal(resolution.statusLabel, 'Nog niet gestart');
  assert.equal(resolution.remainingLabel, '—');
});

test('distinguishes overdue time from a deadline at the current time', () => {
  assert.equal(remainingTimeLabel(-3600), '1 uur 0 min overschreden');
  assert.equal(remainingTimeLabel(0), '0 min');
  assert.equal(remainingTimeLabel(1800), '30 min');
});
