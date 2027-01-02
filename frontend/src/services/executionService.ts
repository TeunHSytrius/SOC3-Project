import { api } from './api';
import {
  executionPath,
  toIsoTime,
  type ExecutionDraft,
  type ReturnDraft,
  type TicketExecution,
} from '../features/workqueue/execution';

export function loadExecution(organizationId: string, alertId: string): Promise<TicketExecution> {
  return api<TicketExecution>(executionPath(organizationId, alertId));
}

export function recordExecution(
  organizationId: string,
  current: TicketExecution,
  draft: ExecutionDraft,
): Promise<TicketExecution> {
  return api<TicketExecution>(executionPath(organizationId, current.alertId), {
    ...draft,
    performedAt: toIsoTime(draft.performedAt),
    ticketRowVersion: current.ticketRowVersion,
  });
}

export function returnExecution(
  organizationId: string,
  current: TicketExecution,
  draft: ReturnDraft,
): Promise<void> {
  return api<void>(`${executionPath(organizationId, current.alertId)}/return`, {
    ...draft,
    ticketRowVersion: current.ticketRowVersion,
  });
}
