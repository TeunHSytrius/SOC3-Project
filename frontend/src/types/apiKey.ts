export interface ApiKeyMetadata {
  id: string;
  tenantId: string;
  tenantName: string;
  scopeId: string;
  name: string;
  prefix: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateApiKeyRequest {
  tenantId: string;
  scopeId: string;
  name: string;
}

export interface CreateApiKeyResponse extends ApiKeyMetadata {
  apiKey: string;
}

export interface ApiKeyScope {
  id: string;
  tenantId: string;
  name: string;
}
