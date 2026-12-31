import type { RoleScopeOption, ScopedRoleGrant, User } from '../types/soc';
import { api } from './api';

export function loadRoleScopes(): Promise<RoleScopeOption[]> {
  return api<RoleScopeOption[]>('users/role-scopes');
}

export function changePlatformRole(
  userId: string,
  managePlatform: boolean,
  canReadAudit: boolean,
): Promise<User> {
  return api<User>(`users/${userId}/platform-role`, { managePlatform, canReadAudit });
}

export function replaceScopedRoles(userId: string, grants: ScopedRoleGrant[]): Promise<User> {
  return api<User>(`users/${userId}/scoped-roles`, { grants });
}
