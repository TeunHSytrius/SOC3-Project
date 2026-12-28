import type { Organization, Role, User } from '../../types/soc';

export interface OrganizationFormDefaults {
  name: string;
}

export interface UserFormDefaults {
  name: string;
  email: string;
  role: Role;
  isActive: boolean;
  organizationIds: string[];
}

export function organizationFormDefaults(organization?: Organization): OrganizationFormDefaults {
  return { name: organization?.name ?? '' };
}

export function organizationFormPayload(values: Record<string, string>): Record<string, string> {
  return { name: values.name ?? '' };
}

export function userFormDefaults(user?: User): UserFormDefaults {
  return {
    name: user?.name ?? '',
    email: user?.email ?? '',
    role: user?.role ?? 'Analist',
    isActive: user?.isActive ?? true,
    organizationIds: user?.organizationIds ?? [],
  };
}

export function userFormPayload(
  values: Record<string, string>,
  editing: boolean,
): Record<string, unknown> {
  const fields = Object.fromEntries(
    Object.entries(values).filter(([name]) => !name.startsWith('org_') && name !== 'isActive'),
  );
  const organizationIds = Object.keys(values)
    .filter((name) => name.startsWith('org_'))
    .map((name) => name.slice(4));

  return {
    ...fields,
    organizationIds,
    ...(editing ? { isActive: values.isActive === 'true' } : {}),
  };
}
