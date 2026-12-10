import { useEffect, useRef, useState, type FormEvent } from 'react';

import { Button, Field } from '../../components/Ui';
import { ApiError } from '../../services/api';

import { createApiKey, scopesForTenant } from '../../services/apiKeyService';

import { isCurrentSession, isUnauthorized } from '../../services/sessionService';

import type { ApiKeyScope, CreateApiKeyResponse } from '../../types/apiKey';

import type { Organization } from '../../types/soc';

import ApiKeyCreatedDialog from './ApiKeyCreatedDialog';

interface CreateApiKeyDialogProps {
  organizations: Organization[];
  scopes: ApiKeyScope[];
  userId: string;
  initialTenantId?: string;
  onClose: () => void;
  onCreated: () => void;
  onError: (error: unknown) => void;
}

const MAX_NAME_LENGTH = 120;

export default function CreateApiKeyDialog({
  organizations,
  scopes,
  userId,
  initialTenantId,
  onClose,
  onCreated,
  onError,
}: CreateApiKeyDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const mountedRef = useRef(false);
  const submittingRef = useRef(false);

  const activeOrganizations = organizations.filter((organization) => organization.isActive);

  const [tenantId, setTenantId] = useState(() => {
    if (
      initialTenantId &&
      activeOrganizations.some((organization) => organization.id === initialTenantId)
    ) {
      return initialTenantId;
    }

    return activeOrganizations.length === 1 ? activeOrganizations[0].id : '';
  });

  const [scopeId, setScopeId] = useState('');
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [uncertain, setUncertain] = useState(false);

  const [createdKey, setCreatedKey] = useState<CreateApiKeyResponse | null>(null);

  const availableScopes = scopesForTenant(scopes, tenantId);

  const showingCreatedKey = createdKey !== null;

  const canSubmit =
    !busy &&
    !uncertain &&
    activeOrganizations.some((organization) => organization.id === tenantId) &&
    availableScopes.some((scope) => scope.id === scopeId) &&
    name.trim().length > 0 &&
    name.trim().length <= MAX_NAME_LENGTH;

  useEffect(() => {
    mountedRef.current = true;

    return () => {
      mountedRef.current = false;
    };
  }, []);

  useEffect(() => {
    if (showingCreatedKey) return;

    const dialog = dialogRef.current;

    if (!dialog) return;

    dialog.showModal();

    return () => {
      dialog.close();
    };
  }, [showingCreatedKey]);

  function handleTenantChange(value: string) {
    setTenantId(value);
    setScopeId('');
    setError('');
  }

  function handleClose() {
    if (submittingRef.current) return;

    setCreatedKey(null);
    onClose();
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (!canSubmit || submittingRef.current || !isCurrentSession(userId)) {
      return;
    }

    submittingRef.current = true;
    setBusy(true);
    setError('');

    let result: CreateApiKeyResponse;

    try {
      result = await createApiKey({
        tenantId,
        scopeId,
        name: name.trim(),
      });
    } catch (requestError) {
      if (!mountedRef.current || !isCurrentSession(userId)) {
        return;
      }

      if (isUnauthorized(requestError)) {
        onError(requestError);
        return;
      }

      const outcomeUncertain =
        !(requestError instanceof ApiError) ||
        requestError.status === 0 ||
        requestError.status >= 500 ||
        (requestError.status >= 200 && requestError.status < 300);

      if (outcomeUncertain) {
        setUncertain(true);
        setError(
          'De aanmaak kon niet worden bevestigd. Sluit dit venster ' +
            'en vernieuw het sleuteloverzicht voordat je opnieuw een sleutel aanmaakt.',
        );
      } else {
        setError(requestError.message);
      }

      return;
    } finally {
      submittingRef.current = false;

      if (mountedRef.current) {
        setBusy(false);
      }
    }

    if (!mountedRef.current || !isCurrentSession(userId)) {
      return;
    }

    if (!result || typeof result.apiKey !== 'string' || result.apiKey.length === 0) {
      setUncertain(true);

      setError(
        'De server heeft geen volledige API-sleutel teruggegeven. ' +
          'Controleer eerst het sleuteloverzicht.',
      );

      return;
    }

    // Only keep the raw key in this temporary dialog state.
    setCreatedKey(result);

    // Refresh metadata and audit without passing the raw key.
    onCreated();
  }

  if (createdKey) {
    const scopeName =
      scopes.find((scope) => scope.id === createdKey.scopeId)?.name ?? createdKey.scopeId;

    return (
      <ApiKeyCreatedDialog createdKey={createdKey} scopeName={scopeName} onClose={handleClose} />
    );
  }

  return (
    <dialog
      ref={dialogRef}
      className="dialog"
      style={{ margin: 'auto' }}
      aria-labelledby="create-api-key-title"
      onCancel={(event) => {
        event.preventDefault();
        handleClose();
      }}
    >
      <div className="dialoghead">
        <h2 id="create-api-key-title">API-sleutel aanmaken</h2>

        <button type="button" aria-label="Sluiten" disabled={busy} onClick={handleClose}>
          ×
        </button>
      </div>

      {error && (
        <div className="error" role="alert">
          {error}
        </div>
      )}

      <form onSubmit={handleSubmit}>
        <div className="fragment">
          <Field label="Klant">
            <select
              value={tenantId}
              disabled={busy || uncertain}
              required
              onChange={(event) => handleTenantChange(event.target.value)}
            >
              <option value="">Selecteer een klant</option>

              {activeOrganizations.map((organization) => (
                <option key={organization.id} value={organization.id}>
                  {organization.name}
                </option>
              ))}
            </select>
          </Field>

          <Field label="Scope">
            <select
              value={scopeId}
              disabled={busy || uncertain || !tenantId || availableScopes.length === 0}
              required
              onChange={(event) => setScopeId(event.target.value)}
            >
              <option value="">Selecteer een scope</option>

              {availableScopes.map((scope) => (
                <option key={scope.id} value={scope.id}>
                  {scope.name}
                </option>
              ))}
            </select>
          </Field>

          {tenantId && availableScopes.length === 0 && (
            <small>Voor deze klant zijn geen scopes beschikbaar.</small>
          )}

          <Field label="Naam securitytool">
            <input
              type="text"
              value={name}
              placeholder="Bijvoorbeeld Wazuh"
              maxLength={MAX_NAME_LENGTH}
              disabled={busy || uncertain}
              required
              autoComplete="off"
              onChange={(event) => setName(event.target.value)}
            />
          </Field>

          <small>Maximaal {MAX_NAME_LENGTH} tekens.</small>

          <small>De volledige API-sleutel wordt uitsluitend na succesvolle aanmaak getoond.</small>
        </div>

        <div className="actions">
          <Button disabled={busy} onClick={handleClose}>
            {uncertain ? 'Sluiten' : 'Annuleren'}
          </Button>

          <Button primary type="submit" disabled={!canSubmit}>
            {busy ? 'Genereren…' : 'Sleutel genereren'}
          </Button>
        </div>
      </form>
    </dialog>
  );
}
