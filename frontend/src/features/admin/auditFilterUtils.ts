import type { AuditRow } from '../../types/soc';

export type AuditSortOrder = 'newest' | 'oldest';

export interface AuditFilterValues {
  actor: string;
  action: string;
  customer: string;
  startDate: string;
  endDate: string;
  sortOrder: AuditSortOrder;
}

export interface AuditFilterOptions {
  actors: string[];
  actions: string[];
  customers: { id: string; name: string }[];
}

export const DEFAULT_AUDIT_FILTERS: AuditFilterValues = {
  actor: '',
  action: '',
  customer: '',
  startDate: '',
  endDate: '',
  sortOrder: 'newest',
};

// Gebruik de lokale datum voor het vergelijken met de datumfilters.
function localDate(value: string): string {
  const date = new Date(value);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}

export function getAuditFilterOptions(
  entries: AuditRow[],
  customerName: (id: string) => string,
): AuditFilterOptions {
  const actors = [...new Set(entries.map((entry) => entry.actor))].sort((a, b) =>
    a.localeCompare(b, 'nl'),
  );

  const actions = [...new Set(entries.map((entry) => entry.action))].sort((a, b) =>
    a.localeCompare(b, 'nl'),
  );

  const customers = [
    ...new Set(
      entries.map((entry) => entry.organizationId).filter((id): id is string => id !== null),
    ),
  ]
    .map((id) => ({
      id,
      name: customerName(id),
    }))
    .sort((a, b) => a.name.localeCompare(b.name, 'nl'));

  return { actors, actions, customers };
}

export function filterAuditEntries(
  entries: AuditRow[],
  search: string,
  filters: AuditFilterValues,
  customerName: (id: string) => string,
): AuditRow[] {
  const searchQuery = search.trim().toLowerCase();

  return entries
    .filter((entry) => {
      const customer = entry.organizationId ? customerName(entry.organizationId) : '';

      const searchableValues = [entry.actor, entry.action, entry.target, customer];

      const matchesSearch =
        !searchQuery ||
        searchableValues.some((value) =>
          String(value || '')
            .toLowerCase()
            .includes(searchQuery),
        );

      const matchesActor = !filters.actor || entry.actor === filters.actor;

      const matchesAction = !filters.action || entry.action === filters.action;

      const matchesCustomer =
        !filters.customer ||
        (filters.customer === 'no-customer'
          ? entry.organizationId === null
          : entry.organizationId === filters.customer);

      const date = localDate(entry.createdAt);

      const matchesStartDate = !filters.startDate || date >= filters.startDate;

      const matchesEndDate = !filters.endDate || date <= filters.endDate;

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
      const difference = new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime();

      return filters.sortOrder === 'oldest' ? difference : -difference;
    });
}
