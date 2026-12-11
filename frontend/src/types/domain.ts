import type { Role } from './soc';

export const roles: Role[] = [
  'Analist',
  'Senior analist',
  'Beheerder',
  'Klant',
  'Accountmanager',
  'Ticket Intake Officer',
  'Security Coordinator',
  'System Owner',
  'SOC-teamleider',
];

export const fmt = (date: string | null | undefined) =>
  date
    ? new Date(date).toLocaleString('nl-NL', {
        day: '2-digit',
        month: 'short',
        hour: '2-digit',
        minute: '2-digit',
      })
    : '—';
