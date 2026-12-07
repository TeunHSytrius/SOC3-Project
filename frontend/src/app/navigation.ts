import type { Role, User } from '../types/soc';
import type { NavigationItem } from '../components/AppMenu';

export type NavigationKey =
  | 'dashboard'
  | 'alerts'
  | 'customers'
  | 'users'
  | 'audit'
  | 'errors'
  | 'account';

export const navigationItems: Readonly<Record<NavigationKey, NavigationItem>> = {
  dashboard: { label: 'Dashboard', href: '/' },
  alerts: { label: 'Alerts', href: '/alerts' },
  customers: { label: 'Klanten', href: '/customers' },
  users: { label: 'Gebruikers & rollen', href: '/users' },
  audit: { label: 'Auditlog', href: '/audit' },
  errors: { label: 'Foutenlog', href: '/errors' },
  account: { label: 'Account', href: '/account' },
};

const basic: readonly NavigationKey[] = ['dashboard', 'account'];
const analyst: readonly NavigationKey[] = ['dashboard', 'alerts', 'account'];

// Alleen links naar schermen die al bestaan. Procesrollen krijgen pas meer
// links zodra hun schermen en rechten bestaan (zie docs/ROLES.md).
export const roleNavigation: Readonly<Record<Role, readonly NavigationKey[]>> = {
  Beheerder: ['dashboard', 'alerts', 'customers', 'users', 'audit', 'errors', 'account'],
  Analist: analyst,
  'Senior analist': analyst,
  Klant: basic,
  Accountmanager: basic,
  'Ticket Intake Officer': basic,
  'Security Coordinator': basic,
  'System Owner': basic,
  'SOC-teamleider': basic,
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
