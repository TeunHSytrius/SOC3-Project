import { useState } from 'react';
import { PageHeader, Panel } from '../../components/Ui';
import Pagination from '../../components/Pagination';
import { usePagination } from '../../hooks/usePagination';
import type { State } from '../../types/soc';
import type { Navigate } from '../../types/workspace';
import DemoAlertDetails from './DemoAlertDetails';
import DemoAlertFilters from './DemoAlertFilters';
import DemoAlertTable from './DemoAlertTable';
import { getDemoAlerts } from './demoAlerts';
import {
  DEFAULT_DEMO_ALERT_FILTERS,
  filterAndSortDemoAlerts,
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
  const matchingAlerts = filterAndSortDemoAlerts(alerts, searchQuery, filters);
  const pagination = usePagination(matchingAlerts, 12);
  const selectedAlert = alerts.find((alert) => alert.id === state.selected);

  // Every filter or sort change starts again on page 1.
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

  if (selectedAlert) {
    return <DemoAlertDetails alert={selectedAlert} onBack={() => navigate('alerts')} />;
  }

  return (
    <div className="fragment">
      <PageHeader title="Alerts" sub="Overzicht van beveiligingsmeldingen" />
      <Panel title="Meldingen" sub={matchingAlerts.length + ' voorbeeldmeldingen'}>
        <DemoAlertFilters
          search={searchQuery}
          filters={filters}
          onSearchChange={handleSearchChange}
          onFiltersChange={handleFiltersChange}
          onClear={clearFilters}
        />
        <DemoAlertTable
          alerts={pagination.visibleRecords}
          onOpen={(alertId) => navigate('alerts', alertId)}
        />
        {pagination.pageCount > 1 && (
          <Pagination {...pagination} label="Voorbeeldmeldingen paginering" />
        )}
      </Panel>
    </div>
  );
}
