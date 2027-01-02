import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import {
  actionTypes,
  conflictMessage,
  executionError,
  executionPath,
  optionLabel,
  returnError,
  returnReasons,
  showsExecution,
  toIsoTime,
  type ExecutionDraft,
  type ReturnDraft,
} from '../src/features/workqueue/execution.ts';

const now = new Date('2027-01-02T12:00:00Z');

const draft: ExecutionDraft = {
  assessment: 'Advies is passend voor dit account.',
  actionType: 'AccountBlocked',
  actions: 'Account geblokkeerd en sessies beeindigd.',
  target: 'j.jansen@klant.nl',
  performedAt: '2027-01-02T10:30',
  result: 'Aanmelden is niet meer mogelijk.',
  evidenceReference: 'CHG-1234',
};

const back: ReturnDraft = {
  reason: 'Blocked',
  explanation: 'Geen beheerrechten op het systeem.',
  coordinatorId: 'c1',
};

describe('US-15 uitvoering', () => {
  it('biedt dezelfde typen actie aan als de backend', () => {
    assert.deepEqual(
      actionTypes.map((option) => option.id),
      [
        'AccountBlocked',
        'CredentialsReset',
        'PatchApplied',
        'ConfigurationChanged',
        'SystemIsolated',
        'MalwareRemoved',
        'Other',
      ],
    );
    assert.deepEqual(
      returnReasons.map((option) => option.id),
      ['Blocked', 'Rejected'],
    );
  });

  it('toont Nederlandse labels en laat onbekende waarden zien zoals opgeslagen', () => {
    assert.equal(optionLabel(actionTypes, 'PatchApplied'), 'Patch geïnstalleerd');
    assert.equal(optionLabel(returnReasons, 'Rejected'), 'Afwijzing');
    assert.equal(optionLabel(actionTypes, 'Oud'), 'Oud');
    assert.equal(optionLabel(actionTypes, null), null);
  });

  it('accepteert een volledig ingevulde uitvoering voor ieder type actie', () => {
    for (const type of actionTypes) {
      assert.equal(executionError({ ...draft, actionType: type.id }, now), null);
    }
  });

  it('meldt ieder ontbrekend verplicht veld', () => {
    for (const field of Object.keys(draft) as (keyof ExecutionDraft)[]) {
      assert.notEqual(executionError({ ...draft, [field]: '' }, now), null, field);
    }
    assert.notEqual(executionError({ ...draft, result: '   ' }, now), null);
    assert.notEqual(executionError({ ...draft, actionType: 'Onbekend' }, now), null);
  });

  it('weigert een tijdstip in de toekomst', () => {
    assert.equal(
      executionError({ ...draft, performedAt: '2027-01-03T10:30' }, now),
      'Het tijdstip van uitvoering ligt in de toekomst.',
    );
  });

  it('zet het lokale tijdstip om naar ISO', () => {
    const iso = toIsoTime('2027-01-02T10:30');
    assert.ok(iso && iso.endsWith('Z'));
    assert.equal(new Date(iso!).getTime(), new Date('2027-01-02T10:30').getTime());
    assert.equal(toIsoTime(''), null);
    assert.equal(toIsoTime('geen tijd'), null);
  });

  it('vereist reden, coordinator en toelichting bij terugsturen', () => {
    assert.equal(returnError(back), null);
    assert.equal(returnError({ ...back, reason: 'Rejected' }), null);
    assert.notEqual(returnError({ ...back, reason: '' }), null);
    assert.notEqual(returnError({ ...back, reason: 'Anders' }), null);
    assert.notEqual(returnError({ ...back, coordinatorId: '' }), null);
    assert.notEqual(returnError({ ...back, explanation: '  ' }), null);
  });

  it('vraagt bij een conflict om te vernieuwen', () => {
    assert.match(conflictMessage(409, 'Gewijzigd.'), /Vernieuw de pagina/);
    assert.equal(conflictMessage(400, 'Fout.'), 'Fout.');
  });

  it('toont het paneel pas na toewijzing aan een System Owner', () => {
    assert.equal(showsExecution({ ticket: null }), false);
    assert.equal(showsExecution({ ticket: { status: 'Open' } }), false);
    assert.equal(showsExecution({ ticket: { status: 'UnderInvestigation' } }), true);
    assert.equal(showsExecution({ ticket: { status: 'UnderReview' } }), true);
  });

  it('codeert klant en melding in het pad', () => {
    assert.equal(executionPath('k/1', 'm 2'), 'workqueue/k%2F1/m%202/execution');
  });
});
