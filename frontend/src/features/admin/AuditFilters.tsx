import { Button } from '../../components/Ui';
import type { AuditFilterOptions, AuditFilterValues, AuditSortOrder } from './auditFilterUtils';

interface AuditFiltersProps {
  search: string;
  filters: AuditFilterValues;
  options: AuditFilterOptions;
  onSearchChange: (value: string) => void;
  onFiltersChange: (changes: Partial<AuditFilterValues>) => void;
  onClear: () => void;
}

export default function AuditFilters({
  search,
  filters,
  options,
  onSearchChange,
  onFiltersChange,
  onClear,
}: AuditFiltersProps) {
  return (
    <div className="filters">
      <label className="field">
        <span>Zoeken</span>
        <input
          type="search"
          placeholder="Zoek gebruiker, actie of klant"
          value={search}
          onChange={(event) => onSearchChange(event.target.value)}
        />
      </label>

      <label className="field">
        <span>Gebruiker / systeemactor</span>
        <input
          type="search"
          placeholder="Actor"
          value={filters.actor}
          onChange={(event) => onFiltersChange({ actor: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Actie</span>
        <input
          type="search"
          placeholder="Actie"
          value={filters.action}
          onChange={(event) => onFiltersChange({ action: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Klant</span>
        <select
          value={filters.customer}
          onChange={(event) => onFiltersChange({ customer: event.target.value })}
        >
          <option value="">Alle klanten</option>
          {options.customers.map((customer) => (
            <option key={customer.id} value={customer.id}>
              {customer.name}
            </option>
          ))}
          <option value="no-customer">Geen klantcontext</option>
        </select>
      </label>

      <label className="field">
        <span>Resultaat</span>
        <select
          value={filters.result}
          onChange={(event) => onFiltersChange({ result: event.target.value })}
        >
          <option value="">Alle resultaten</option>
          <option value="unknown">Resultaat onbekend</option>
          <option value="success">Geslaagd</option>
          <option value="denied">Geweigerd</option>
        </select>
      </label>

      <label className="field">
        <span>Vanaf</span>
        <input
          type="date"
          value={filters.startDate}
          onChange={(event) => onFiltersChange({ startDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Tot en met</span>
        <input
          type="date"
          value={filters.endDate}
          onChange={(event) => onFiltersChange({ endDate: event.target.value })}
        />
      </label>

      <label className="field">
        <span>Sorteren op tijd</span>
        <select
          value={filters.sortOrder}
          onChange={(event) => {
            const sortOrder: AuditSortOrder = event.target.value === 'oldest' ? 'oldest' : 'newest';

            onFiltersChange({ sortOrder });
          }}
        >
          <option value="newest">Nieuwste eerst</option>
          <option value="oldest">Oudste eerst</option>
        </select>
      </label>

      <Button onClick={onClear}>Filters wissen</Button>
    </div>
  );
}
