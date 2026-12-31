import type { User } from '../types/soc';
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

export function allowedPages(user: User, tenantId = '', scopeId = ''): readonly NavigationKey[] {
  if (!user.isActive) {
    return [];
  }
  if (user.requiresTwoFactorSetup) {
    return ['account'];
  }

  const permissions = user.permissions;
  const pages: NavigationKey[] = ['dashboard'];
  const canViewAlerts = permissions?.workQueueScopes?.some(
    (grant) =>
      (!tenantId || grant.tenantId === tenantId) && (!scopeId || grant.scopeId === scopeId),
  );
  if (canViewAlerts) {
    pages.push('alerts');
  }
  if (
    user.scopedRoles?.some(
      (grant) =>
        grant.role === 'SOC-teamleider' &&
        (!tenantId || grant.tenantId === tenantId) &&
        (!scopeId || grant.scopeId === scopeId),
    )
  ) {
    pages.push('sla');
  }
  if (permissions?.managePlatform === true) {
    pages.push('customers', 'users', 'keys');
    if (permissions.canReadAudit === true) {
      pages.push('audit');
    }
    pages.push('errors');
  }
  pages.push('account');
  return pages;
}

// UI-gemak, geen beveiligingsgrens: de API controleert zelf de rechten.
export function canOpenPage(user: User | null, page: string, tenantId = '', scopeId = ''): boolean {
  return (
    user !== null && (allowedPages(user, tenantId, scopeId) as readonly string[]).includes(page)
  );
}

export function getNavigation(user: User, tenantId = '', scopeId = ''): NavigationItem[] {
  return allowedPages(user, tenantId, scopeId).map((key) => navigationItems[key]);
}
