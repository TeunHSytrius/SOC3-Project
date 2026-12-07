import type { DemoAlert } from './demoAlerts';

export function priorityKind(priority: DemoAlert['priority']): string {
  switch (priority) {
    case 'Kritiek':
      return 'critical';
    case 'Hoog':
      return 'danger';
    case 'Gemiddeld':
      return 'warn';
    case 'Laag':
      return 'neutral';
  }
}

export function statusKind(status: DemoAlert['status']): string {
  switch (status) {
    case 'Nieuw':
      return 'blue';
    case 'In beoordeling':
      return 'warn';
    case 'Afgehandeld':
      return 'good';
  }
}
