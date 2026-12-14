import { api } from './api';

import type {
  ApiKeyMetadata,
  ApiKeyScope,
  CreateApiKeyRequest,
  CreateApiKeyResponse,
} from '../types/apiKey';

export function getApiKeys(): Promise<ApiKeyMetadata[]> {
  return api<ApiKeyMetadata[]>('keys');
}

export function getApiKey(id: string): Promise<ApiKeyMetadata> {
  return api<ApiKeyMetadata>(`keys/${encodeURIComponent(id)}`);
}

export function getApiKeyScopes(): Promise<ApiKeyScope[]> {
  return api<ApiKeyScope[]>('keys/scopes');
}

export function createApiKey(request: CreateApiKeyRequest): Promise<CreateApiKeyResponse> {
  return api<CreateApiKeyResponse>('keys', {
    ...request,
  });
}

export function revokeApiKey(id: string): Promise<void> {
  return api<void>(`keys/${encodeURIComponent(id)}/revoke`, {});
}

export function scopesForTenant(scopes: ApiKeyScope[], tenantId: string): ApiKeyScope[] {
  return scopes.filter((scope) => scope.tenantId === tenantId);
}
