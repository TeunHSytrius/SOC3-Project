import type { Role, User } from '../types/soc';
import type { NavigationItem } from '../components/AppMenu';

export type NavigationKey =
  | 'dashboard'
  | 'alerts'
  | 'sla'
  | 'customers'
  | 'users'
  | 'keys'
  | 'audit'
  | 'errors'
  | 'account';

export const navigationItems: Readonly<Record<NavigationKey, NavigationItem>> = {
  dashboard: { label: 'Dashboard', href: '/' },
  alerts: { label: 'Werkvoorraad', href: '/alerts' },
  sla: { label: 'SLA-rapportage', href: '/sla' },
  customers: { label: 'Klanten', href: '/customers' },
  users: { label: 'Gebruikers & rollen', href: '/users' },
  keys: { label: 'API-sleutels', href: '/keys' },
  audit: { label: 'Auditlog', href: '/audit' },
  errors: { label: 'Foutenlog', href: '/errors' },
  account: { label: 'Account', href: '/account' },
};

const basic: readonly NavigationKey[] = ['dashboard', 'account'];

// Werkvoorraad volgt WorkQueueService.ViewFor in de backend (docs/WORKQUEUE.md).
const workQueue: readonly NavigationKey[] = ['dashboard', 'alerts', 'account'];

// Alleen links naar schermen die al bestaan. Procesrollen krijgen pas meer
// links zodra hun schermen en rechten bestaan (zie docs/ROLES.md).
export const roleNavigation: Readonly<Record<Role, readonly NavigationKey[]>> = {
  Beheerder: ['dashboard', 'customers', 'users', 'keys', 'audit', 'errors', 'account'],
  Analist: workQueue,
  'Senior analist': workQueue,
  Klant: basic,
  Accountmanager: basic,
  'Ticket Intake Officer': basic,
  'Security Coordinator': workQueue,
  'System Owner': workQueue,
  'SOC-teamleider': ['dashboard', 'alerts', 'sla', 'account'],
};

export function allowedPages(user: User): readonly NavigationKey[] {
  if (user.requiresTwoFactorSetup) {
    return ['account'];
  }

  return Object.hasOwn(roleNavigation, user.role) ? roleNavigation[user.role] : basic;
}

// UI-gemak, geen beveiligingsgrens: de API controleert zelf de rechten.
export function canOpenPage(user: User | null, page: string): boolean {
  return user !== null && (allowedPages(user) as readonly string[]).includes(page);
}

export function getNavigation(user: User): NavigationItem[] {
  return allowedPages(user).map((key) => navigationItems[key]);
}
