import { api } from './api';

import type {
  HandoverTicketRequest,
  IntakeAnalyst,
  RegisterTicketRequest,
  TicketIntakePage,
  TicketIntakeResponse,
} from '../types/ticketIntake';

function intakePath(organizationId: string, alertId?: string): string {
  const path = `intake/${encodeURIComponent(organizationId)}`;

  return alertId ? `${path}/${encodeURIComponent(alertId)}` : path;
}

export function loadIntake(organizationId: string, page = 1): Promise<TicketIntakePage> {
  return api<TicketIntakePage>(`${intakePath(organizationId)}?page=${page}`);
}

export function loadIntakeAnalysts(
  organizationId: string,
  alertId: string,
): Promise<IntakeAnalyst[]> {
  return api<IntakeAnalyst[]>(`${intakePath(organizationId, alertId)}/analysts`);
}

export function registerTicket(
  organizationId: string,
  alertId: string,
  request: RegisterTicketRequest,
): Promise<TicketIntakeResponse> {
  return api<TicketIntakeResponse>(`${intakePath(organizationId, alertId)}/register`, {
    ...request,
  });
}

export function handoverTicket(
  organizationId: string,
  alertId: string,
  request: HandoverTicketRequest,
): Promise<TicketIntakeResponse> {
  return api<TicketIntakeResponse>(`${intakePath(organizationId, alertId)}/handover`, {
    ...request,
  });
}
