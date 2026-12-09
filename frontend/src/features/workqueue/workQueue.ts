// Contract of GET api/v1/workqueue; see docs/WORKQUEUE.md.

export const workQueueStatuses = Object.freeze([
  'New',
  'PendingReview',
  'UnderReview',
  'Escalated',
  'Dismissed',
  'Resolved',
] as const);
export type WorkQueueStatus = (typeof workQueueStatuses)[number];

// Ordered from highest to lowest.
export const workQueuePriorities = Object.freeze([
  'Immediate',
  'Urgent',
  'High',
  'Moderate',
  'Low',
] as const);
export type WorkQueuePriority = (typeof workQueuePriorities)[number];

export type WorkQueueSortOrder = 'newest' | 'oldest';

export interface WorkQueueItem {
  id: string;
  number: string;
  organizationId: string;
  organizationName: string;
  scopeId: string;
  title: string | null;
  source: string | null;
  status: WorkQueueStatus;
  priority: WorkQueuePriority | null;
  ownerId: string | null;
  ownerName: string | null;
  receivedAt: string;
  deadline: string | null;
  slaStatus: string | null;
  ticketId: string | null;
}

export interface WorkQueuePage {
  items: WorkQueueItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface WorkQueueFilterValues {
  organizationId: string;
  status: '' | WorkQueueStatus;
  priority: '' | WorkQueuePriority;
  startDate: string;
  endDate: string;
  sortOrder: WorkQueueSortOrder;
}

export const DEFAULT_WORK_QUEUE_FILTERS: Readonly<WorkQueueFilterValues> = Object.freeze({
  organizationId: '',
  status: '',
  priority: '',
  startDate: '',
  endDate: '',
  sortOrder: 'newest',
});

export const WORK_QUEUE_PAGE_SIZE = 25;

const statusLabels: Record<WorkQueueStatus, string> = {
  New: 'Nieuw',
  PendingReview: 'Wacht op beoordeling',
  UnderReview: 'In beoordeling',
  Escalated: 'Geëscaleerd',
  Dismissed: 'Afgewezen',
  Resolved: 'Afgehandeld',
};

const priorityLabels: Record<WorkQueuePriority, string> = {
  Immediate: 'Kritiek',
  Urgent: 'Urgent',
  High: 'Hoog',
  Moderate: 'Gemiddeld',
  Low: 'Laag',
};

export function statusLabel(status: WorkQueueStatus): string {
  return statusLabels[status] ?? status;
}

// A missing priority is shown as missing, never as a default level.
export function priorityLabel(priority: WorkQueuePriority | null): string {
  return priority ? (priorityLabels[priority] ?? priority) : 'Niet vastgesteld';
}

export function statusKind(status: WorkQueueStatus): string {
  switch (status) {
    case 'New':
      return 'blue';
    case 'PendingReview':
    case 'UnderReview':
      return 'warn';
    case 'Escalated':
      return 'danger';
    case 'Resolved':
      return 'good';
    default:
      return 'neutral';
  }
}

export function priorityKind(priority: WorkQueuePriority | null): string {
  switch (priority) {
    case 'Immediate':
      return 'critical';
    case 'Urgent':
    case 'High':
      return 'danger';
    case 'Moderate':
      return 'warn';
    default:
      return 'neutral';
  }
}

// ISO dates (yyyy-mm-dd) compare correctly as strings.
export function isInvalidDateRange({ startDate, endDate }: WorkQueueFilterValues): boolean {
  return Boolean(startDate && endDate && startDate > endDate);
}

function localDay(date: string, end: boolean): string {
  const [year, month, day] = date.split('-').map(Number);
  return end
    ? new Date(year, month - 1, day, 23, 59, 59, 999).toISOString()
    : new Date(year, month - 1, day, 0, 0, 0, 0).toISOString();
}

// The API filters on instants; a chosen day covers that whole day in the user's time zone.
export function workQueuePath(
  filters: WorkQueueFilterValues,
  page = 1,
  pageSize = WORK_QUEUE_PAGE_SIZE,
): string {
  const params = new URLSearchParams();
  if (filters.organizationId) params.set('organizationId', filters.organizationId);
  if (filters.status) params.set('status', filters.status);
  if (filters.priority) params.set('priority', filters.priority);
  if (filters.startDate) params.set('from', localDay(filters.startDate, false));
  if (filters.endDate) params.set('to', localDay(filters.endDate, true));
  params.set('sort', filters.sortOrder);
  params.set('page', String(page));
  params.set('pageSize', String(pageSize));
  return 'workqueue?' + params.toString();
}

export function pageCount({ totalCount, pageSize }: WorkQueuePage): number {
  return Math.max(1, Math.ceil(totalCount / pageSize));
}
