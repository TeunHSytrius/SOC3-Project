import type { DemoAlert, DemoAlertHistoryEvent } from './demoAlerts';

// Only searches the alerts of the current customer context, so an id from
// another customer is treated as unknown.
export function findDemoAlert(alerts: DemoAlert[], id: string | null): DemoAlert | undefined {
  return id ? alerts.find((alert) => alert.id === id) : undefined;
}

export function sortHistoryOldestFirst(
  history: DemoAlertHistoryEvent[] = [],
): DemoAlertHistoryEvent[] {
  return [...history].sort((a, b) => new Date(a.at).getTime() - new Date(b.at).getTime());
}
