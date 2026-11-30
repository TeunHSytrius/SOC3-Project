import { useState } from 'react';
import Pagination from '../../components/Pagination';
import { EmptyState, ErrorState } from '../../components/PageStates';
import { Panel, PageHeader, Table } from '../../components/Ui';
import { usePagination } from '../../hooks/usePagination';
import { fmt } from '../../types/domain';
import type { State } from '../../types/soc';
import type { WorkspaceActions } from '../../types/workspace';
import AuditFilters from './AuditFilters';
import {
  DEFAULT_AUDIT_FILTERS,
  filterAuditEntries,
  getAuditFilterOptions,
  type AuditFilterValues,
} from './auditFilterUtils';

const PAGE_SIZE = 15;

interface AuditPageProps {
  state: Pick<State, 'audit' | 'search'>;
  update: WorkspaceActions['update'];
  customerName: WorkspaceActions['customerName'];
}

export default function AuditPage({ state, update, customerName }: AuditPageProps) {
  const [filters, setFilters] = useState<AuditFilterValues>({
    ...DEFAULT_AUDIT_FILTERS,
  });

  const invalidDateRange = Boolean(
    filters.startDate && filters.endDate && filters.startDate > filters.endDate,
  );

  const options = getAuditFilterOptions(state.audit, customerName);

  const matchingEntries = invalidDateRange
    ? []
    : filterAuditEntries(state.audit, state.search, filters, customerName);

  const pagination = usePagination(matchingEntries, PAGE_SIZE);

  function handleSearchChange(value: string) {
    update({ search: value });
    pagination.setPage(1);
  }

  function handleFiltersChange(changes: Partial<AuditFilterValues>) {
    setFilters((current) => ({ ...current, ...changes }));
    pagination.setPage(1);
  }

  function clearFilters() {
    update({ search: '' });
    setFilters({ ...DEFAULT_AUDIT_FILTERS });
    pagination.setPage(1);
  }

  return (
    <div className="fragment">
      <PageHeader title="Auditlog" sub="Controleer geregistreerde acties in het SOC-platform." />

      <Panel
        title="Activiteit"
        sub={
          invalidDateRange
            ? 'Controleer de gekozen periode'
            : `${matchingEntries.length} gebeurtenissen`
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

        {invalidDateRange ? (
          <ErrorState
            title="Ongeldige periode"
            description="De einddatum mag niet vóór de begindatum liggen."
          />
        ) : matchingEntries.length === 0 ? (
          <EmptyState
            title="Geen resultaten"
            description={
              state.audit.length === 0
                ? 'Er zijn nog geen auditlogs beschikbaar.'
                : 'Geen auditlogs gevonden. Pas de filters aan.'
            }
          />
        ) : (
          <>
            <Table head={['Tijd', 'Gebruiker', 'Actie', 'Klant', 'Object']}>
              {pagination.visibleRecords.map((entry) => (
                <tr key={entry.id}>
                  <td>{fmt(entry.createdAt)}</td>
                  <td>{entry.actor}</td>
                  <td>{entry.action}</td>
                  <td>{entry.organizationId ? customerName(entry.organizationId) : '—'}</td>
                  <td>{entry.target || '—'}</td>
                </tr>
              ))}
            </Table>

            <Pagination {...pagination} label="Auditlog paginering" />
          </>
        )}
      </Panel>
    </div>
  );
}
