import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import {
  categories,
  classificationPath,
  draftError,
  impacts,
  optionLabel,
  outcomes,
  severities,
  showsClassification,
  toDraft,
  type AlertClassification,
  type ClassificationDraft,
} from '../src/features/workqueue/classification.ts';

const draft: ClassificationDraft = {
  outcome: 'ConfirmedIncident',
  category: 'Malware',
  severity: 'High',
  impact: 'Significant',
  findings: 'Onbekend proces gevonden.',
  reason: 'Bevestigd op het werkstation.',
};

const stored: AlertClassification = {
  ...draft,
  alertId: 'a',
  ticketId: 't',
  classifiedAt: '2026-12-27T13:00:00Z',
  classifiedBy: 'Analist',
  canClassify: true,
  canHandover: true,
  coordinators: [],
  alertRowVersion: 'AAAA',
  ticketRowVersion: 'BBBB',
};

describe('US-07 classificatie', () => {
  it('biedt precies de vier uitkomsten uit het FO aan', () => {
    assert.deepEqual(
      outcomes.map((option) => option.id),
      ['FalsePositive', 'ExpectedActivity', 'Investigate', 'ConfirmedIncident'],
    );
  });

  it('accepteert iedere aangeboden waarde', () => {
    for (const outcome of outcomes) {
      assert.equal(draftError({ ...draft, outcome: outcome.id }), null);
    }
    assert.ok(categories.length > 0 && severities.length > 0 && impacts.length > 0);
  });

  it('meldt ieder ontbrekend verplicht veld', () => {
    for (const field of Object.keys(draft) as (keyof ClassificationDraft)[]) {
      assert.notEqual(draftError({ ...draft, [field]: '' }), null, field);
    }
    assert.notEqual(draftError({ ...draft, reason: '   ' }), null);
  });

  it('vult het formulier met de opgeslagen classificatie', () => {
    assert.deepEqual(toDraft(stored), draft);
  });

  it('neemt een onbekende oude waarde niet over als keuze, maar toont hem wel', () => {
    assert.equal(toDraft({ ...stored, outcome: 'Oud' }).outcome, '');
    assert.equal(optionLabel(outcomes, 'Oud'), 'Oud');
    assert.equal(optionLabel(outcomes, null), null);
    assert.equal(optionLabel(outcomes, 'Investigate'), 'Nader onderzoek');
  });

  it('toont het classificatiepaneel niet in de beperkte weergave van een System Owner', () => {
    const ticket = { id: 't1' };
    assert.equal(showsClassification({ restricted: false, ticket }), true);
    assert.equal(showsClassification({ ticket }), true);
    assert.equal(showsClassification({ restricted: true, ticket }), false);
    assert.equal(showsClassification({ restricted: false, ticket: null }), false);
  });

  it('codeert klant en melding in het pad', () => {
    assert.equal(classificationPath('k/1', 'm 2'), 'workqueue/k%2F1/m%202/classification');
  });
});
