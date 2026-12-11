import { roles } from '../../types/domain';
import type { Role, RoleScopeOption, ScopedRoleGrant } from '../../types/soc';

export function availableScopedRoles(): Role[] {
  return roles.filter((role) => role !== 'Beheerder');
}

export function selectedScopeRoles(grants: ScopedRoleGrant[], scope: RoleScopeOption): Role[] {
  return grants
    .filter((grant) => grant.tenantId === scope.tenantId && grant.scopeId === scope.scopeId)
    .map((grant) => grant.role);
}

export function setScopeRole(
  grants: ScopedRoleGrant[],
  scope: RoleScopeOption,
  role: Role,
  selected: boolean,
): ScopedRoleGrant[] {
  if (!availableScopedRoles().includes(role)) {
    return grants;
  }
  const remaining = grants.filter(
    (grant) =>
      grant.tenantId !== scope.tenantId || grant.scopeId !== scope.scopeId || grant.role !== role,
  );
  return selected
    ? [...remaining, { tenantId: scope.tenantId, scopeId: scope.scopeId, role }]
    : remaining;
}
