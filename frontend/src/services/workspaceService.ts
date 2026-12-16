import { api } from './api';
import type { ApiErrorEntry, Organization, State, User } from '../types/soc';
import type { ActionResult } from '../types/workspace';

export async function loadWorkspace(user: User): Promise<Partial<State>> {
  if (user.role !== 'Beheerder') {
    return { orgs: await api<Organization[]>('organizations') };
  }

  const [orgs, users, errors] = await Promise.all([
    api<Organization[]>('organizations'),
    api<User[]>('users'),
    api<ApiErrorEntry[]>('errors'),
  ]);
  return { orgs, users, errors };
}

export function submitWorkspaceAction(
  path: string,
  data: Record<string, unknown>,
): Promise<ActionResult> {
  return api<ActionResult>(path, data);
}
