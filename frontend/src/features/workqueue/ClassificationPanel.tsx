import { useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Button, Field, Panel, Select } from '../../components/Ui';
import { ErrorState, LoadingState } from '../../components/PageStates';
import { handoverToCoordinator, saveClassification } from '../../services/classificationService';
import { fmt } from '../../types/domain';
import {
  MAX_FINDINGS_LENGTH,
  MAX_REASON_LENGTH,
  categories,
  draftError,
  impacts,
  optionLabel,
  outcomes,
  severities,
  toDraft,
  type AlertClassification,
  type ClassificationDraft,
} from './classification';
import { useClassification } from './useWorkQueue';

interface ClassificationPanelProps {
  organizationId: string;
  alertId: string;
  /** Reloads the record so status and history follow the classification. */
  onChanged: () => void;
  /** After the handover the coordinator leads and an analyst loses access. */
  onHandedOver: () => void;
}

const message = (error: unknown) => (error instanceof Error ? error.message : 'Onbekende fout.');

function Summary({ current }: { current: AlertClassification }) {
  const rows: [string, string | null][] = [
    ['Uitkomst', optionLabel(outcomes, current.outcome)],
    ['Categorie', optionLabel(categories, current.category)],
    ['Ernst', optionLabel(severities, current.severity)],
    ['Impact', optionLabel(impacts, current.impact)],
    ['Bevindingen', current.findings],
    ['Toelichting', current.reason],
    ['Vastgelegd', current.classifiedAt && fmt(current.classifiedAt)],
    ['Door', current.classifiedBy],
  ];

  return (
    <dl>
      {rows.map(([label, value]) => (
        <div key={label} className="workqueue-detail-row">
          <dt>{label}</dt>
          <dd className="workqueue-classification-text">
            {value || <span className="workqueue-missing">Nog niet vastgelegd</span>}
          </dd>
        </div>
      ))}
    </dl>
  );
}

function ClassificationForm({
  organizationId,
  current,
  onSaved,
}: {
  organizationId: string;
  current: AlertClassification;
  onSaved: () => void;
}) {
  const [draft, setDraft] = useState<ClassificationDraft>(() => toDraft(current));
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const change =
    (field: keyof ClassificationDraft) =>
    (event: ChangeEvent<HTMLSelectElement | HTMLTextAreaElement>) => {
      const { value } = event.target;
      setDraft((previous) => ({ ...previous, [field]: value }));
    };

  async function submit(event: FormEvent) {
    event.preventDefault();
    const invalid = draftError(draft);
    setError(invalid);
    if (invalid) return;

    setSaving(true);
    try {
      await saveClassification(organizationId, current.alertId, draft, current.alertRowVersion);
      onSaved();
    } catch (failure) {
      setError(message(failure));
      setSaving(false);
    }
  }

  return (
    <form className="workqueue-classification" onSubmit={submit} noValidate>
      <div className="workqueue-classification-choices">
        <Field label="Uitkomst">
          <Select
            options={[...outcomes]}
            value={draft.outcome}
            onChange={change('outcome')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
        <Field label="Categorie">
          <Select
            options={[...categories]}
            value={draft.category}
            onChange={change('category')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
        <Field label="Ernst">
          <Select
            options={[...severities]}
            value={draft.severity}
            onChange={change('severity')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
        <Field label="Impact">
          <Select
            options={[...impacts]}
            value={draft.impact}
            onChange={change('impact')}
            placeholder="Maak een keuze"
            required
          />
        </Field>
      </div>
      <Field label="Bevindingen">
        <textarea
          rows={4}
          required
          maxLength={MAX_FINDINGS_LENGTH}
          value={draft.findings}
          onChange={change('findings')}
        />
      </Field>
      <Field label="Toelichting op de uitkomst">
        <textarea
          rows={3}
          required
          maxLength={MAX_REASON_LENGTH}
          value={draft.reason}
          onChange={change('reason')}
        />
      </Field>
      {error && (
        <p role="alert" className="workqueue-classification-error">
          {error}
        </p>
      )}
      <Button type="submit" primary disabled={saving}>
        {saving ? 'Opslaan...' : 'Classificatie opslaan'}
      </Button>
    </form>
  );
}

function HandoverForm({
  organizationId,
  current,
  onHandedOver,
}: {
  organizationId: string;
  current: AlertClassification;
  onHandedOver: () => void;
}) {
  const [coordinatorId, setCoordinatorId] = useState('');
  const [explanation, setExplanation] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  if (current.coordinators.length === 0) {
    return (
      <p className="workqueue-missing">
        Er is geen Security Coordinator beschikbaar voor deze werkruimte.
      </p>
    );
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!coordinatorId || !explanation.trim()) {
      setError('Kies een coordinator en vul een toelichting in.');
      return;
    }

    setError(null);
    setSaving(true);
    try {
      await handoverToCoordinator(organizationId, current, coordinatorId, explanation);
      onHandedOver();
    } catch (failure) {
      setError(message(failure));
      setSaving(false);
    }
  }

  return (
    <form className="workqueue-classification" onSubmit={submit} noValidate>
      <h3>Doorzetten naar de coordinator</h3>
      <p>Na het doorzetten is de coordinator verantwoordelijk voor dit ticket.</p>
      <Field label="Security Coordinator">
        <Select
          options={current.coordinators}
          value={coordinatorId}
          onChange={(event) => setCoordinatorId(event.target.value)}
          placeholder="Maak een keuze"
          required
        />
      </Field>
      <Field label="Toelichting voor de coordinator">
        <textarea
          rows={3}
          required
          maxLength={MAX_REASON_LENGTH}
          value={explanation}
          onChange={(event) => setExplanation(event.target.value)}
        />
      </Field>
      {error && (
        <p role="alert" className="workqueue-classification-error">
          {error}
        </p>
      )}
      <Button type="submit" primary disabled={saving}>
        {saving ? 'Doorzetten...' : 'Doorzetten'}
      </Button>
    </form>
  );
}

// US-07: the backend decides who may classify; without that right only the stored values are shown.
export default function ClassificationPanel({
  organizationId,
  alertId,
  onChanged,
  onHandedOver,
}: ClassificationPanelProps) {
  const { state, retry } = useClassification(organizationId, alertId);

  return (
    <Panel title="Classificatie" sub="Beoordeling door de analist">
      <div className="workqueue-detail">
        {state.status === 'error' ? (
          <ErrorState
            title="Classificatie niet geladen"
            description={state.message}
            onRetry={retry}
          />
        ) : state.status !== 'ready' ? (
          <LoadingState label="Classificatie laden..." />
        ) : (
          <>
            {state.data.canClassify ? (
              <ClassificationForm
                organizationId={organizationId}
                current={state.data}
                onSaved={onChanged}
              />
            ) : (
              <Summary current={state.data} />
            )}
            {state.data.canHandover && (
              <HandoverForm
                organizationId={organizationId}
                current={state.data}
                onHandedOver={onHandedOver}
              />
            )}
          </>
        )}
      </div>
    </Panel>
  );
}
