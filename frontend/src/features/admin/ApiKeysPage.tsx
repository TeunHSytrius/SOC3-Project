import { useEffect, useRef, useState } from 'react';

import { Badge, Button, Field, Icon, Panel, PageHeader, Table } from '../../components/Ui';

import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';

import { getApiKeys, getApiKeyScopes, revokeApiKey } from '../../services/apiKeyService';

import { isCurrentSession, isUnauthorized } from '../../services/sessionService';

import type { ApiKeyMetadata, ApiKeyScope } from '../../types/apiKey';

import type { State } from '../../types/soc';

import { fmt } from '../../types/domain';
import CreateApiKeyDialog from './CreateApiKeyDialog';

interface ApiKeysPageProps {
  state: State;
  refreshVersion: number;
  refreshWorkspace: () => Promise<boolean | undefined>;
  onFilterChange: (tenantId: string) => void;
  onError: (error: unknown) => void;
}

export default function ApiKeysPage({
  state,
  refreshVersion,
  refreshWorkspace,
  onFilterChange,
  onError,
}: ApiKeysPageProps) {
  const userId = state.user!.id;

  const mountedRef = useRef(false);
  const revokingRef = useRef(false);

  const [keys, setKeys] = useState<ApiKeyMetadata[]>([]);
  const [scopes, setScopes] = useState<ApiKeyScope[]>([]);

  const [loading, setLoading] = useState(true);
  const [listError, setListError] = useState('');
  const [actionError, setActionError] = useState('');
  const [notice, setNotice] = useState('');

  const [showCreateDialog, setShowCreateDialog] = useState(false);

  const [revokingId, setRevokingId] = useState<string | null>(null);

  const [reloadVersion, setReloadVersion] = useState(0);

  const hasActiveCustomers = state.orgs.some((organization) => organization.isActive);

  const visibleKeys = keys.filter((key) => !state.org || key.tenantId === state.org);

  useEffect(() => {
    mountedRef.current = true;

    return () => {
      mountedRef.current = false;
    };
  }, []);

  useEffect(() => {
    let cancelled = false;

    async function loadKeys() {
      if (!isCurrentSession(userId)) return;

      setLoading(true);
      setListError('');

      try {
        const [keyMetadata, availableScopes] = await Promise.all([getApiKeys(), getApiKeyScopes()]);

        if (cancelled || !isCurrentSession(userId)) {
          return;
        }

        setKeys(keyMetadata);
        setScopes(availableScopes);
      } catch (error) {
        if (cancelled || !isCurrentSession(userId)) {
          return;
        }

        setKeys([]);
        setScopes([]);

        if (isUnauthorized(error)) {
          onError(error);
          return;
        }

        setListError(
          error instanceof Error ? error.message : 'API-sleutels konden niet worden opgehaald.',
        );
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadKeys();

    return () => {
      cancelled = true;
    };
  }, [userId, refreshVersion, reloadVersion, onError]);

  function reloadKeys() {
    setReloadVersion((version) => version + 1);
  }

  function refreshAfterMutation() {
    reloadKeys();

    // Refresh existing workspace data, including the audit log.
    void refreshWorkspace();
  }

  function handleCreated() {
    setNotice('API-sleutel succesvol aangemaakt.');
    setActionError('');
    refreshAfterMutation();
  }

  async function handleRevoke(key: ApiKeyMetadata) {
    if (!key.isActive || revokingRef.current || !isCurrentSession(userId)) {
      return;
    }

    const confirmed = window.confirm(
      `API-sleutel van ${key.name} voor ${key.tenantName} intrekken?\n\n` +
        'De securitytool kan deze sleutel daarna niet meer gebruiken. ' +
        'Historische gegevens blijven behouden.',
    );

    if (!confirmed) return;

    revokingRef.current = true;
    setRevokingId(key.id);
    setActionError('');
    setNotice('');

    try {
      await revokeApiKey(key.id);

      if (!mountedRef.current || !isCurrentSession(userId)) {
        return;
      }

      setKeys((currentKeys) =>
        currentKeys.map((currentKey) =>
          currentKey.id === key.id ? { ...currentKey, isActive: false } : currentKey,
        ),
      );

      setNotice('API-sleutel succesvol ingetrokken.');

      refreshAfterMutation();
    } catch (error) {
      if (!mountedRef.current || !isCurrentSession(userId)) {
        return;
      }

      if (isUnauthorized(error)) {
        onError(error);
        return;
      }

      setActionError(
        error instanceof Error ? error.message : 'De API-sleutel kon niet worden ingetrokken.',
      );

      // Check the actual server state if the outcome is uncertain.
      reloadKeys();
    } finally {
      revokingRef.current = false;

      if (mountedRef.current) {
        setRevokingId(null);
      }
    }
  }

  function scopeName(key: ApiKeyMetadata): string {
    return (
      scopes.find((scope) => scope.id === key.scopeId && scope.tenantId === key.tenantId)?.name ??
      key.scopeId
    );
  }

  function isCustomerActive(key: ApiKeyMetadata): boolean {
    return state.orgs.find((organization) => organization.id === key.tenantId)?.isActive === true;
  }

  return (
    <div className="fragment">
      <PageHeader
        title="API-sleutels"
        sub="Beheer de toegang van externe securitytools tot het SOC-platform."
        action={
          <Button
            primary
            disabled={loading || !!listError || !hasActiveCustomers || revokingId !== null}
            onClick={() => {
              setActionError('');
              setNotice('');
              setShowCreateDialog(true);
            }}
          >
            <Icon name="plus" />
            Sleutel aanmaken
          </Button>
        }
      />

      {notice && (
        <div className="notice" role="status">
          {notice}
        </div>
      )}

      {actionError && (
        <div className="error" role="alert">
          {actionError}
        </div>
      )}

      {!hasActiveCustomers && (
        <div className="notice">
          Er zijn geen actieve klanten beschikbaar voor sleutelregistratie.
        </div>
      )}

      <Panel
        title="Geregistreerde API-sleutels"
        sub={loading ? 'Gegevens ophalen…' : `${visibleKeys.length} van ${keys.length} sleutels`}
      >
        <Field label="Filter op klant">
          <select value={state.org} onChange={(event) => onFilterChange(event.target.value)}>
            <option value="">Alle klanten</option>

            {state.orgs.map((organization) => (
              <option key={organization.id} value={organization.id}>
                {organization.name}
                {!organization.isActive ? ' (inactief)' : ''}
              </option>
            ))}
          </select>
        </Field>

        {loading ? (
          <LoadingState label="API-sleutels ophalen…" />
        ) : listError ? (
          <ErrorState
            title="API-sleutels ophalen mislukt"
            description={listError}
            onRetry={reloadKeys}
          />
        ) : visibleKeys.length === 0 ? (
          <EmptyState
            title="Geen API-sleutels gevonden"
            description={
              state.org
                ? 'Voor deze klant zijn geen sleutels geregistreerd.'
                : 'Maak een API-sleutel aan om een securitytool te koppelen.'
            }
          />
        ) : (
          <Table
            head={[
              'Securitytool',
              'Klant',
              'Scope',
              'Sleutelprefix',
              'Status',
              'Aangemaakt',
              'Actie',
            ]}
          >
            {visibleKeys.map((key) => (
              <tr key={key.id}>
                <td>
                  <strong>{key.name}</strong>
                </td>

                <td>{key.tenantName || 'Onbekende klant'}</td>

                <td>{scopeName(key)}</td>

                <td>
                  <code>{key.prefix}…</code>
                </td>

                <td>
                  <Badge
                    value={
                      !key.isActive
                        ? 'Ingetrokken'
                        : !isCustomerActive(key)
                          ? 'Klant inactief of onbekend'
                          : 'Actief'
                    }
                    kind={key.isActive && isCustomerActive(key) ? 'good' : 'neutral'}
                  />
                </td>

                <td>{fmt(key.createdAt)}</td>

                <td>
                  {key.isActive ? (
                    <Button disabled={revokingId !== null} onClick={() => void handleRevoke(key)}>
                      {revokingId === key.id ? 'Intrekken…' : 'Intrekken'}
                    </Button>
                  ) : (
                    '—'
                  )}
                </td>
              </tr>
            ))}
          </Table>
        )}
      </Panel>

      {showCreateDialog && (
        <CreateApiKeyDialog
          organizations={state.orgs}
          scopes={scopes}
          userId={userId}
          initialTenantId={state.org}
          onClose={() => setShowCreateDialog(false)}
          onCreated={handleCreated}
          onError={onError}
        />
      )}
    </div>
  );
}
