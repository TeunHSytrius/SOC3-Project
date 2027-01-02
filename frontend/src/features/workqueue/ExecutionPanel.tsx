import { useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Button, Field, Panel, Select } from '../../components/Ui';
import { ErrorState, LoadingState } from '../../components/PageStates';
import { ApiError } from '../../services/api';
import { recordExecution, returnExecution } from '../../services/executionService';
import { fmt } from '../../types/domain';
import {
  MAX_ACTIONS_LENGTH,
  MAX_ASSESSMENT_LENGTH,
  MAX_EVIDENCE_LENGTH,
  MAX_EXPLANATION_LENGTH,
  MAX_RESULT_LENGTH,
  MAX_TARGET_LENGTH,
  actionTypes,
  conflictMessage,
  emptyExecution,
  emptyReturn,
  executionError,
  optionLabel,
  returnError,
  returnReasons,
  type ExecutionDraft,
  type ExecutionRecord,
  type ReturnDraft,
  type TicketExecution,
} from './execution';
import { useExecution } from './useWorkQueue';

interface ExecutionPanelProps {
  organizationId: string;
  alertId: string;
  /** After recording or returning, the ticket leaves the System Owner's work queue. */
  onHandedOff: () => void;
}

const message = (error: unknown) =>
  error instanceof ApiError
    ? conflictMessage(error.status, error.message)
    : error instanceof Error
      ? error.message
      : 'Onbekende fout.';

function Records({ records }: { records: ExecutionRecord[] }) {
  if (records.length === 0) {
    return <p className="workqueue-missing">Nog geen uitvoering vastgelegd</p>;
  }

  return (
    <>
      {records.map((record) => {
        const rows: [string, string][] = [
          ['Beoordeling', record.assessment],
          ['Type actie', optionLabel(actionTypes, record.actionType) ?? record.actionType],
          ['Acties', record.actions],
          ['Doel', record.target],
          ['Uitgevoerd op', fmt(record.performedAt)],
          ['Resultaat', record.result],
          ['Bewijs', record.evidenceReference],
          ['Uitvoerder', record.performedBy],
          ['Vastgelegd', fmt(record.recordedAt)],
        ];

        return (
          <dl key={record.recordedAt} aria-label="Uitvoering">
            {rows.map(([label, value]) => (
              <div key={label} className="workqueue-detail-row">
                <dt>{label}</dt>
                <dd className="workqueue-classification-text">{value}</dd>
              </div>
            ))}
          </dl>
        );
      })}
    </>
  );
}

function ExecutionForm({
  organizationId,
  current,
  onSaved,
}: {
  organizationId: string;
  current: TicketExecution;
  onSaved: () => void;
}) {
  const [draft, setDraft] = useState<ExecutionDraft>(emptyExecution);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const invalid = executionError(draft);

  const change =
    (field: keyof ExecutionDraft) =>
    (event: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
      const { value } = event.target;
      setDraft((previous) => ({ ...previous, [field]: value }));
    };

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(invalid);
    if (invalid) return;

    setSaving(true);
    try {
      await recordExecution(organizationId, current, draft);
      onSaved();
    } catch (failure) {
      setError(message(failure));
      setSaving(false);
    }
  }

  return (
    <form className="workqueue-classification" onSubmit={submit} noValidate>
      <h3>Uitvoering vastleggen</h3>
      <Field label="Beoordeling van de oplossing">
        <textarea
          rows={3}
          required
          maxLength={MAX_ASSESSMENT_LENGTH}
          value={draft.assessment}
          onChange={change('assessment')}
        />
      </Field>
      <div className="workqueue-classification-choices">
        <Field label="Type actie">
          <Select
            options={[...actionTypes]}
            value={draft.actionType}
            onChange={change('actionType')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
        <Field label="Doel (systeem of account)">
          <input
            required
            maxLength={MAX_TARGET_LENGTH}
            value={draft.target}
            onChange={change('target')}
          />
        </Field>
        <Field label="Tijdstip van uitvoering">
          <input
            type="datetime-local"
            required
            value={draft.performedAt}
            onChange={change('performedAt')}
          />
        </Field>
      </div>
      <Field label="Uitgevoerde acties">
        <textarea
          rows={4}
          required
          maxLength={MAX_ACTIONS_LENGTH}
          value={draft.actions}
          onChange={change('actions')}
        />
      </Field>
      <Field label="Resultaat">
        <textarea
          rows={3}
          required
          maxLength={MAX_RESULT_LENGTH}
          value={draft.result}
          onChange={change('result')}
        />
      </Field>
      <Field label="Bewijsreferentie">
        <input
          required
          maxLength={MAX_EVIDENCE_LENGTH}
          value={draft.evidenceReference}
          onChange={change('evidenceReference')}
        />
      </Field>
      <p>
        Na het vastleggen gaat het ticket ter validatie naar{' '}
        {current.analyst ?? 'de analist van deze melding'}.
      </p>
      {error && (
        <p role="alert" className="workqueue-classification-error">
          {error}
        </p>
      )}
      <Button type="submit" primary disabled={saving || invalid !== null}>
        {saving
          ? 'Vastleggen...'
          : `Uitvoering vastleggen en doorzetten naar ${current.analyst ?? 'analist'}`}
      </Button>
    </form>
  );
}

function ReturnForm({
  organizationId,
  current,
  onReturned,
}: {
  organizationId: string;
  current: TicketExecution;
  onReturned: () => void;
}) {
  const [draft, setDraft] = useState<ReturnDraft>(emptyReturn);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const invalid = returnError(draft);

  if (current.coordinators.length === 0) {
    return (
      <p className="workqueue-missing">
        Er is geen Security Coordinator beschikbaar om het ticket naar terug te sturen.
      </p>
    );
  }

  const change =
    (field: keyof ReturnDraft) => (event: ChangeEvent<HTMLSelectElement | HTMLTextAreaElement>) => {
      const { value } = event.target;
      setDraft((previous) => ({ ...previous, [field]: value }));
    };

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(invalid);
    if (invalid) return;

    setSaving(true);
    try {
      await returnExecution(organizationId, current, draft);
      onReturned();
    } catch (failure) {
      setError(message(failure));
      setSaving(false);
    }
  }

  return (
    <form className="workqueue-classification" onSubmit={submit} noValidate>
      <h3>Terugsturen naar de coordinator</h3>
      <p>Gebruik dit als de oplossing geblokkeerd is of als je haar afwijst.</p>
      <div className="workqueue-classification-choices">
        <Field label="Reden">
          <Select
            options={[...returnReasons]}
            value={draft.reason}
            onChange={change('reason')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
        <Field label="Security Coordinator">
          <Select
            options={current.coordinators}
            value={draft.coordinatorId}
            onChange={change('coordinatorId')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
      </div>
      <Field label="Toelichting">
        <textarea
          rows={3}
          required
          maxLength={MAX_EXPLANATION_LENGTH}
          value={draft.explanation}
          onChange={change('explanation')}
        />
      </Field>
      {error && (
        <p role="alert" className="workqueue-classification-error">
          {error}
        </p>
      )}
      <Button type="submit" disabled={saving || invalid !== null}>
        {saving ? 'Terugsturen...' : 'Terugsturen naar coordinator'}
      </Button>
    </form>
  );
}

// US-15: everyone who sees the ticket sees the recorded executions; only the assigned System
// Owner gets the forms. The backend decides that through canRecord and repeats every check.
export default function ExecutionPanel({
  organizationId,
  alertId,
  onHandedOff,
}: ExecutionPanelProps) {
  const { state, retry } = useExecution(organizationId, alertId);

  return (
    <Panel title="Uitvoering" sub="Oplossing door de System Owner">
      <div className="workqueue-detail">
        {state.status === 'error' ? (
          <ErrorState title="Uitvoering niet geladen" description={state.message} onRetry={retry} />
        ) : state.status !== 'ready' ? (
          <LoadingState label="Uitvoering laden..." />
        ) : (
          <>
            <Records records={state.data.records} />
            {state.data.canRecord && (
              <>
                <ExecutionForm
                  organizationId={organizationId}
                  current={state.data}
                  onSaved={onHandedOff}
                />
                <ReturnForm
                  organizationId={organizationId}
                  current={state.data}
                  onReturned={onHandedOff}
                />
              </>
            )}
          </>
        )}
      </div>
    </Panel>
  );
}
