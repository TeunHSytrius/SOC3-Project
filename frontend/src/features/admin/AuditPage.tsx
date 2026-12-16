import { useEffect, useReducer, useRef, useState } from 'react';
import Pagination from '../../components/Pagination';
import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';
import { Panel, PageHeader, Table } from '../../components/Ui';
import { fmt } from '../../types/domain';
import type { AuditPageResponse, State } from '../../types/soc';
import type { WorkspaceActions } from '../../types/workspace';
import { api, ApiError } from '../../services/api';
import AuditFilters from './AuditFilters';
import {
  buildAuditQueryParams,
  DEFAULT_AUDIT_FILTERS,
  getAuditFilterOptions,
  type AuditFilterValues,
} from './auditFilterUtils';
import {
  auditFiltersChanged,
  auditFiltersCleared,
  auditLoadReducer,
  auditPagePresentation,
  INITIAL_AUDIT_LOAD_STATE,
  isLatestAuditRequest,
} from './auditPageModel';

const PAGE_SIZE = 15;

interface AuditPageProps {
  state: Pick<State, 'search' | 'orgs'>;
  update: WorkspaceActions['update'];
  customerName: WorkspaceActions['customerName'];
}

export default function AuditPage({ state, update, customerName }: AuditPageProps) {
  const [filters, setFilters] = useState<AuditFilterValues>({
    ...DEFAULT_AUDIT_FILTERS,
  });
  const [page, setPage] = useState(1);
  const [retry, setRetry] = useState(0);
  const [loadState, dispatchLoad] = useReducer(auditLoadReducer, INITIAL_AUDIT_LOAD_STATE);
  const requestVersion = useRef(0);

  const invalidDateRange = Boolean(
    filters.startDate && filters.endDate && filters.startDate > filters.endDate,
  );

  const options = getAuditFilterOptions(state.orgs);
  const { response, error } = loadState;
  const loading = loadState.status === 'loading';
  const hasFilters = Boolean(
    state.search ||
      filters.actor ||
      filters.action ||
      filters.customer ||
      filters.result ||
      filters.startDate ||
      filters.endDate,
  );
  const presentation = auditPagePresentation(invalidDateRange, loadState, hasFilters);

  useEffect(() => {
    if (invalidDateRange) {
      return;
    }

    const version = ++requestVersion.current;
    const params = buildAuditQueryParams(state.search, filters, page, PAGE_SIZE);

    dispatchLoad({ type: 'request', requestId: version });

    api<AuditPageResponse>(`audit?${params.toString()}`)
      .then((result) => {
        if (!isLatestAuditRequest(version, requestVersion.current)) return;
        dispatchLoad({ type: 'success', requestId: version, response: result });
        if (result.total > 0 && result.page > result.pageCount) {
          setPage(result.pageCount);
        }
      })
      .catch((caught) => {
        if (!isLatestAuditRequest(version, requestVersion.current)) return;
        dispatchLoad({
          type: 'failure',
          requestId: version,
          error:
            caught instanceof ApiError ? caught.message : 'Het auditlog kon niet worden geladen.',
        });
      });
  }, [filters, invalidDateRange, page, retry, state.search]);

  function handleSearchChange(value: string) {
    update({ search: value });
    setPage(1);
  }

  function handleFiltersChange(changes: Partial<AuditFilterValues>) {
    const updated = auditFiltersChanged(filters, changes);
    setFilters(updated.filters);
    setPage(updated.page);
  }

  function clearFilters() {
    const cleared = auditFiltersCleared();
    update({ search: cleared.search });
    setFilters(cleared.filters);
    setPage(cleared.page);
  }

  return (
    <div className="fragment">
      <PageHeader title="Auditlog" sub="Controleer geregistreerde acties in het SOC-platform." />

      <Panel
        title="Activiteit"
        sub={
          presentation === 'invalid-period'
            ? 'Controleer de gekozen periode'
            : loading
              ? 'Auditgegevens laden'
              : `${response.total} gebeurtenissen`
        }
      >
        <AuditFilters
          search={state.search}
          filters={filters}
          options={options}
          onSearchChange={handleSearchChange}
          onFiltersChange={handleFiltersChange}
          onClear={clearFilters}
        />

        {presentation === 'invalid-period' ? (
          <ErrorState
            title="Ongeldige periode"
            description="De einddatum mag niet vóór de begindatum liggen."
          />
        ) : presentation === 'loading' ? (
          <LoadingState label="Auditgegevens laden..." />
        ) : presentation === 'error' ? (
          <ErrorState
            title="Auditlog kon niet worden geladen"
            description={error ?? 'Het auditlog kon niet worden geladen.'}
            onRetry={() => setRetry((current) => current + 1)}
          />
        ) : presentation === 'empty' || presentation === 'filtered-empty' ? (
          <EmptyState
            title={
              presentation === 'filtered-empty'
                ? 'Geen overeenkomende auditrecords'
                : 'Geen auditrecords beschikbaar'
            }
            description={
              presentation === 'filtered-empty'
                ? 'Geen auditlogs gevonden. Pas de filters aan of wis ze.'
                : 'Er zijn nog geen auditlogs beschikbaar.'
            }
          />
        ) : (
          <>
            <Table head={['Tijd', 'Gebruiker', 'Actie', 'Klant', 'Object', 'Resultaat']}>
              {response.items.map((entry) => (
                <tr key={entry.id}>
                  <td>{fmt(entry.createdAt)}</td>
                  <td>{entry.actor || 'Onbekende actor'}</td>
                  <td>{entry.action}</td>
                  <td>{entry.organizationId ? customerName(entry.organizationId) : '—'}</td>
                  <td>{entry.target || '—'}</td>
                  <td>
                    {entry.result === 'success'
                      ? 'Geslaagd'
                      : entry.result === 'denied'
                        ? 'Geweigerd'
                        : 'Onbekend'}
                  </td>
                </tr>
              ))}
            </Table>

            <Pagination
              label="Auditlog paginering"
              page={response.page}
              pageCount={response.pageCount}
              firstRecord={(response.page - 1) * response.pageSize + 1}
              lastRecord={(response.page - 1) * response.pageSize + response.items.length}
              totalRecords={response.total}
              setPage={setPage}
            />
          </>
        )}
      </Panel>
    </div>
  );
}
