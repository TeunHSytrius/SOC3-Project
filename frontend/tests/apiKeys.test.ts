import assert from 'node:assert/strict';

import { describe, test, type TestContext } from 'node:test';

import { ApiError, sessionKey } from '../src/services/api.ts';

import {
  createApiKey,
  getApiKeys,
  getApiKey,
  getApiKeyScopes,
  revokeApiKey,
  scopesForTenant,
} from '../src/services/apiKeyService.ts';

import type { ApiKeyMetadata, ApiKeyScope } from '../src/types/apiKey.ts';

const metadata: ApiKeyMetadata = {
  id: 'key-1',
  tenantId: 'tenant-1',
  tenantName: 'Testorganisatie',
  scopeId: 'scope-1',
  name: 'Wazuh',
  prefix: 'soc_test',
  isActive: true,
  createdAt: '2026-12-10T12:00:00Z',
};

const scopes: ApiKeyScope[] = [
  {
    id: 'scope-1',
    tenantId: 'tenant-1',
    name: 'Algemeen',
  },
  {
    id: 'scope-2',
    tenantId: 'tenant-1',
    name: 'Productie',
  },
  {
    id: 'scope-3',
    tenantId: 'tenant-2',
    name: 'Algemeen',
  },
];

interface RecordedRequest {
  url: string;
  options?: RequestInit;
}

function mockApi(
  context: TestContext,
  handler: (url: string, options?: RequestInit) => Response | Promise<Response>,
): RecordedRequest[] {
  const calls: RecordedRequest[] = [];

  const previousStorage = Object.getOwnPropertyDescriptor(globalThis, 'sessionStorage');

  Object.defineProperty(globalThis, 'sessionStorage', {
    configurable: true,
    value: {
      getItem(key: string) {
        return key === sessionKey ? 'test-user' : null;
      },
    },
  });

  context.after(() => {
    if (previousStorage) {
      Object.defineProperty(globalThis, 'sessionStorage', previousStorage);
    } else {
      Reflect.deleteProperty(globalThis, 'sessionStorage');
    }
  });

  context.mock.method(
    globalThis,
    'fetch',
    async (input: string | URL | Request, options?: RequestInit) => {
      const url = String(input);

      calls.push({
        url,
        options,
      });

      if (url === '/api/v1/auth/csrf') {
        return Response.json({
          token: 'test-csrf-token',
        });
      }

      return handler(url, options);
    },
  );

  return calls;
}

describe('US-03 API-sleutelbeheer', () => {
  test('haalt sleutelmetadata op via de bestaande API-client', async (context) => {
    const calls = mockApi(context, () => Response.json([metadata]));

    const result = await getApiKeys();

    assert.deepEqual(result, [metadata]);

    assert.equal(calls.length, 1);

    assert.equal(calls[0].url, '/api/v1/keys');

    assert.equal(calls[0].options?.method, 'GET');

    assert.equal(calls[0].options?.cache, 'no-store');

    assert.ok(!('apiKey' in result[0]));
    assert.ok(!('hash' in result[0]));
  });

  test('haalt individuele sleutelmetadata op', async (context) => {
    const calls = mockApi(context, () => Response.json(metadata));

    const result = await getApiKey(metadata.id);

    assert.deepEqual(result, metadata);

    assert.equal(calls[0].url, '/api/v1/keys/key-1');

    assert.ok(!('apiKey' in result));
    assert.ok(!('hash' in result));
  });

  test('haalt beschikbare scopes op', async (context) => {
    const calls = mockApi(context, () => Response.json(scopes));

    const result = await getApiKeyScopes();

    assert.deepEqual(result, scopes);

    assert.equal(calls[0].url, '/api/v1/keys/scopes');

    assert.equal(calls[0].options?.method, 'GET');
  });

  test('filtert scopes uitsluitend op de gekozen klant', () => {
    const result = scopesForTenant(scopes, 'tenant-1');

    assert.deepEqual(
      result.map((scope) => scope.id),
      ['scope-1', 'scope-2'],
    );

    assert.ok(result.every((scope) => scope.tenantId === 'tenant-1'));
  });

  test('geeft geen scopes terug bij een onbekende klant', () => {
    assert.deepEqual(scopesForTenant(scopes, 'unknown-tenant'), []);
  });

  test('geeft geen scopes terug zonder klantselectie', () => {
    assert.deepEqual(scopesForTenant(scopes, ''), []);
  });

  test('maakt een sleutel aan met klant, scope en securitytool', async (context) => {
    const calls = mockApi(context, () =>
      Response.json(
        {
          ...metadata,
          apiKey: 'fixture-only-not-a-real-key',
        },
        { status: 201 },
      ),
    );

    const request = {
      tenantId: 'tenant-1',
      scopeId: 'scope-1',
      name: 'Wazuh',
    };

    const result = await createApiKey(request);

    assert.equal(result.apiKey, 'fixture-only-not-a-real-key');

    assert.equal(calls.length, 2);

    assert.equal(calls[0].url, '/api/v1/auth/csrf');

    assert.equal(calls[1].url, '/api/v1/keys');

    assert.equal(calls[1].options?.method, 'POST');

    assert.deepEqual(JSON.parse(String(calls[1].options?.body)), request);

    const headers = calls[1].options?.headers as Record<string, string>;

    assert.equal(headers['X-CSRF-TOKEN'], 'test-csrf-token');

    assert.equal(headers['X-SOC-User'], 'test-user');

    assert.equal(calls[1].options?.cache, 'no-store');

    assert.ok(!('hash' in result));
  });

  test('verwerkt HTTP 204 bij succesvolle intrekking', async (context) => {
    const calls = mockApi(
      context,
      () =>
        new Response(null, {
          status: 204,
        }),
    );

    const result = await revokeApiKey(metadata.id);

    assert.equal(result, undefined);

    assert.equal(calls[1].url, '/api/v1/keys/key-1/revoke');

    assert.equal(calls[1].options?.method, 'POST');
  });

  test('weigert een ongeldige JSON-response bij een GET-verzoek', async (context) => {
    mockApi(context, () => new Response('Geen geldig JSON-antwoord', { status: 200 }));

    await assert.rejects(
      getApiKeys(),
      (error: unknown) => error instanceof ApiError && error.status === 200,
    );
  });

  test('verwerkt onbevoegde toegang als HTTP 403', async (context) => {
    mockApi(context, () =>
      Response.json(
        {
          message: 'Toegang geweigerd.',
          traceId: 'test-trace',
        },
        { status: 403 },
      ),
    );

    await assert.rejects(
      getApiKeys(),
      (error: unknown) =>
        error instanceof ApiError && error.status === 403 && error.traceId === 'test-trace',
    );
  });

  test('verwerkt een verlopen sessie als HTTP 401', async (context) => {
    mockApi(context, () =>
      Response.json(
        {
          message: 'Log opnieuw in.',
        },
        { status: 401 },
      ),
    );

    await assert.rejects(
      getApiKeys(),
      (error: unknown) => error instanceof ApiError && error.status === 401,
    );
  });

  test('verwerkt een ongeldige klant-scopekoppeling', async (context) => {
    mockApi(context, () =>
      Response.json(
        {
          message: 'De scope behoort niet bij deze klant.',
        },
        { status: 400 },
      ),
    );

    await assert.rejects(
      createApiKey({
        tenantId: 'tenant-1',
        scopeId: 'scope-3',
        name: 'Wazuh',
      }),
      (error: unknown) =>
        error instanceof ApiError &&
        error.status === 400 &&
        error.message.includes('De scope behoort niet bij deze klant.'),
    );
  });

  test('voert geen automatische retry uit bij mislukte sleutelgeneratie', async (context) => {
    const calls = mockApi(context, () => {
      throw new Error('Netwerkfout');
    });

    await assert.rejects(
      createApiKey({
        tenantId: 'tenant-1',
        scopeId: 'scope-1',
        name: 'Wazuh',
      }),
      (error: unknown) => error instanceof ApiError && error.status === 0,
    );

    const createRequests = calls.filter(
      (call) => call.url === '/api/v1/keys' && call.options?.method === 'POST',
    );

    assert.equal(createRequests.length, 1);
  });
});
