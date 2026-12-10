import { api } from './api';
import {
  workQueuePath,
  type WorkQueueDetail,
  type WorkQueueFilterValues,
  type WorkQueuePage,
} from '../features/workqueue/workQueue';

export function loadWorkQueue(
  filters: WorkQueueFilterValues,
  page: number,
  pageSize?: number,
): Promise<WorkQueuePage> {
  return api<WorkQueuePage>(workQueuePath(filters, page, pageSize));
}

export function loadWorkQueueDetail(
  organizationId: string,
  alertId: string,
): Promise<WorkQueueDetail> {
  return api<WorkQueueDetail>(
    `workqueue/${encodeURIComponent(organizationId)}/${encodeURIComponent(alertId)}`,
  );
}
