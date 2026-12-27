import { useEffect, useState, type FormEvent } from 'react';

import { Button, Field, PageHeader, Panel, Select, Table } from '../../components/Ui';

import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';

import {
  handoverTicket,
  loadIntake,
  loadIntakeAnalysts,
  registerTicket,
} from '../../services/ticketIntakeService';

import type { State } from '../../types/soc';

import type {
  IntakeAnalyst,
  TicketIntakeItem,
  TicketIntakePage as IntakePageData,
  TicketIntakeResponse,
} from '../../types/ticketIntake';

interface TicketIntakePageProps {
  state: Pick<State, 'org' | 'orgs'>;
  refreshVersion: number;
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Er is een onbekende fout opgetreden.';
}

function formatDate(value: string): string {
  return new Date(value).toLocaleString('nl-NL');
}

export default function TicketIntakePage({ state, refreshVersion }: TicketIntakePageProps) {
  const organizationId = state.org || (state.orgs.length === 1 ? state.orgs[0].id : '');

  return (
    <div className="fragment">
      <PageHeader
        title="Ticketintake"
        sub="Ontvangen meldingen registreren en doorzetten naar analyse"
      />

      {!organizationId ? (
        <EmptyState
          title="Selecteer een klant"
          description="Kies bovenaan een klant om ontvangen meldingen te bekijken."
        />
      ) : (
        <IntakeWorkspace
          key={`${organizationId}:${refreshVersion}`}
          organizationId={organizationId}
        />
      )}
    </div>
  );
}

function IntakeWorkspace({ organizationId }: { organizationId: string }) {
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<TicketIntakeItem | null>(null);
  const [notice, setNotice] = useState('');

  function handleRegistered(result: TicketIntakeResponse) {
    setSelected((current) =>
      current
        ? {
            ...current,
            title: result.title,
            description: result.description,
            ticketId: result.ticketId,
            ticketNumber: result.ticketNumber,
            registeredAt: result.registeredAt,
            alertRowVersion: result.alertRowVersion,
            ticketRowVersion: result.ticketRowVersion,
            alertStatus: result.alertStatus,
          }
        : null,
    );

    setNotice('Ticket succesvol geregistreerd.');
  }

  function handleHandover() {
    setSelected(null);
    setPage(1);
    setNotice('Ticket succesvol overgedragen naar analyse.');
  }

  return (
    <>
      {notice && (
        <div className="notice" role="status">
          {notice}
          <button type="button" onClick={() => setNotice('')}>
            ×
          </button>
        </div>
      )}

      {selected ? (
        <IntakeForm
          key={`${selected.alertId}:${selected.alertRowVersion}`}
          organizationId={organizationId}
          item={selected}
          onBack={() => setSelected(null)}
          onRegistered={handleRegistered}
          onHandover={handleHandover}
        />
      ) : (
        <IntakeList
          key={page}
          organizationId={organizationId}
          page={page}
          onPageChange={setPage}
          onSelect={setSelected}
        />
      )}
    </>
  );
}

interface IntakeListProps {
  organizationId: string;
  page: number;
  onPageChange: (page: number) => void;
  onSelect: (item: TicketIntakeItem) => void;
}

function IntakeList({ organizationId, page, onPageChange, onSelect }: IntakeListProps) {
  const [data, setData] = useState<IntakePageData | null>(null);
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let current = true;

    loadIntake(organizationId, page).then(
      (result) => {
        if (current) {
          setData(result);
        }
      },
      (failure: unknown) => {
        if (current) {
          setError(errorMessage(failure));
        }
      },
    );

    return () => {
      current = false;
    };
  }, [organizationId, page, attempt]);

  function retry() {
    setData(null);
    setError('');
    setAttempt((value) => value + 1);
  }

  return (
    <Panel title="Ontvangen meldingen">
      {error ? (
        <ErrorState title="Meldingen niet geladen" description={error} onRetry={retry} />
      ) : !data ? (
        <LoadingState label="Meldingen laden..." />
      ) : (
        <>
          {data.items.length === 0 ? (
            <EmptyState
              title="Geen meldingen beschikbaar"
              description="Er zijn geen meldingen voor registratie of overdracht."
            />
          ) : (
            <Table head={['Melding', 'Titel', 'Bron', 'Ontvangen', 'Status', 'Actie']}>
              {data.items.map((item) => (
                <tr key={item.alertId}>
                  <td>{item.alertNumber}</td>
                  <td>{item.title || 'Geen titel'}</td>
                  <td>{item.source}</td>
                  <td>{formatDate(item.receivedAt)}</td>
                  <td>{item.ticketId ? 'Geregistreerd' : 'Nieuw'}</td>
                  <td>
                    <Button onClick={() => onSelect(item)}>
                      {item.ticketId ? 'Overdragen' : 'Registreren'}
                    </Button>
                  </td>
                </tr>
              ))}
            </Table>
          )}

          <div className="bodypad">
            <Button disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
              Vorige
            </Button>

            <span> Pagina {page} </span>

            <Button disabled={!data.hasMore || page >= 200} onClick={() => onPageChange(page + 1)}>
              Volgende
            </Button>
          </div>
        </>
      )}
    </Panel>
  );
}

interface IntakeFormProps {
  organizationId: string;
  item: TicketIntakeItem;
  onBack: () => void;
  onRegistered: (result: TicketIntakeResponse) => void;
  onHandover: () => void;
}

function IntakeForm({ organizationId, item, onBack, onRegistered, onHandover }: IntakeFormProps) {
  const [title, setTitle] = useState(item.title);
  const [description, setDescription] = useState(item.description);

  const [analysts, setAnalysts] = useState<IntakeAnalyst[] | null>(null);
  const [analystId, setAnalystId] = useState('');
  const [explanation, setExplanation] = useState('');

  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!item.ticketId) {
      return;
    }

    let current = true;

    loadIntakeAnalysts(organizationId, item.alertId).then(
      (result) => {
        if (current) {
          setAnalysts(result);
        }
      },
      (failure: unknown) => {
        if (current) {
          setError(errorMessage(failure));
        }
      },
    );

    return () => {
      current = false;
    };
  }, [organizationId, item.alertId, item.ticketId]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (busy) {
      return;
    }

    setBusy(true);
    setError('');

    try {
      if (!item.ticketId) {
        const result = await registerTicket(organizationId, item.alertId, {
          title: title.trim(),
          description: description.trim(),
          alertRowVersion: item.alertRowVersion,
        });

        onRegistered(result);
        return;
      }

      if (!item.ticketRowVersion) {
        throw new Error('De ticketversie ontbreekt. Vernieuw de gegevens.');
      }

      await handoverTicket(organizationId, item.alertId, {
        analystId,
        explanation: explanation.trim(),
        alertRowVersion: item.alertRowVersion,
        ticketRowVersion: item.ticketRowVersion,
      });

      onHandover();
    } catch (failure) {
      setError(errorMessage(failure));
    } finally {
      setBusy(false);
    }
  }

  const canSubmit = item.ticketId
    ? Boolean(analystId && explanation.trim() && item.ticketRowVersion)
    : Boolean(title.trim() && description.trim());

  return (
    <Panel
      title={item.ticketId ? 'Ticket overdragen' : 'Melding registreren'}
      sub={item.ticketNumber || item.alertNumber}
      action={
        <Button disabled={busy} onClick={onBack}>
          Terug
        </Button>
      }
    >
      <div className="bodypad">
        <p>Bron: {item.source}</p>
        <p>Ontvangen: {formatDate(item.receivedAt)}</p>

        {item.registeredAt && <p>Geregistreerd: {formatDate(item.registeredAt)}</p>}

        {error && <ErrorState title="Actie niet uitgevoerd" description={error} />}

        <form onSubmit={submit}>
          {!item.ticketId ? (
            <>
              <Field label="Titel">
                <input
                  value={title}
                  maxLength={500}
                  required
                  disabled={busy}
                  onChange={(event) => setTitle(event.target.value)}
                />
              </Field>

              <Field label="Omschrijving">
                <textarea
                  value={description}
                  maxLength={4000}
                  required
                  disabled={busy}
                  rows={5}
                  onChange={(event) => setDescription(event.target.value)}
                />
              </Field>
            </>
          ) : (
            <>
              <Field label="Titel">
                <input value={item.title} readOnly />
              </Field>

              <Field label="Omschrijving">
                <textarea value={item.description} readOnly rows={5} />
              </Field>

              {!analysts && !error ? (
                <LoadingState label="Analisten laden..." />
              ) : analysts?.length === 0 ? (
                <EmptyState
                  title="Geen bevoegde analisten"
                  description="Er is geen actieve analist beschikbaar binnen deze scope."
                />
              ) : analysts ? (
                <Field label="Analist">
                  <Select
                    options={analysts}
                    value={analystId}
                    placeholder="Selecteer een analist"
                    required
                    onChange={(event) => setAnalystId(event.target.value)}
                  />
                </Field>
              ) : null}

              <Field label="Toelichting overdracht">
                <textarea
                  value={explanation}
                  maxLength={2000}
                  required
                  disabled={busy}
                  rows={4}
                  onChange={(event) => setExplanation(event.target.value)}
                />
              </Field>
            </>
          )}

          <Button primary type="submit" disabled={busy || !canSubmit}>
            {busy ? 'Bezig...' : item.ticketId ? 'Doorzetten naar analyse' : 'Ticket registreren'}
          </Button>
        </form>
      </div>
    </Panel>
  );
}
