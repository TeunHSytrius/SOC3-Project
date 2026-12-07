import { useState } from 'react';
import { Button, PageHeader, Panel } from '../../components/Ui';
import { EmptyState, ErrorState } from '../../components/PageStates';
import Pagination from '../../components/Pagination';
import { usePagination } from '../../hooks/usePagination';
import type { State } from '../../types/soc';
import type { Navigate } from '../../types/workspace';
import DemoAlertDetails from './DemoAlertDetails';
import DemoAlertFilters from './DemoAlertFilters';
import DemoAlertTable from './DemoAlertTable';
import { findDemoAlert } from './demoAlertDetailUtils';
import { getDemoAlerts } from './demoAlerts';
import {
  DEFAULT_DEMO_ALERT_FILTERS,
  filterAndSortDemoAlerts,
  isInvalidDateRange,
  type DemoAlertFilterValues,
} from './demoAlertFilterUtils';
import './DemoAlerts.css';

interface DemoAlertsPageProps {
  state: Pick<State, 'orgs' | 'org' | 'selected'>;
  navigate: Navigate;
}

export default function DemoAlertsPage({ state, navigate }: DemoAlertsPageProps) {
  const [searchQuery, setSearchQuery] = useState('');
  const [filters, setFilters] = useState<DemoAlertFilterValues>({
    ...DEFAULT_DEMO_ALERT_FILTERS,
  });
  const alerts = getDemoAlerts(state.orgs, state.org);
  const invalidDateRange = isInvalidDateRange(filters);
  const matchingAlerts = invalidDateRange
    ? []
    : filterAndSortDemoAlerts(alerts, searchQuery, filters);
  const pagination = usePagination(matchingAlerts, 12);
  const selectedAlert = findDemoAlert(alerts, state.selected);

  function handleSearchChange(value: string) {
    setSearchQuery(value);
    pagination.setPage(1);
  }

  function handleFiltersChange(changes: Partial<DemoAlertFilterValues>) {
    setFilters((current) => ({ ...current, ...changes }));
    pagination.setPage(1);
  }

  function clearFilters() {
    setSearchQuery('');
    setFilters({ ...DEFAULT_DEMO_ALERT_FILTERS });
    pagination.setPage(1);
  }

  if (state.selected) {
    const backToAlerts = () => navigate('alerts');

    return selectedAlert ? (
      <DemoAlertDetails alert={selectedAlert} onBack={backToAlerts} />
    ) : (
      <div className="fragment">
        <PageHeader title="Alerts" sub="Overzicht van beveiligingsmeldingen" />
        <Panel title="Melding">
          <EmptyState
            title="Melding niet gevonden"
            description="Deze voorbeeldmelding bestaat niet of hoort niet bij de gekozen klantcontext."
          >
            <Button onClick={backToAlerts}>Terug naar alerts</Button>
          </EmptyState>
        </Panel>
      </div>
    );
  }

  return (
    <div className="fragment">
      <PageHeader title="Alerts" sub="Overzicht van beveiligingsmeldingen" />
      <Panel
        title="Meldingen"
        sub={
          invalidDateRange
            ? 'Controleer de gekozen periode'
            : matchingAlerts.length + ' voorbeeldmeldingen'
        }
      >
        <DemoAlertFilters
          search={searchQuery}
          filters={filters}
          invalidDateRange={invalidDateRange}
          onSearchChange={handleSearchChange}
          onFiltersChange={handleFiltersChange}
          onClear={clearFilters}
        />
        <p className="demo-visually-hidden" role="status" aria-live="polite">
          {/* The invalid-range ErrorState already announces itself via role="alert". */}
          {invalidDateRange ? '' : matchingAlerts.length + ' voorbeeldmeldingen gevonden'}
        </p>
        {invalidDateRange ? (
          <ErrorState
            title="Ongeldige periode"
            description="De datum 'Ontvangen tot en met' mag niet vóór 'Ontvangen vanaf' liggen. Pas een van beide datums aan."
          />
        ) : matchingAlerts.length === 0 ? (
          <EmptyState
            title="Geen meldingen gevonden"
            description={
              alerts.length === 0
                ? 'Er zijn geen voorbeeldmeldingen voor de gekozen klantcontext.'
                : 'Geen voorbeeldmeldingen voldoen aan deze filters. Pas de filters aan of wis ze.'
            }
          >
            {alerts.length > 0 && <Button onClick={clearFilters}>Filters wissen</Button>}
          </EmptyState>
        ) : (
          <>
            <DemoAlertTable
              alerts={pagination.visibleRecords}
              onOpen={(alertId) => navigate('alerts', alertId)}
            />
            {pagination.pageCount > 1 && (
              <Pagination {...pagination} label="Voorbeeldmeldingen paginering" />
            )}
          </>
        )}
      </Panel>
    </div>
  );
}
