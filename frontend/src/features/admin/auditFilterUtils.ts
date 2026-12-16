import type { AuditRow, Organization } from '../../types/soc';
import { localDate } from '../../utils/date';

export type AuditSortOrder = 'newest' | 'oldest';

export interface AuditFilterValues {
  actor: string;
  action: string;
  customer: string;
  result: string;
  startDate: string;
  endDate: string;
  sortOrder: AuditSortOrder;
}

export interface AuditFilterOptions {
  customers: { id: string; name: string }[];
}

export const DEFAULT_AUDIT_FILTERS: AuditFilterValues = {
  actor: '',
  action: '',
  customer: '',
  result: '',
  startDate: '',
  endDate: '',
  sortOrder: 'newest',
};

export function buildAuditQueryParams(
  search: string,
  filters: AuditFilterValues,
  page: number,
  pageSize: number,
): URLSearchParams {
  const params = new URLSearchParams();
  params.set('page', String(page));
  params.set('pageSize', String(pageSize));
  params.set('sort', filters.sortOrder);
  if (search.trim()) params.set('search', search.trim());
  if (filters.actor.trim()) params.set('actor', filters.actor.trim());
  if (filters.action.trim()) params.set('action', filters.action.trim());
  if (filters.customer) params.set('organization', filters.customer);
  if (filters.result) params.set('result', filters.result);
  if (filters.startDate) params.set('startDate', filters.startDate);
  if (filters.endDate) params.set('endDate', filters.endDate);
  return params;
}

export function getAuditFilterOptions(
  organizations: Pick<Organization, 'id' | 'name'>[],
): AuditFilterOptions {
  const customers = organizations
    .map(({ id, name }) => ({ id, name }))
    .sort((a, b) => a.name.localeCompare(b.name, 'nl'));
  return { customers };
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

      const matchesResult = !filters.result || (entry.result || 'unknown') === filters.result;

      const date = localDate(entry.createdAt);

      const matchesStartDate = !filters.startDate || date >= filters.startDate;

      const matchesEndDate = !filters.endDate || date <= filters.endDate;

      return (
        matchesSearch &&
        matchesActor &&
        matchesAction &&
        matchesCustomer &&
        matchesResult &&
        matchesStartDate &&
        matchesEndDate
      );
    })
    .sort((a, b) => {
      const difference = new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime();

      return filters.sortOrder === 'oldest' ? difference : -difference;
    });
}
