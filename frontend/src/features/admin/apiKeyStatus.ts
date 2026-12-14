import type { ApiKeyMetadata, ApiKeyScope } from '../../types/apiKey';
import type { Organization } from '../../types/soc';

export type KeyStatus = 'active' | 'revoked' | 'blocked';

export function getApiKeyStatus(
  key: ApiKeyMetadata,
  organizations: readonly Organization[],
  scopes: readonly ApiKeyScope[],
): KeyStatus {
  if (!key.isActive) {
    return 'revoked';
  }

  const customerIsActive = organizations.some(
    (organization) => organization.id === key.tenantId && organization.isActive,
  );

  const scopeIsValid = scopes.some(
    (scope) => scope.id === key.scopeId && scope.tenantId === key.tenantId,
  );

  return customerIsActive && scopeIsValid ? 'active' : 'blocked';
}
