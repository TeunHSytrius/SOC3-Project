import { api } from './api';
import {
  classificationPath,
  type AlertClassification,
  type ClassificationDraft,
} from '../features/workqueue/classification';

export function loadClassification(
  organizationId: string,
  alertId: string,
): Promise<AlertClassification> {
  return api<AlertClassification>(classificationPath(organizationId, alertId));
}

export function saveClassification(
  organizationId: string,
  alertId: string,
  draft: ClassificationDraft,
  alertRowVersion: string,
): Promise<AlertClassification> {
  return api<AlertClassification>(classificationPath(organizationId, alertId), {
    ...draft,
    alertRowVersion,
  });
}

export function handoverToCoordinator(
  organizationId: string,
  current: AlertClassification,
  coordinatorId: string,
  explanation: string,
): Promise<void> {
  return api<void>(`${classificationPath(organizationId, current.alertId)}/handover`, {
    coordinatorId,
    explanation,
    alertRowVersion: current.alertRowVersion,
    ticketRowVersion: current.ticketRowVersion,
  });
}
