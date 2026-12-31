import { useId, useState } from 'react';
import type { RoleScopeOption, ScopedRoleGrant } from '../../types/soc';
import { availableScopedRoles, selectedScopeRoles, setScopeRole } from './scopedRoleSelection';

interface ScopedRolePickerProps {
  scopes: RoleScopeOption[];
  value: ScopedRoleGrant[];
  onChange: (grants: ScopedRoleGrant[]) => void;
  disabled?: boolean;
}

export function ScopedRolePicker({ scopes, value, onChange, disabled }: ScopedRolePickerProps) {
  const selectId = useId();
  const [scopeId, setScopeId] = useState('');
  const scope = scopes.find((option) => option.scopeId === scopeId);
  const selected = scope ? selectedScopeRoles(value, scope) : [];

  return (
    <fieldset disabled={disabled}>
      <legend>Rollen per klant en scope</legend>
      <label htmlFor={selectId}>Klant en scope</label>
      <select
        id={selectId}
        value={scope?.scopeId ?? ''}
        onChange={(event) => setScopeId(event.target.value)}
      >
        <option value="">
          {scopes.length ? 'Kies een klant en scope' : 'Geen actieve scopes beschikbaar'}
        </option>
        {scopes.map((option) => (
          <option key={option.scopeId} value={option.scopeId}>
            {option.tenantName} — {option.scopeName}
          </option>
        ))}
      </select>
      {scope &&
        availableScopedRoles().map((role) => (
          <label key={role}>
            <input
              type="checkbox"
              checked={selected.includes(role)}
              onChange={(event) => onChange(setScopeRole(value, scope, role, event.target.checked))}
            />
            {role}
          </label>
        ))}
    </fieldset>
  );
}
