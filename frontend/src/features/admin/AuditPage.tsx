import { useState } from 'react';
import Pagination from '../../components/Pagination';
import { usePagination } from '../../hooks/usePagination';
import type { State } from '../../types/soc';
import type { WorkspaceActions } from '../../types/workspace';
import { Button, Panel, PageHeader, Table } from '../../components/Ui';
import { fmt } from '../../types/domain';

const PAGE_SIZE = 15;

interface AuditPageProps {
  state: Pick<State, 'audit' | 'search'>;
  update: WorkspaceActions['update'];
  customerName: WorkspaceActions['customerName'];
}

// Zet een tijdstip om naar een lokale datum (YYYY-MM-DD).
function localDate(value: string): string {
  const date = new Date(value);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}

export default function AuditPage({ state, update, customerName }: AuditPageProps) {
  // Onthoud welke filters de gebruiker heeft geselecteerd.
  const [actorFilter, setActorFilter] = useState('');
  const [actionFilter, setActionFilter] = useState('');
  const [customerFilter, setCustomerFilter] = useState('');
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [sortOrder, setSortOrder] = useState('newest');

  const searchQuery = state.search.trim().toLowerCase();

  // Haal alle verschillende gebruikers uit de auditlogs.
  const actors = [...new Set(state.audit.map((entry) => entry.actor))].sort((a, b) =>
    a.localeCompare(b, 'nl'),
  );

  // Haal alle verschillende acties uit de auditlogs.
  const actions = [...new Set(state.audit.map((entry) => entry.action))].sort((a, b) =>
    a.localeCompare(b, 'nl'),
  );

  // Haal de klanten op en zet ze op alfabetische volgorde.
  const customers = [
    ...new Set(
      state.audit.map((entry) => entry.organizationId).filter((id): id is string => id !== null),
    ),
  ]
    .map((id) => ({
      id,
      name: customerName(id),
    }))
    .sort((a, b) => a.name.localeCompare(b.name, 'nl'));

  // Controleer of de einddatum niet voor de begindatum ligt.
  const invalidDateRange = Boolean(startDate && endDate && startDate > endDate);

  // Controleer welke auditlogs aan alle geselecteerde filters voldoen.
  const matchingEntries = state.audit
    .filter((entry) => {
      if (invalidDateRange) {
        return false;
      }

      const searchableValues = [
        entry.actor,
        entry.action,
        entry.target,
        entry.organizationId ? customerName(entry.organizationId) : '',
      ];

      // Controleer de bestaande algemene zoekfunctie.
      const matchesSearch =
        !searchQuery ||
        searchableValues.some((value) =>
          String(value || '')
            .toLowerCase()
            .includes(searchQuery),
        );

      // Controleer de gebruiker, actie en klant.
      const matchesActor = !actorFilter || entry.actor === actorFilter;
      const matchesAction = !actionFilter || entry.action === actionFilter;

      const matchesCustomer =
        !customerFilter ||
        (customerFilter === 'no-customer'
          ? entry.organizationId === null
          : entry.organizationId === customerFilter);

      // Controleer of de auditlog binnen de gekozen periode valt.
      const entryDate = localDate(entry.createdAt);

      const matchesStartDate = !startDate || entryDate >= startDate;
      const matchesEndDate = !endDate || entryDate <= endDate;

      // De auditlog wordt alleen getoond als alle filters kloppen.
      return (
        matchesSearch &&
        matchesActor &&
        matchesAction &&
        matchesCustomer &&
        matchesStartDate &&
        matchesEndDate
      );
    })
    .sort((a, b) => {
      // Sorteer de auditlogs van nieuw naar oud of andersom.
      const difference = new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime();

      return sortOrder === 'oldest' ? difference : -difference;
    });

  // Verdeel de gefilterde auditlogs over pagina's van 15 regels.
  const pagination = usePagination(matchingEntries, PAGE_SIZE);

  // Werk de algemene zoektekst bij en ga terug naar pagina 1.
  function handleSearchChange(value: string) {
    update({ search: value });
    pagination.setPage(1);
  }

  // Werk een gekozen filter bij en ga terug naar pagina 1.
  function handleFilterChange(setFilter: (value: string) => void, value: string) {
    setFilter(value);
    pagination.setPage(1);
  }

  // Wis alle filters en herstel de standaard sortering.
  function clearFilters() {
    update({ search: '' });
    setActorFilter('');
    setActionFilter('');
    setCustomerFilter('');
    setStartDate('');
    setEndDate('');
    setSortOrder('newest');
    pagination.setPage(1);
  }

  return (
    <div className="fragment">
      <PageHeader title="Auditlog" sub="Controleer geregistreerde acties in het SOC-platform." />

      <Panel title="Activiteit" sub={matchingEntries.length + ' gebeurtenissen'}>
        <div className="filters">
          <label className="field">
            <span>Zoeken</span>
            <input
              type="search"
              placeholder="Zoek gebruiker, actie of klant"
              value={state.search}
              onChange={(event) => handleSearchChange(event.target.value)}
            />
          </label>

          <label className="field">
            <span>Gebruiker</span>
            <select
              value={actorFilter}
              onChange={(event) => handleFilterChange(setActorFilter, event.target.value)}
            >
              <option value="">Alle gebruikers</option>
              {actors.map((actor) => (
                <option key={actor} value={actor}>
                  {actor}
                </option>
              ))}
            </select>
          </label>

          <label className="field">
            <span>Actie</span>
            <select
              value={actionFilter}
              onChange={(event) => handleFilterChange(setActionFilter, event.target.value)}
            >
              <option value="">Alle acties</option>
              {actions.map((action) => (
                <option key={action} value={action}>
                  {action}
                </option>
              ))}
            </select>
          </label>

          <label className="field">
            <span>Klant</span>
            <select
              value={customerFilter}
              onChange={(event) => handleFilterChange(setCustomerFilter, event.target.value)}
            >
              <option value="">Alle klanten</option>
              {customers.map((customer) => (
                <option key={customer.id} value={customer.id}>
                  {customer.name}
                </option>
              ))}
              <option value="no-customer">Geen klantcontext</option>
            </select>
          </label>

          <label className="field">
            <span>Vanaf</span>
            <input
              type="date"
              value={startDate}
              onChange={(event) => handleFilterChange(setStartDate, event.target.value)}
            />
          </label>

          <label className="field">
            <span>Tot en met</span>
            <input
              type="date"
              value={endDate}
              onChange={(event) => handleFilterChange(setEndDate, event.target.value)}
            />
          </label>

          <label className="field">
            <span>Sorteren op tijd</span>
            <select
              value={sortOrder}
              onChange={(event) => handleFilterChange(setSortOrder, event.target.value)}
            >
              <option value="newest">Nieuwste eerst</option>
              <option value="oldest">Oudste eerst</option>
            </select>
          </label>

          <Button onClick={clearFilters}>Filters wissen</Button>
        </div>

        {invalidDateRange && (
          <p className="error" role="alert">
            De einddatum mag niet vóór de begindatum liggen.
          </p>
        )}

        <Table
          head={['Tijd', 'Gebruiker', 'Actie', 'Klant', 'Object']}
          empty={!pagination.visibleRecords.length}
        >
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
      </Panel>
    </div>
  );
}
