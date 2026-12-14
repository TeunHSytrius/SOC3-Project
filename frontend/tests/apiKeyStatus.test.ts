import assert from 'node:assert/strict';
import { describe, test } from 'node:test';

import { getApiKeyStatus } from '../src/features/admin/apiKeyStatus.ts';

import type { ApiKeyMetadata, ApiKeyScope } from '../src/types/apiKey.ts';

import type { Organization } from '../src/types/soc.ts';

const organizations: Organization[] = [
  {
    id: 'tenant-1',
    name: 'Testorganisatie A',
    isActive: true,
    createdAt: '2026-12-10T12:00:00Z',
    deactivatedAt: null,
  },
  {
    id: 'tenant-2',
    name: 'Testorganisatie B',
    isActive: true,
    createdAt: '2026-12-10T12:00:00Z',
    deactivatedAt: null,
  },
];

const scopes: ApiKeyScope[] = [
  {
    id: 'scope-1',
    tenantId: 'tenant-1',
    name: 'Algemeen',
  },
  {
    id: 'scope-2',
    tenantId: 'tenant-2',
    name: 'Algemeen',
  },
];

const metadata: ApiKeyMetadata = {
  id: 'key-1',
  tenantId: 'tenant-1',
  tenantName: 'Testorganisatie A',
  scopeId: 'scope-1',
  name: 'Wazuh',
  prefix: 'soc_test',
  isActive: true,
  createdAt: '2026-12-10T12:00:00Z',
};

describe('US-03 API-sleutelstatus', () => {
  test('toont een actieve sleutel met geldige klant en scope als actief', () => {
    const result = getApiKeyStatus(metadata, organizations, scopes);

    assert.equal(result, 'active');
  });

  test('blokkeert een sleutel met een scope van een andere klant', () => {
    const key: ApiKeyMetadata = {
      ...metadata,
      scopeId: 'scope-2',
    };

    const result = getApiKeyStatus(key, organizations, scopes);

    assert.equal(result, 'blocked');
  });

  test('blokkeert een sleutel met een ontbrekende scope', () => {
    const key: ApiKeyMetadata = {
      ...metadata,
      scopeId: 'unknown-scope',
    };

    const result = getApiKeyStatus(key, organizations, scopes);

    assert.equal(result, 'blocked');
  });

  test('blokkeert een sleutel wanneer de klant inactief is', () => {
    const inactiveOrganizations = organizations.map((organization) =>
      organization.id === metadata.tenantId
        ? {
            ...organization,
            isActive: false,
            deactivatedAt: '2026-12-14T12:00:00Z',
          }
        : organization,
    );

    const result = getApiKeyStatus(metadata, inactiveOrganizations, scopes);

    assert.equal(result, 'blocked');
  });

  test('blokkeert een sleutel wanneer de gekoppelde klant onbekend is', () => {
    const result = getApiKeyStatus(metadata, [], scopes);

    assert.equal(result, 'blocked');
  });

  test('een ingetrokken sleutel behoudt altijd de status ingetrokken', () => {
    const key: ApiKeyMetadata = {
      ...metadata,
      isActive: false,
    };

    assert.equal(getApiKeyStatus(key, organizations, scopes), 'revoked');

    assert.equal(getApiKeyStatus(key, [], []), 'revoked');
  });
});
