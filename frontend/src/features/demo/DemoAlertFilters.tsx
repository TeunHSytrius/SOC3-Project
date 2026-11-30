import { Button } from '../../components/Ui';
import { demoAlertStatuses } from './demoAlerts';
import {
  demoAlertPriorities,
  type DemoAlertFilterValues,
  type DemoAlertSortOrder,
} from './demoAlertFilterUtils';

interface DemoAlertFiltersProps {
  search: string;
  filters: DemoAlertFilterValues;
  invalidDateRange: boolean;
  onSearchChange: (value: string) => void;
  onFiltersChange: (changes: Partial<DemoAlertFilterValues>) => void;
  onClear: () => void;
}

export default function DemoAlertFilters({
  search,
  filters,
  invalidDateRange,
  onSearchChange,
  onFiltersChange,
  onClear,
}: DemoAlertFiltersProps) {
  return (
    <div className="filters demo-alert-filters" role="group" aria-label="Meldingen filteren">
      <label className="field demo-alert-filters__search">
        <span>Zoeken</span>
        <input
          type="search"
          placeholder="Zoek titel, klant of bron"
          value={search}
          onChange={(event) => onSearchChange(event.target.value)}
        />
      </label>

      <label className="field">
        <span>Prioriteit</span>
        <select
          value={filters.priority}
          onChange={(event) =>
            onFiltersChange({ priority: event.target.value as DemoAlertFilterValues['priority'] })
          }
        >
          <option value="">Alle prioriteiten</option>
          {demoAlertPriorities.map((priority) => (
            <option key={priority} value={priority}>
              {priority}
            </option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Status</span>
        <select
          value={filters.status}
          onChange={(event) =>
            onFiltersChange({ status: event.target.value as DemoAlertFilterValues['status'] })
          }
        >
          <option value="">Alle statussen</option>
          {demoAlertStatuses.map((status) => (
            <option key={status} value={status}>
              {status}
            </option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Ontvangen vanaf</span>
        <input
          type="date"
          value={filters.startDate}
          aria-invalid={invalidDateRange}
          onChange={(event) => onFiltersChange({ startDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Ontvangen tot en met</span>
        <input
          type="date"
          value={filters.endDate}
          aria-invalid={invalidDateRange}
          onChange={(event) => onFiltersChange({ endDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Sorteren</span>
        <select
          value={filters.sortOrder}
          onChange={(event) =>
            onFiltersChange({ sortOrder: event.target.value as DemoAlertSortOrder })
          }
        >
          <option value="newest">Nieuwste eerst</option>
          <option value="oldest">Oudste eerst</option>
          <option value="priority">Prioriteit (hoog naar laag)</option>
        </select>
      </label>

      <Button onClick={onClear}>Filters wissen</Button>
    </div>
  );
}
