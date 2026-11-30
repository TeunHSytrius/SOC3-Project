import {
  demoAlertPriorities,
  type DemoAlert,
  type DemoAlertPriority,
  type DemoAlertStatus,
} from './demoAlerts';

export type DemoAlertSortOrder = 'newest' | 'oldest' | 'priority';

export interface DemoAlertFilterValues {
  priority: '' | DemoAlertPriority;
  status: '' | DemoAlertStatus;
  startDate: string;
  endDate: string;
  sortOrder: DemoAlertSortOrder;
}

export const DEFAULT_DEMO_ALERT_FILTERS: Readonly<DemoAlertFilterValues> = Object.freeze({
  priority: '',
  status: '',
  startDate: '',
  endDate: '',
  sortOrder: 'newest',
});

// ISO dates (yyyy-mm-dd) compare correctly as strings.
export function isInvalidDateRange({ startDate, endDate }: DemoAlertFilterValues): boolean {
  return Boolean(startDate && endDate && startDate > endDate);
}

function priorityIndex(priority: DemoAlertPriority): number {
  return demoAlertPriorities.indexOf(priority);
}

// Compare against the local calendar date, matching what the user sees in the table.
function localDate(value: string): string {
  const date = new Date(value);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}

function receivedTime(alert: DemoAlert): number {
  return new Date(alert.receivedAt).getTime();
}

// Pure function so the same filter/sort rules can later become API query parameters
// (q, priority, status, from, to, sort) without changing the page component.
export function filterAndSortDemoAlerts(
  alerts: DemoAlert[],
  search: string,
  filters: DemoAlertFilterValues,
): DemoAlert[] {
  const searchQuery = search.trim().toLowerCase();

  return alerts
    .filter((alert) => {
      const searchableValues = [alert.number, alert.title, alert.organizationName, alert.source];
      const matchesSearch =
        !searchQuery || searchableValues.some((value) => value.toLowerCase().includes(searchQuery));
      const matchesPriority = !filters.priority || alert.priority === filters.priority;
      const matchesStatus = !filters.status || alert.status === filters.status;
      const date = localDate(alert.receivedAt);
      const matchesStartDate = !filters.startDate || date >= filters.startDate;
      const matchesEndDate = !filters.endDate || date <= filters.endDate;

      return (
        matchesSearch && matchesPriority && matchesStatus && matchesStartDate && matchesEndDate
      );
    })
    .sort((a, b) => {
      if (filters.sortOrder === 'oldest') {
        return receivedTime(a) - receivedTime(b);
      }

      if (filters.sortOrder === 'priority') {
        // Newest first within the same priority.
        return (
          priorityIndex(a.priority) - priorityIndex(b.priority) || receivedTime(b) - receivedTime(a)
        );
      }

      return receivedTime(b) - receivedTime(a);
    });
}
