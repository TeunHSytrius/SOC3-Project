import { useEffect, useRef, useState } from 'react';

import { Button, Field, Icon, Panel, PageHeader, Table } from '../../components/Ui';
import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';

import { getApiKeys, getApiKeyScopes, revokeApiKey } from '../../services/apiKeyService';
import { isCurrentSession, isUnauthorized } from '../../services/sessionService';

import type { ApiKeyMetadata, ApiKeyScope } from '../../types/apiKey';
import type { State } from '../../types/soc';

import { fmt } from '../../types/domain';
import CreateApiKeyDialog from './CreateApiKeyDialog';

import './ApiKeysPage.css';

type KeyStatus = 'active' | 'revoked' | 'blocked';
type StatusFilter = 'all' | KeyStatus;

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

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('all');

  const hasActiveCustomers = state.orgs.some((organization) => organization.isActive);

  const customerKeys = keys.filter((key) => !state.org || key.tenantId === state.org);

  function scopeName(key: ApiKeyMetadata): string {
    return (
      scopes.find((scope) => scope.id === key.scopeId && scope.tenantId === key.tenantId)?.name ??
      key.scopeId
    );
  }

  function isCustomerActive(key: ApiKeyMetadata): boolean {
    return state.orgs.find((organization) => organization.id === key.tenantId)?.isActive === true;
  }

  function getKeyStatus(key: ApiKeyMetadata): KeyStatus {
    if (!key.isActive) {
      return 'revoked';
    }

    return isCustomerActive(key) ? 'active' : 'blocked';
  }

  function getStatusLabel(status: KeyStatus): string {
    switch (status) {
      case 'active':
        return 'Actief';

      case 'revoked':
        return 'Ingetrokken';

      case 'blocked':
        return 'Geblokkeerd';
    }
  }

  const activeCount = customerKeys.filter((key) => getKeyStatus(key) === 'active').length;

  const revokedCount = customerKeys.filter((key) => getKeyStatus(key) === 'revoked').length;

  const blockedCount = customerKeys.filter((key) => getKeyStatus(key) === 'blocked').length;

  const searchTerm = search.trim().toLowerCase();

  const visibleKeys = customerKeys.filter((key) => {
    const matchesSearch = [key.name, key.tenantName, key.prefix, scopeName(key)].some((value) =>
      (value ?? '').toLowerCase().includes(searchTerm),
    );

    const matchesStatus = statusFilter === 'all' || getKeyStatus(key) === statusFilter;

    return matchesSearch && matchesStatus;
  });

  const statistics = [
    {
      label: 'Geregistreerde sleutels',
      value: customerKeys.length,
      description: 'Totaal aantal geregistreerde sleutels',
      icon: 'keys',
      kind: 'total',
    },
    {
      label: 'Actieve sleutels',
      value: activeCount,
      description: 'Actieve sleutel en klant',
      icon: 'check',
      kind: 'active',
    },
    {
      label: 'Ingetrokken sleutels',
      value: revokedCount,
      description: 'Toegang permanent ingetrokken',
      icon: 'shield',
      kind: 'revoked',
    },
    {
      label: 'Geblokkeerde sleutels',
      value: blockedCount,
      description: 'Klant inactief of onbekend',
      icon: 'customers',
      kind: 'blocked',
    },
  ];

  useEffect(() => {
    mountedRef.current = true;

    return () => {
      mountedRef.current = false;
    };
  }, []);

  useEffect(() => {
    let cancelled = false;

    async function loadKeys() {
      if (!isCurrentSession(userId)) {
        return;
      }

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

  function resetFilters() {
    setSearch('');
    setStatusFilter('all');
    onFilterChange('');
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

    if (!confirmed) {
      return;
    }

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

  return (
    <div className="fragment api-keys-page">
      <PageHeader
        title="API-sleutels"
        sub="Beheer en beveilig de toegang van externe securitytools tot het SOC-platform."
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
            <Icon name="plus" size={18} />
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

      {/* Overview statistics */}

      <section className="api-key-stats" aria-label="API-sleutelstatistieken">
        {statistics.map((statistic) => (
          <article key={statistic.kind} className={`api-key-stat ${statistic.kind}`}>
            <div className="api-key-stat-header">
              <span>{statistic.label}</span>

              <div className="api-key-stat-icon">
                <Icon name={statistic.icon} size={22} />
              </div>
            </div>

            <strong className="api-key-stat-value">
              {loading || listError ? '—' : statistic.value}
            </strong>

            <small>{statistic.description}</small>
          </article>
        ))}
      </section>

      {/* Registered API keys */}

      <Panel
        title="Geregistreerde API-sleutels"
        sub="Overzicht van securitytools en hun toegangsstatus."
      >
        <div className="api-key-toolbar">
          <Field label="Zoeken">
            <span className="api-key-search">
              <Icon name="search" size={18} />

              <input
                type="search"
                placeholder="Securitytool, klant, scope of prefix..."
                value={search}
                onChange={(event) => setSearch(event.target.value)}
              />
            </span>
          </Field>

          <Field label="Status">
            <select
              value={statusFilter}
              onChange={(event) => setStatusFilter(event.target.value as StatusFilter)}
            >
              <option value="all">Alle statussen</option>
              <option value="active">Actief</option>
              <option value="revoked">Ingetrokken</option>
              <option value="blocked">Geblokkeerd</option>
            </select>
          </Field>

          <div className="api-key-filter-actions">
            <Button
              disabled={!search && statusFilter === 'all' && !state.org}
              onClick={resetFilters}
            >
              Wis filters
            </Button>
          </div>
        </div>

        <div className="api-key-result-summary">
          <span>
            {loading
              ? 'Gegevens ophalen…'
              : listError
                ? 'Gegevens niet beschikbaar'
                : `${visibleKeys.length} van ${customerKeys.length} sleutels`}
          </span>

          {state.org && (
            <span>
              Klant:{' '}
              {state.orgs.find((organization) => organization.id === state.org)?.name ??
                'Onbekende klant'}
            </span>
          )}
        </div>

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
              searchTerm || statusFilter !== 'all'
                ? 'Pas de zoekopdracht of filters aan.'
                : state.org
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
            {visibleKeys.map((key) => {
              const status = getKeyStatus(key);

              return (
                <tr key={key.id}>
                  <td>
                    <div className="api-key-tool">
                      <div className="api-key-tool-icon">
                        <Icon name="keys" size={18} />
                      </div>

                      <div className="api-key-tool-info">
                        <strong>{key.name}</strong>
                        <small>Externe integratie</small>
                      </div>
                    </div>
                  </td>

                  <td>{key.tenantName || 'Onbekende klant'}</td>

                  <td>
                    <span className="api-key-scope">{scopeName(key)}</span>
                  </td>

                  <td>
                    <code className="api-key-prefix">{key.prefix}…</code>
                  </td>

                  <td>
                    <span
                      className={`api-key-status ${status}`}
                      title={
                        status === 'blocked'
                          ? 'De gekoppelde klant is inactief of onbekend.'
                          : undefined
                      }
                    >
                      <span className="api-key-status-dot" aria-hidden="true" />

                      {getStatusLabel(status)}
                    </span>
                  </td>

                  <td className="api-key-date">{fmt(key.createdAt)}</td>

                  <td>
                    {key.isActive ? (
                      <button
                        type="button"
                        className="api-key-revoke"
                        disabled={revokingId !== null}
                        onClick={() => void handleRevoke(key)}
                        aria-label={`API-sleutel van ${key.name} intrekken`}
                      >
                        {revokingId === key.id ? 'Intrekken…' : 'Intrekken'}
                      </button>
                    ) : (
                      <span className="api-key-no-action">—</span>
                    )}
                  </td>
                </tr>
              );
            })}
          </Table>
        )}
      </Panel>

      {/* Security information */}

      <aside className="api-key-security-info">
        <div className="api-key-security-icon">
          <Icon name="shield" size={24} />
        </div>

        <div>
          <strong>Veilig sleutelbeheer</strong>

          <p>
            Volledige API-sleutels worden uitsluitend tijdens de aanmaak getoond. Het sleutelgeheim
            wordt als hash opgeslagen en beheeracties worden geaudit.
          </p>

          <p>Ingetrokken sleutels kunnen niet opnieuw worden geactiveerd.</p>
        </div>
      </aside>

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
