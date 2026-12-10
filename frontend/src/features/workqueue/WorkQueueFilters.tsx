import { Button } from '../../components/Ui';
import {
  priorityLabel,
  statusLabel,
  workQueuePriorities,
  workQueueStatuses,
  type WorkQueueFilterValues,
  type WorkQueueSortOrder,
} from './workQueue';

interface WorkQueueFiltersProps {
  filters: WorkQueueFilterValues;
  invalidDateRange: boolean;
  onChange: (changes: Partial<WorkQueueFilterValues>) => void;
  onClear: () => void;
}

// The customer filter is the customer selector in the AppShell header.
export default function WorkQueueFilters({
  filters,
  invalidDateRange,
  onChange,
  onClear,
}: WorkQueueFiltersProps) {
  return (
    <div className="filters workqueue-filters" role="group" aria-label="Werkvoorraad filteren">
      <label className="field">
        <span>Status</span>
        <select
          value={filters.status}
          onChange={(event) =>
            onChange({ status: event.target.value as WorkQueueFilterValues['status'] })
          }
        >
          <option value="">Openstaand</option>
          {workQueueStatuses.map((status) => (
            <option key={status} value={status}>
              {statusLabel(status)}
            </option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Prioriteit</span>
        <select
          value={filters.priority}
          onChange={(event) =>
            onChange({ priority: event.target.value as WorkQueueFilterValues['priority'] })
          }
        >
          <option value="">Alle prioriteiten</option>
          {workQueuePriorities.map((priority) => (
            <option key={priority} value={priority}>
              {priorityLabel(priority)}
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
          onChange={(event) => onChange({ startDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Ontvangen tot en met</span>
        <input
          type="date"
          value={filters.endDate}
          aria-invalid={invalidDateRange}
          onChange={(event) => onChange({ endDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Sorteren</span>
        <select
          value={filters.sortOrder}
          onChange={(event) => onChange({ sortOrder: event.target.value as WorkQueueSortOrder })}
        >
          <option value="oldest">Oudste eerst (FIFO)</option>
          <option value="newest">Nieuwste eerst</option>
          <option value="priority">Prioriteit (hoog naar laag)</option>
        </select>
      </label>

      <Button onClick={onClear}>Filters wissen</Button>
    </div>
  );
}
