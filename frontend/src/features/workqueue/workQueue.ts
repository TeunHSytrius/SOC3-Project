import type { SlaIndicatorData } from '../shared/slaIndicatorData';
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

export type WorkQueueSortOrder = 'oldest' | 'newest' | 'priority';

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
  /** Current responsible; see responsibleFor for the leading entity. */
  ownerId: string | null;
  ownerName: string | null;
  responsibleFor: WorkQueueResponsibleFor;
  receivedAt: string;
  deadline: string | null;
  slaStatus: string | null;
  ticketId: string | null;
  ticketNumber: string | null;
  ticketStatus: string | null;
  ticketOwnerId: string | null;
  investigationStatus: string | null;
}

export type WorkQueueResponsibleFor = 'Alert' | 'Ticket' | 'Investigation';

export type WorkQueueHistoryOrigin = 'Alert' | 'Ticket';

// Same shape as the backend AlertEvent (At, Actor, Text); prepared in US-05A.
// US-05 adds the origin: alert and ticket history arrive merged.
export interface WorkQueueHistoryEvent {
  at: string;
  actor: string;
  text: string;
  origin?: WorkQueueHistoryOrigin;
}

/** One present OCSF field from the normalized payload (US-02 normalizes). */
export interface OcsfField {
  path: string;
  value: string;
}

/** The linked ticket with its own values (US-05). */
export interface WorkQueueTicketDetail {
  id: string;
  number: string;
  title: string | null;
  status: string;
  priority: WorkQueuePriority | null;
  ownerId: string | null;
  ownerName: string | null;
  deadline: string | null;
  investigationStatus: string | null;
}

export interface WorkQueueDetail {
  sla?: SlaIndicatorData | null;
  restricted?: boolean;
  item: WorkQueueItem;
  description: string | null;
  classification: string | null;
  occurredAt: string | null;
  firstHandledAt: string | null;
  history: WorkQueueHistoryEvent[];
  /** The payload as received, as plain text; null when nothing was stored. */
  original: string | null;
  originalTruncated: boolean;
  /** Null when the alert is not (validly) normalized. */
  ocsfFields: OcsfField[] | null;
  sourceIp: string | null;
  ticket: WorkQueueTicketDetail | null;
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
  // FIFO is the default order (TO §4.2, §9.1; FO AC-02).
  sortOrder: 'oldest',
});

export const WORK_QUEUE_PAGE_SIZE = 50;

// Backend limit on page * pageSize (WorkQueueLimits.MaxResultWindow).
export const WORK_QUEUE_MAX_RESULT_WINDOW = 10_000;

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

// Never offers a page the backend would reject.
export function pageCount({ totalCount, pageSize }: WorkQueuePage): number {
  const reachable = Math.floor(WORK_QUEUE_MAX_RESULT_WINDOW / pageSize);
  return Math.max(1, Math.min(Math.ceil(totalCount / pageSize), reachable));
}

export function isBeyondResultWindow({ totalCount }: WorkQueuePage): boolean {
  return totalCount > WORK_QUEUE_MAX_RESULT_WINDOW;
}

const responsibleLabels: Record<WorkQueueResponsibleFor, string> = {
  Alert: 'melding',
  Ticket: 'ticket',
  Investigation: 'onderzoek',
};

export function responsibleLabel(responsibleFor: WorkQueueResponsibleFor): string {
  return responsibleLabels[responsibleFor] ?? responsibleFor;
}

// The selection in the URL state carries the customer, so a detail opens without the list.
export function selectionKey(item: Pick<WorkQueueItem, 'organizationId' | 'id'>): string {
  return `${item.organizationId}/${item.id}`;
}

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function parseSelection(
  selected: string | null,
): { organizationId: string; alertId: string } | null {
  const [organizationId, alertId, ...rest] = (selected ?? '').split('/');
  return rest.length === 0 && guid.test(organizationId ?? '') && guid.test(alertId ?? '')
    ? { organizationId, alertId }
    : null;
}

export function sortHistoryOldestFirst(
  history: WorkQueueHistoryEvent[] = [],
): WorkQueueHistoryEvent[] {
  return [...history].sort((a, b) => new Date(a.at).getTime() - new Date(b.at).getTime());
}

const ticketStatusLabels: Record<string, string> = {
  Open: 'Open',
  UnderInvestigation: 'In onderzoek',
  WaitingForCustomer: 'Wacht op klant',
  UnderReview: 'In beoordeling',
  Resolved: 'Opgelost',
  Closed: 'Gesloten',
};

const investigationStatusLabels: Record<string, string> = {
  Open: 'Open',
  InProgress: 'Bezig',
  Completed: 'Afgerond',
};

export function ticketStatusLabel(status: string | null): string | null {
  return status === null ? null : (ticketStatusLabels[status] ?? status);
}

export function investigationStatusLabel(status: string | null): string | null {
  return status === null ? null : (investigationStatusLabels[status] ?? status);
}

const historyOriginLabels: Record<WorkQueueHistoryOrigin, string> = {
  Alert: 'Melding',
  Ticket: 'Ticket',
};

// History from before US-05 has no origin and belongs to the alert.
export function historyOriginLabel(origin: WorkQueueHistoryOrigin | undefined): string {
  return historyOriginLabels[origin ?? 'Alert'] ?? origin ?? 'Melding';
}

const ocsfFieldLabels: Record<string, string> = {
  class_name: 'Klasse',
  category_name: 'Categorie',
  activity_name: 'Activiteit',
  severity: 'Ernst',
  time: 'Tijdstip',
  'src_endpoint.ip': 'Bron-IP',
  'src_endpoint.hostname': 'Bron-host',
  'dst_endpoint.ip': 'Doel-IP',
  'dst_endpoint.hostname': 'Doel-host',
  'device.hostname': 'Apparaat',
  'actor.user.name': 'Gebruiker',
  'metadata.product.name': 'Product',
  'metadata.product.vendor_name': 'Leverancier',
};

// Unknown paths are shown as the raw OCSF path rather than hidden.
export function ocsfFieldLabel(path: string): string {
  return ocsfFieldLabels[path] ?? path;
}

// OCSF `time` is epoch milliseconds; shown as a date. Other values are shown as stored.
export function ocsfTimestamp(path: string, value: string): string | null {
  if (path !== 'time' || !/^\d{10,13}$/.test(value)) return null;
  const date = new Date(Number(value));
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

/** After this long a load is reported as slow, without giving up. */
export const SLOW_LOAD_MS = 5000;

export function detailLoadingLabel(slow: boolean): string {
  return slow ? 'Het laden duurt langer dan verwacht. Even geduld...' : 'Melding laden...';
}
