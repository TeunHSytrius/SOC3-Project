import { useState } from 'react';
import { Button, PageHeader, Panel } from '../../components/Ui';
import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';
import Pagination from '../../components/Pagination';
import type { State } from '../../types/soc';
import type { Navigate } from '../../types/workspace';
import WorkQueueDetails from './WorkQueueDetails';
import WorkQueueFilters from './WorkQueueFilters';
import WorkQueueTable from './WorkQueueTable';
import { useWorkQueue } from './useWorkQueue';
import {
  DEFAULT_WORK_QUEUE_FILTERS,
  WORK_QUEUE_PAGE_SIZE,
  isInvalidDateRange,
  pageCount,
  type WorkQueueFilterValues,
} from './workQueue';
import './WorkQueue.css';

interface WorkQueuePageProps {
  state: Pick<State, 'org' | 'selected'>;
  navigate: Navigate;
}

export default function WorkQueuePage({ state, navigate }: WorkQueuePageProps) {
  const [filters, setFilters] = useState<WorkQueueFilterValues>({ ...DEFAULT_WORK_QUEUE_FILTERS });
  // A page number belongs to one filter set; any change starts at page 1 again.
  const [paging, setPaging] = useState({ org: state.org, page: 1 });
  const page = paging.org === state.org ? paging.page : 1;
  const query = { ...filters, organizationId: state.org };
  const invalidDateRange = isInvalidDateRange(query);
  const { state: queue, retry } = useWorkQueue(
    query,
    page,
    WORK_QUEUE_PAGE_SIZE,
    !invalidDateRange,
  );

  function setPage(next: number) {
    setPaging({ org: state.org, page: next });
  }

  function changeFilters(changes: Partial<WorkQueueFilterValues>) {
    setFilters((current) => ({ ...current, ...changes }));
    setPage(1);
  }

  function clearFilters() {
    setFilters({ ...DEFAULT_WORK_QUEUE_FILTERS });
    setPage(1);
  }

  if (state.selected) {
    const backToList = () => navigate('alerts');
    const item =
      queue.status === 'ready'
        ? queue.data.items.find((candidate) => candidate.id === state.selected)
        : undefined;

    if (item) {
      return <WorkQueueDetails item={item} onBack={backToList} />;
    }

    return (
      <div className="fragment">
        <PageHeader title="Werkvoorraad" sub="Openstaande alerts en onderzoeken" />
        <Panel title="Melding">
          {queue.status === 'loading' ? (
            <LoadingState label="Melding laden..." />
          ) : (
            <EmptyState
              title="Melding niet gevonden"
              description="Deze melding staat niet in de huidige werkvoorraad of hoort niet bij de gekozen klant."
            >
              <Button onClick={backToList}>Terug naar werkvoorraad</Button>
            </EmptyState>
          )}
        </Panel>
      </div>
    );
  }

  const total = queue.status === 'ready' ? queue.data.totalCount : 0;

  return (
    <div className="fragment">
      <PageHeader title="Werkvoorraad" sub="Openstaande alerts en onderzoeken" />
      <Panel
        title="Meldingen"
        sub={
          invalidDateRange
            ? 'Controleer de gekozen periode'
            : queue.status === 'ready'
              ? `${total} meldingen`
              : undefined
        }
      >
        <WorkQueueFilters
          filters={filters}
          invalidDateRange={invalidDateRange}
          onChange={changeFilters}
          onClear={clearFilters}
        />
        <p className="workqueue-visually-hidden" role="status" aria-live="polite">
          {queue.status === 'ready' ? `${total} meldingen gevonden` : ''}
        </p>
        {invalidDateRange ? (
          <ErrorState
            title="Ongeldige periode"
            description="De datum 'Ontvangen tot en met' mag niet vóór 'Ontvangen vanaf' liggen. Pas een van beide datums aan."
          />
        ) : queue.status === 'error' ? (
          <ErrorState
            title="Werkvoorraad niet geladen"
            description={queue.message}
            onRetry={retry}
          />
        ) : queue.status !== 'ready' ? (
          <LoadingState label="Werkvoorraad laden..." />
        ) : queue.data.items.length === 0 ? (
          <EmptyState
            title="Geen meldingen gevonden"
            description={
              page > 1
                ? 'Deze pagina bestaat niet meer. Ga terug naar de eerste pagina.'
                : 'Geen meldingen voldoen aan deze filters, of er is nog geen werk voor jou.'
            }
          >
            <Button onClick={clearFilters}>Filters wissen</Button>
          </EmptyState>
        ) : (
          <>
            <WorkQueueTable items={queue.data.items} onOpen={(id) => navigate('alerts', id)} />
            <Pagination
              label="Werkvoorraad paginering"
              page={page}
              pageCount={pageCount(queue.data)}
              firstRecord={(page - 1) * queue.data.pageSize + 1}
              lastRecord={(page - 1) * queue.data.pageSize + queue.data.items.length}
              totalRecords={total}
              setPage={setPage}
            />
          </>
        )}
      </Panel>
    </div>
  );
}
