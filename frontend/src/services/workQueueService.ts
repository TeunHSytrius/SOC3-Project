import { api } from './api';
import {
  workQueuePath,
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
